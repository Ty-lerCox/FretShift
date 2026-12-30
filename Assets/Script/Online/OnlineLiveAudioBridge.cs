#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using YARG.Audio.BASS;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Logging;
using YARG.Core.Networking.Audio;
using YARG.Core.Networking.Protocol;
using YARG.Gameplay;
using YARG.Gameplay.Player;
using YARG.Settings;

namespace YARG.Online
{
    /// <summary>
    /// Phase C opt-in 5 ms ultra-low-latency Live Real-Guitar &amp; Vocal Audio bridge.
    /// Completely idle (zero capture taps, zero output threads, zero stem ducking) unless explicitly opted in.
    /// Includes lightweight DI amp/cab tone shaping for electric guitar, RMS noise gate for vocals,
    /// adaptive 15 ms jitter ring buffers with smooth PLC, and instant 1-click fallback to Studio Stems.
    /// </summary>
    public sealed class OnlineLiveAudioBridge : IDisposable
    {
        private sealed class OutboundAudioTap
        {
            public readonly byte SeatId;
            public readonly LiveAudioStreamKind StreamKind;
            public readonly bool ApplyGuitarAmpCab;
            public readonly float[] Accumulator = new float[LiveAudioCodec.FRAME_SAMPLES];
            public int AccCount;
            public ushort Sequence;
            public int AdpcmStepIndex;
            public double ResamplePhase;

            // Lightweight guitar DI amp/cab filter states (100 Hz HPF + 4.2 kHz 2-pole LPF)
            public float HpfPrevIn;
            public float HpfPrevOut;
            public float Lpf1;
            public float Lpf2;

            // Vocal noise gate envelope (-42 dBFS open, -48 dBFS close, 60 ms release)
            public float GateGain;

            public OutboundAudioTap(byte seatId, LiveAudioStreamKind kind, bool ampCab)
            {
                SeatId = seatId;
                StreamKind = kind;
                ApplyGuitarAmpCab = ampCab;
            }
        }

        private sealed class RemoteAudioChannel
        {
            public readonly byte SeatId;
            public readonly SongStem TargetStem;
            public readonly LiveAudioJitterBuffer JitterBuffer = new();
            public LiveAudioListenMode ListenMode;
            public float LastAppliedStemGain = 1.0f;
            public float LastComputedStemGain = 1.0f;
            public double BaselineStemVolume = 1.0;
            public bool HasCapturedBaseline;

            public RemoteAudioChannel(byte seatId, SongStem targetStem, LiveAudioListenMode initialMode)
            {
                SeatId = seatId;
                TargetStem = targetStem;
                ListenMode = initialMode;
            }
        }

        private readonly ConcurrentQueue<LiveAudioFramePacket> _outboundQueue = new();
        private readonly Dictionary<byte, RemoteAudioChannel> _remoteChannels = new();
        private readonly List<(RealGuitarListener Listener, Action<float[], int, int> Handler)> _guitarTaps = new();
        private readonly List<(BassMicDevice Mic, Action<float[], int, int> Handler)> _micTaps = new();
        private readonly object _channelLock = new();

        private Func<double> _getSongInputTime = () => 0.0;
        private GuitarMonitor? _liveMonitor;
        private Thread? _mixThread;
        private volatile bool _stopMixer;
        private bool _disposed;

        public long FramesSent { get; private set; }
        public long FramesReceived { get; private set; }
        public bool IsOutputRunning => _liveMonitor != null && _liveMonitor.IsOpen;

        public void Initialize(
            Func<double> getSongInputTime,
            IReadOnlyList<(byte SeatId, BasePlayer Player)> localSeats,
            IReadOnlyDictionary<byte, NetSeatDescriptor> remoteSeats,
            LiveAudioBroadcastFlags localBroadcastFlags)
        {
            _getSongInputTime = getSongInputTime;

            // 1. Setup remote receive channels (listen mode starts at configured per-seat or default OFF)
            lock (_channelLock)
            {
                foreach (var kv in remoteSeats)
                {
                    var seat = kv.Value;
                    SongStem stem = ResolveStemForInstrument(seat.Instrument);
                    var mode = OnlineSessionManager.GetRemoteSeatListenMode(seat.SeatId);
                    _remoteChannels[seat.SeatId] = new RemoteAudioChannel(seat.SeatId, stem, mode);
                }
            }

            // 2. Attach opt-in local capture taps ONLY when localBroadcastFlags != None
            if (localBroadcastFlags == LiveAudioBroadcastFlags.None)
            {
                return;
            }

            bool useAmpCab = SettingsManager.Settings?.OnlineLiveAudioGuitarAmpSim?.Value ?? true;

            for (int i = 0; i < localSeats.Count; i++)
            {
                var (seatId, bp) = localSeats[i];

                if ((localBroadcastFlags & LiveAudioBroadcastFlags.RealGuitar) != 0 &&
                    bp is ProGuitarPlayer pg && pg.Listener != null)
                {
                    var tap = new OutboundAudioTap(seatId, LiveAudioStreamKind.RealGuitar, useAmpCab);
                    Action<float[], int, int> handler = (samples, count, rate) =>
                        ProcessCapturedBlock(tap, samples, count, rate);
                    pg.Listener.OnAudioBlockForBroadcast += handler;
                    _guitarTaps.Add((pg.Listener, handler));
                    YargLogger.LogFormatInfo("[Online/PhaseC] Attached 5 ms Real Guitar broadcast tap for Seat #{0} (Amp/Cab={1}).", seatId, useAmpCab);
                }

                if ((localBroadcastFlags & LiveAudioBroadcastFlags.Vocals) != 0 &&
                    bp is VocalsPlayer && bp.Player.DeviceInfo != null && bp.Player.DeviceInfo.Microphones.Count > 0)
                {
                    if (bp.Player.DeviceInfo.Microphones[0] is BassMicDevice mic)
                    {
                        var tap = new OutboundAudioTap(seatId, LiveAudioStreamKind.Vocals, ampCab: false);
                        Action<float[], int, int> handler = (samples, count, rate) =>
                            ProcessCapturedBlock(tap, samples, count, rate);
                        mic.OnRawAudioBlock += handler;
                        _micTaps.Add((mic, handler));
                        YargLogger.LogFormatInfo("[Online/PhaseC] Attached 5 ms Vocal Mic broadcast tap for Seat #{0} (Headphones recommended).", seatId);
                    }
                }
            }
        }

        public void SetRemoteSeatListenMode(byte seatId, LiveAudioListenMode mode)
        {
            bool anyEnabled = false;
            lock (_channelLock)
            {
                if (_remoteChannels.TryGetValue(seatId, out var ch))
                {
                    ch.ListenMode = mode;
                    if (mode == LiveAudioListenMode.Off)
                    {
                        ch.JitterBuffer.Reset();
                    }
                }

                foreach (var c in _remoteChannels.Values)
                {
                    if (c.ListenMode != LiveAudioListenMode.Off)
                    {
                        anyEnabled = true;
                        break;
                    }
                }
            }

            if (anyEnabled)
            {
                EnsureOutputMixerStarted();
            }
        }

        public void IngestRemoteFrame(LiveAudioFramePacket frame)
        {
            if (_disposed || frame == null) return;
            FramesReceived++;

            bool shouldStartOutput = false;
            lock (_channelLock)
            {
                if (!_remoteChannels.TryGetValue(frame.SeatId, out var ch))
                {
                    SongStem stem = frame.StreamKind == LiveAudioStreamKind.Vocals ? SongStem.Vocals : SongStem.Guitar;
                    ch = new RemoteAudioChannel(frame.SeatId, stem, OnlineSessionManager.GetRemoteSeatListenMode(frame.SeatId));
                    _remoteChannels[frame.SeatId] = ch;
                }

                if (ch.ListenMode != LiveAudioListenMode.Off)
                {
                    ch.JitterBuffer.IngestPacket(frame);
                    shouldStartOutput = true;
                }
            }

            if (shouldStartOutput)
            {
                EnsureOutputMixerStarted();
            }
        }

        public void TickMainThread(Action<LiveAudioFramePacket> sendPacket)
        {
            if (_disposed) return;

            // 1. Drain outbound 5 ms audio frames (capped to avoid burst stalls)
            int sent = 0;
            while (sent < 16 && _outboundQueue.TryDequeue(out var pkt))
            {
                sendPacket(pkt);
                FramesSent++;
                sent++;
            }

            // 2. Apply smooth studio-stem ducking / dropout restoration on the main thread
            // Group by TargetStem using min(targetGain) so 2 remote vocalists never overwrite each other's stem ducking!
            lock (_channelLock)
            {
                Span<SongStem> seenStems = stackalloc SongStem[8];
                Span<float> minGainPerStem = stackalloc float[8];
                int stemCount = 0;

                foreach (var ch in _remoteChannels.Values)
                {
                    float targetGain = ch.ListenMode == LiveAudioListenMode.Off ? 1.0f : ch.LastComputedStemGain;

                    // Honor live user settings (e.g. Live Singer Mute 0% in Pause HUD) as the baseline ceiling
                    double liveBaseline = ch.TargetStem == SongStem.Vocals && SettingsManager.Settings != null
                        ? SettingsManager.Settings.VocalsVolume.Value
                        : (ch.HasCapturedBaseline ? ch.BaselineStemVolume : GlobalAudioHandler.GetVolumeSetting(ch.TargetStem));

                    if (!ch.HasCapturedBaseline)
                    {
                        ch.BaselineStemVolume = liveBaseline;
                        ch.HasCapturedBaseline = true;
                    }
                    else if (ch.TargetStem == SongStem.Vocals)
                    {
                        ch.BaselineStemVolume = liveBaseline;
                    }

                    int idx = -1;
                    for (int s = 0; s < stemCount; s++)
                    {
                        if (seenStems[s] == ch.TargetStem)
                        {
                            idx = s;
                            break;
                        }
                    }

                    if (idx < 0 && stemCount < seenStems.Length)
                    {
                        idx = stemCount++;
                        seenStems[idx] = ch.TargetStem;
                        minGainPerStem[idx] = targetGain;
                    }
                    else if (idx >= 0 && targetGain < minGainPerStem[idx])
                    {
                        minGainPerStem[idx] = targetGain;
                    }
                }

                for (int s = 0; s < stemCount; s++)
                {
                    SongStem stem = seenStems[s];
                    float combinedGain = minGainPerStem[s];
                    RemoteAudioChannel? firstForStem = null;
                    foreach (var ch in _remoteChannels.Values)
                    {
                        if (ch.TargetStem == stem)
                        {
                            firstForStem ??= ch;
                        }
                    }

                    if (firstForStem == null) continue;
                    if (Mathf.Abs(combinedGain - firstForStem.LastAppliedStemGain) < 0.015f) continue;

                    foreach (var ch in _remoteChannels.Values)
                    {
                        if (ch.TargetStem == stem)
                        {
                            ch.LastAppliedStemGain = combinedGain;
                        }
                    }

                    GlobalAudioHandler.SetVolumeSetting(stem, firstForStem.BaselineStemVolume * combinedGain);
                }
            }
        }

        public void RemoveRemoteSeat(byte seatId)
        {
            lock (_channelLock)
            {
                if (_remoteChannels.TryGetValue(seatId, out var ch))
                {
                    RestoreStemVolume(ch);
                    _remoteChannels.Remove(seatId);
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            for (int i = 0; i < _guitarTaps.Count; i++)
            {
                var (listener, handler) = _guitarTaps[i];
                if (listener != null) listener.OnAudioBlockForBroadcast -= handler;
            }
            _guitarTaps.Clear();

            for (int i = 0; i < _micTaps.Count; i++)
            {
                var (mic, handler) = _micTaps[i];
                if (mic != null) mic.OnRawAudioBlock -= handler;
            }
            _micTaps.Clear();

            _stopMixer = true;
            if (_mixThread != null)
            {
                _mixThread.Join(300);
                _mixThread = null;
            }

            _liveMonitor?.Dispose();
            _liveMonitor = null;

            lock (_channelLock)
            {
                foreach (var ch in _remoteChannels.Values)
                {
                    RestoreStemVolume(ch);
                }
                _remoteChannels.Clear();
            }
        }

        private void EnsureOutputMixerStarted()
        {
            if (_disposed || _mixThread != null) return;

            try
            {
                string? outputName = SettingsManager.Settings?.OutputDevice?.Value;
                float vol = SettingsManager.Settings?.RealGuitarVolume?.Value ?? 0.85f;
                _liveMonitor = GuitarMonitor.Open(LiveAudioCodec.SAMPLE_RATE, Mathf.Clamp(vol, 0.2f, 1.0f), outputName);
                if (_liveMonitor == null || !_liveMonitor.IsOpen)
                {
                    YargLogger.LogWarning("[Online/PhaseC] Could not open low-latency WASAPI monitor for live remote audio; falling back to Studio Stems.");
                    return;
                }

                _stopMixer = false;
                _mixThread = new Thread(MixLoop)
                {
                    IsBackground = true,
                    Name = "OnlineLiveAudioMixer",
                };
                _mixThread.Start();
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, "[Online/PhaseC] Failed starting live remote audio output mixer");
            }
        }

        private void MixLoop()
        {
            var mixBuf = new float[LiveAudioCodec.FRAME_SAMPLES];
            var scratch = new float[LiveAudioCodec.FRAME_SAMPLES];

            while (!_stopMixer && !_disposed)
            {
                Array.Clear(mixBuf, 0, mixBuf.Length);
                bool anyAudio = false;

                lock (_channelLock)
                {
                    foreach (var ch in _remoteChannels.Values)
                    {
                        ch.JitterBuffer.ReadSamples(scratch, ch.ListenMode, out float stemDuck);
                        ch.LastComputedStemGain = stemDuck;

                        if (ch.ListenMode != LiveAudioListenMode.Off)
                        {
                            anyAudio = true;
                            for (int i = 0; i < mixBuf.Length; i++)
                            {
                                mixBuf[i] += scratch[i];
                            }
                        }
                    }
                }

                if (anyAudio && _liveMonitor != null && _liveMonitor.IsOpen)
                {
                    // Soft limiter to prevent clipping when multiple live streams sum
                    for (int i = 0; i < mixBuf.Length; i++)
                    {
                        float x = mixBuf[i];
                        if (x > 0.95f || x < -0.95f)
                        {
                            mixBuf[i] = MathF.Tanh(x);
                        }
                    }

                    _liveMonitor.Write(mixBuf, mixBuf.Length);
                }

                Thread.Sleep(5);
            }
        }

        private void ProcessCapturedBlock(OutboundAudioTap tap, float[] samples, int count, int sampleRate)
        {
            if (_disposed || count <= 0 || sampleRate <= 0) return;

            double step = (double) sampleRate / LiveAudioCodec.SAMPLE_RATE;
            double pos = tap.ResamplePhase;

            while (pos < count)
            {
                int idx = (int) pos;
                float frac = (float) (pos - idx);
                float s0 = samples[idx];
                float s1 = idx + 1 < count ? samples[idx + 1] : s0;
                float s = s0 + (s1 - s0) * frac;

                if (tap.StreamKind == LiveAudioStreamKind.RealGuitar && tap.ApplyGuitarAmpCab)
                {
                    s = ShapeElectricGuitarDi(tap, s);
                }
                else if (tap.StreamKind == LiveAudioStreamKind.Vocals)
                {
                    s = ApplyVocalNoiseGate(tap, s);
                }

                tap.Accumulator[tap.AccCount++] = s;
                if (tap.AccCount >= LiveAudioCodec.FRAME_SAMPLES)
                {
                    EmitEncodedFrame(tap);
                    tap.AccCount = 0;
                }

                pos += step;
            }

            tap.ResamplePhase = pos - count;
        }

        private void EmitEncodedFrame(OutboundAudioTap tap)
        {
            // Check signal activity so receivers know if live audio is active vs silent
            float peak = 0f;
            for (int i = 0; i < LiveAudioCodec.FRAME_SAMPLES; i++)
            {
                float a = MathF.Abs(tap.Accumulator[i]);
                if (a > peak) peak = a;
            }

            byte[] payload = LiveAudioCodec.EncodeImaAdpcm(tap.Accumulator, ref tap.AdpcmStepIndex);
            long sampleTime = (long) Math.Round(_getSongInputTime() * LiveAudioCodec.SAMPLE_RATE);

            var pkt = new LiveAudioFramePacket
            {
                SeatId = tap.SeatId,
                StreamKind = tap.StreamKind,
                Codec = LiveAudioCodecKind.ImaAdpcm4,
                Sequence = ++tap.Sequence,
                SongInputTimeSamples = sampleTime,
                Flags = peak > 0.004f ? (byte) 1 : (byte) 0,
                PayloadBytes = payload,
            };

            if (_outboundQueue.Count > 24)
            {
                _outboundQueue.TryDequeue(out _);
            }

            _outboundQueue.Enqueue(pkt);
        }

        /// <summary>
        /// Zero-latency DI guitar tone shaper: 100 Hz high-pass tightness + soft tube overdrive + 4.2 kHz cab roll-off.
        /// </summary>
        private static float ShapeElectricGuitarDi(OutboundAudioTap tap, float x)
        {
            // 1-pole high-pass ~100 Hz @ 48 kHz (R = 0.987)
            float hp = 0.987f * (tap.HpfPrevOut + x - tap.HpfPrevIn);
            tap.HpfPrevIn = x;
            tap.HpfPrevOut = hp;

            // Warm soft tube clip
            float driven = MathF.Tanh(hp * 2.4f) * 0.78f;

            // 2-pole cabinet low-pass ~4.2 kHz @ 48 kHz (alpha = 0.35)
            tap.Lpf1 += 0.35f * (driven - tap.Lpf1);
            tap.Lpf2 += 0.35f * (tap.Lpf1 - tap.Lpf2);
            return tap.Lpf2;
        }

        private static float ApplyVocalNoiseGate(OutboundAudioTap tap, float x)
        {
            float abs = MathF.Abs(x);
            if (abs >= 0.008f) // ~ -42 dBFS open
            {
                tap.GateGain = MathF.Min(1.0f, tap.GateGain + 0.025f);
            }
            else if (abs < 0.004f) // ~ -48 dBFS close (60 ms release)
            {
                tap.GateGain = MathF.Max(0.0f, tap.GateGain - 0.00035f);
            }

            return x * tap.GateGain;
        }

        private static void RestoreStemVolume(RemoteAudioChannel ch)
        {
            if (ch.HasCapturedBaseline)
            {
                GlobalAudioHandler.SetVolumeSetting(ch.TargetStem, ch.BaselineStemVolume);
                ch.LastAppliedStemGain = 1.0f;
            }
        }

        private static SongStem ResolveStemForInstrument(Instrument instrument) => instrument switch
        {
            Instrument.Vocals or Instrument.Harmony or Instrument.PartyVocals => SongStem.Vocals,
            Instrument.FiveFretBass or Instrument.SixFretBass or Instrument.ProBass_17Fret or Instrument.ProBass_22Fret => SongStem.Bass,
            Instrument.ProGuitar_17Fret => SongStem.Rhythm,
            _ => SongStem.Guitar,
        };
    }
}
