#nullable enable
using System;
using YARG.Settings;

namespace YARG.Settings
{
    public enum RealGuitarMonitorTone
    {
        Dry = 0,
        CleanAmp = 1,
        Crunch = 2,
        Acoustic = 3,
    }
}

namespace YARG.Gameplay.Player
{
    /// <summary>
    /// Routing policy for Real Guitar live monitoring across ASIO, WASAPI Exclusive, and Shared outputs.
    /// When YARG owns an ASIO ("ASIO: ") or WASAPI Exclusive ("WASAPI: ") output device, opening a separate
    /// Windows WASAPI Shared stream produces silence in headphones; live monitoring must route directly into
    /// YARG's output mixer push stream.
    /// </summary>
    public static class GuitarMonitorRoutingPolicy
    {
        public const string ASIO_DEVICE_PREFIX = "ASIO: ";
        public const string WASAPI_EXCLUSIVE_PREFIX = "WASAPI: ";

        public static bool IsAsioOutput(string? outputDeviceName)
        {
            return !string.IsNullOrEmpty(outputDeviceName) &&
                outputDeviceName.StartsWith(ASIO_DEVICE_PREFIX, StringComparison.Ordinal);
        }

        public static bool IsWasapiExclusiveOutput(string? outputDeviceName)
        {
            return !string.IsNullOrEmpty(outputDeviceName) &&
                outputDeviceName.StartsWith(WASAPI_EXCLUSIVE_PREFIX, StringComparison.Ordinal);
        }

        public static bool ShouldRouteDirectlyToOutputMixer(string? outputDeviceName, out bool isAsio)
        {
            isAsio = IsAsioOutput(outputDeviceName);
            if (isAsio)
            {
                return true;
            }

            return IsWasapiExclusiveOutput(outputDeviceName);
        }
    }

    /// <summary>
    /// Pure C# controller for Pause HUD live Real Guitar Monitor controls (zero song restart):
    /// 1-click Mute/Hear toggle, 10% volume stepping (0%..200%), and 4-preset amp tone cycling.
    /// </summary>
    public sealed class LiveGuitarMonitorState
    {
        public const float VOLUME_STEP = 0.10f;
        public const float MAX_VOLUME = 2.00f;
        public const float DEFAULT_RESTORE_VOLUME = 0.80f;
        private const float MUTE_EPSILON = 0.001f;

        public float LastNonZeroVolume { get; private set; } = DEFAULT_RESTORE_VOLUME;

        public static bool IsMutedVolume(float volume) => volume <= MUTE_EPSILON;

        public static bool IsAudible(bool hearGuitar, float volume) => hearGuitar && !IsMutedVolume(volume);

        public void SyncFromCurrent(float currentVolume)
        {
            float clamped = Math.Clamp(currentVolume, 0f, MAX_VOLUME);
            if (!IsMutedVolume(clamped))
            {
                LastNonZeroVolume = clamped;
            }
        }

        public (bool HearGuitar, float Volume) StepVolume(bool currentHearGuitar, float currentVolume, int deltaSteps)
        {
            float baseVol = currentHearGuitar ? Math.Clamp(currentVolume, 0f, MAX_VOLUME) : 0f;
            float next = SnapToStep(Math.Clamp(baseVol + deltaSteps * VOLUME_STEP, 0f, MAX_VOLUME), 0.05f);
            if (!IsMutedVolume(next))
            {
                LastNonZeroVolume = next;
                return (true, next);
            }

            return (false, 0f);
        }

        public (bool HearGuitar, float Volume) ToggleHearGuitar(bool currentHearGuitar, float currentVolume)
        {
            float clamped = Math.Clamp(currentVolume, 0f, MAX_VOLUME);
            if (IsAudible(currentHearGuitar, clamped))
            {
                LastNonZeroVolume = clamped;
                return (false, clamped);
            }

            float restore = !IsMutedVolume(clamped)
                ? clamped
                : (!IsMutedVolume(LastNonZeroVolume) ? LastNonZeroVolume : DEFAULT_RESTORE_VOLUME);
            return (true, restore);
        }

        public static RealGuitarMonitorTone CycleTone(RealGuitarMonitorTone current)
        {
            return current switch
            {
                RealGuitarMonitorTone.Dry => RealGuitarMonitorTone.CleanAmp,
                RealGuitarMonitorTone.CleanAmp => RealGuitarMonitorTone.Crunch,
                RealGuitarMonitorTone.Crunch => RealGuitarMonitorTone.Acoustic,
                RealGuitarMonitorTone.Acoustic => RealGuitarMonitorTone.Dry,
                _ => RealGuitarMonitorTone.CleanAmp,
            };
        }

        public static string FormatToneShort(RealGuitarMonitorTone tone)
        {
            return tone switch
            {
                RealGuitarMonitorTone.Dry => "DRY",
                RealGuitarMonitorTone.CleanAmp => "CLEAN AMP",
                RealGuitarMonitorTone.Crunch => "CRUNCH",
                RealGuitarMonitorTone.Acoustic => "ACOUSTIC",
                _ => "CLEAN AMP",
            };
        }

        public static string FormatToneChip(RealGuitarMonitorTone tone) => $"TONE: {FormatToneShort(tone)}";

        public static string FormatVolumePill(bool hearGuitar, float volume)
        {
            if (!IsAudible(hearGuitar, volume))
            {
                return "MUTED";
            }

            int pct = (int) Math.Round(Math.Clamp(volume, 0f, MAX_VOLUME) * 100f);
            return $"{pct}%";
        }

        public static string FormatToggleButtonLabel(bool hearGuitar, float volume)
        {
            return IsAudible(hearGuitar, volume) ? "MUTE GUITAR" : "HEAR GUITAR";
        }

        private static float SnapToStep(float value, float step)
        {
            if (step <= 0f)
            {
                return Math.Clamp(value, 0f, MAX_VOLUME);
            }

            return Math.Clamp((float) (Math.Round(value / step) * step), 0f, MAX_VOLUME);
        }
    }

    /// <summary>
    /// Zero-latency, zero-allocation real-time mono preamp makeup gain, noise gate, amp/cabinet tone shaper,
    /// and soft safety limiter for live Real Guitar monitoring (processes ONLY the monitor output buffer;
    /// raw input to <c>RealGuitarNoteDetector</c> is never touched).
    /// </summary>
    public sealed class GuitarMonitorToneProcessor
    {
        private const int MIN_SAMPLE_RATE = 8000;
        private const int MAX_SAMPLE_RATE = 384000;

        // Input conditioning: ~70 Hz DC-blocking high-pass + smooth -60 dB noise gate
        private const float DC_HIGHPASS_HZ = 70.0f;
        private const float CRUNCH_TIGHT_HP_HZ = 115.0f;
        private const float GATE_OPEN_THRESHOLD = 0.00112f;  // ~ -59 dBFS
        private const float GATE_CLOSE_THRESHOLD = 0.00071f; // ~ -63 dBFS (centered around -60 dB = 0.001)
        private const float GATE_ATTACK_SECONDS = 0.002f;    // ~2 ms fast pick-preserving open
        private const float GATE_HOLD_SECONDS = 0.025f;      // 25 ms hold against sustain chatter
        private const float GATE_RELEASE_SECONDS = 0.120f;   // ~120 ms smooth decay

        // Calibrated preset preamp gains (lifts -25..-44 dB Rocksmith USB DI cleanly alongside mastered songs)
        private const float DRY_GAIN = 4.20f;                // ~+12.5 dB clean transparent boost
        private const float CLEAN_AMP_PRE_GAIN = 6.50f;      // ~+16.3 dB warm clean preamp
        private const float CLEAN_AMP_POST_TRIM = 1.30f;     // cabinet warmth compensation -> loud, full clean tone
        private const float CRUNCH_DRIVE_GAIN = 13.50f;      // ~+22.6 dB tube overdrive
        private const float CRUNCH_TUBE_BIAS = 0.14f;        // asymmetric even-harmonic tube bias
        private const float CRUNCH_TUBE_BIAS_OFFSET = 0.13909245f; // tanh(0.14f) so 0 -> 0 with zero DC step
        private const float CRUNCH_OUTPUT_TRIM = 0.76f;      // level-matched to CleanAmp
        private const float ACOUSTIC_PRE_GAIN = 5.30f;       // ~+14.5 dB clean acoustic preamp

        // Brickwall C^1 soft safety ceiling (~0.85 peak, strictly < 0.90)
        private const float LIMITER_KNEE = 0.65f;
        private const float LIMITER_HEADROOM = 0.20f;        // 0.65 + 0.20 * tanh(...) -> 0.85 ceiling
        public const float SAFETY_CEILING = LIMITER_KNEE + LIMITER_HEADROOM;

        private struct Biquad
        {
            private float _b0, _b1, _b2, _a1, _a2;
            private float _z1, _z2;

            public void ConfigureLowPass(int sampleRate, double cutoffHz, double q)
            {
                double clampedHz = Math.Clamp(cutoffHz, 40.0, sampleRate * 0.45);
                double w0 = 2.0 * Math.PI * clampedHz / sampleRate;
                double cosW0 = Math.Cos(w0);
                double sinW0 = Math.Sin(w0);
                double alpha = sinW0 / (2.0 * Math.Max(0.1, q));
                double invA0 = 1.0 / (1.0 + alpha);

                _b0 = (float) ((1.0 - cosW0) * 0.5 * invA0);
                _b1 = (float) ((1.0 - cosW0) * invA0);
                _b2 = _b0;
                _a1 = (float) (-2.0 * cosW0 * invA0);
                _a2 = (float) ((1.0 - alpha) * invA0);
            }

            public void ConfigurePeaking(int sampleRate, double centerHz, double q, double gainDb)
            {
                double clampedHz = Math.Clamp(centerHz, 40.0, sampleRate * 0.45);
                double a = Math.Pow(10.0, gainDb / 40.0);
                double w0 = 2.0 * Math.PI * clampedHz / sampleRate;
                double cosW0 = Math.Cos(w0);
                double sinW0 = Math.Sin(w0);
                double alpha = sinW0 / (2.0 * Math.Max(0.1, q));
                double invA0 = 1.0 / (1.0 + alpha / a);

                _b0 = (float) ((1.0 + alpha * a) * invA0);
                _b1 = (float) (-2.0 * cosW0 * invA0);
                _b2 = (float) ((1.0 - alpha * a) * invA0);
                _a1 = (float) (-2.0 * cosW0 * invA0);
                _a2 = (float) ((1.0 - alpha / a) * invA0);
            }

            public float Process(float x)
            {
                float y = _b0 * x + _z1;
                _z1 = _b1 * x - _a1 * y + _z2;
                _z2 = _b2 * x - _a2 * y;
                return y;
            }

            public void Reset()
            {
                _z1 = 0f;
                _z2 = 0f;
            }
        }

        private int _sampleRate;
        private float _hpAlpha;
        private float _hpPrevIn;
        private float _hpPrevOut;

        private float _crunchHpAlpha;
        private float _crunchHpPrevIn;
        private float _crunchHpPrevOut;

        private float _envAttackCoeff;
        private float _envReleaseCoeff;
        private float _gateAttackCoeff;
        private float _gateReleaseCoeff;
        private int _gateHoldSamples;
        private int _gateHoldRemaining;
        private bool _gateOpen;
        private float _envelope;
        private float _gateGain;

        private Biquad _cleanWarmthEq;
        private Biquad _cleanCabLp;
        private Biquad _crunchPresenceEq;
        private Biquad _crunchCabLp;
        private Biquad _acousticBodyEq;
        private Biquad _acousticSparkleEq;
        private RealGuitarMonitorTone _lastActiveTone = RealGuitarMonitorTone.CleanAmp;

        public int SampleRate => _sampleRate;

        public GuitarMonitorToneProcessor(int sampleRate = 48000)
        {
            Configure(sampleRate);
        }

        public void Configure(int sampleRate)
        {
            int sr = Math.Clamp(sampleRate, MIN_SAMPLE_RATE, MAX_SAMPLE_RATE);
            if (_sampleRate == sr)
            {
                return;
            }

            _sampleRate = sr;
            _hpAlpha = (float) Math.Exp(-2.0 * Math.PI * DC_HIGHPASS_HZ / sr);
            _crunchHpAlpha = (float) Math.Exp(-2.0 * Math.PI * CRUNCH_TIGHT_HP_HZ / sr);

            _envAttackCoeff = 1f - (float) Math.Exp(-1.0 / (0.001 * sr));
            _envReleaseCoeff = 1f - (float) Math.Exp(-1.0 / (0.025 * sr));
            _gateAttackCoeff = 1f - (float) Math.Exp(-1.0 / (GATE_ATTACK_SECONDS * sr));
            _gateReleaseCoeff = 1f - (float) Math.Exp(-1.0 / (GATE_RELEASE_SECONDS * sr));
            _gateHoldSamples = Math.Max(1, (int) Math.Round(GATE_HOLD_SECONDS * sr));

            // CleanAmp: gentle 220 Hz cabinet warmth + 2-pole 4.8 kHz smooth cabinet rolloff
            _cleanWarmthEq.ConfigurePeaking(sr, 220.0, 0.75, 3.0);
            _cleanCabLp.ConfigureLowPass(sr, 4800.0, 0.707);

            // Crunch: 2.2 kHz rock presence push + 3.8 kHz guitar speaker cabinet low-pass
            _crunchPresenceEq.ConfigurePeaking(sr, 2200.0, 0.85, 3.5);
            _crunchCabLp.ConfigureLowPass(sr, 3800.0, 0.78);

            // Acoustic: 200 Hz warm body + 4.0 kHz acoustic sparkle
            _acousticBodyEq.ConfigurePeaking(sr, 200.0, 0.80, 3.0);
            _acousticSparkleEq.ConfigurePeaking(sr, 4000.0, 0.85, 3.5);

            Reset();
        }

        public void Reset()
        {
            _hpPrevIn = 0f;
            _hpPrevOut = 0f;
            _crunchHpPrevIn = 0f;
            _crunchHpPrevOut = 0f;
            _gateHoldRemaining = 0;
            _gateOpen = false;
            _envelope = 0f;
            _gateGain = 0f;
            ResetAmpFilters();
        }

        private void ResetAmpFilters()
        {
            _crunchHpPrevIn = 0f;
            _crunchHpPrevOut = 0f;
            _cleanWarmthEq.Reset();
            _cleanCabLp.Reset();
            _crunchPresenceEq.Reset();
            _crunchCabLp.Reset();
            _acousticBodyEq.Reset();
            _acousticSparkleEq.Reset();
        }

        public static RealGuitarMonitorTone ResolveEffectiveTone(RealGuitarMonitorTone requested, bool isTuning)
        {
            // During tuning, avoid Crunch distortion so open strings sound clean and transparent
            if (isTuning && requested == RealGuitarMonitorTone.Crunch)
            {
                return RealGuitarMonitorTone.CleanAmp;
            }

            return requested;
        }

        /// <summary>
        /// Stage 1 (pre-pitch-shift): DC-blocking ~70 Hz high-pass and smooth -60 dB noise gate.
        /// Copies conditioned samples from <paramref name="input"/> to <paramref name="output"/> without mutating <paramref name="input"/>.
        /// </summary>
        public void ProcessInputConditioning(ReadOnlySpan<float> input, Span<float> output)
        {
            int count = Math.Min(input.Length, output.Length);
            for (int i = 0; i < count; i++)
            {
                float raw = input[i];
                if (!float.IsFinite(raw))
                {
                    _hpPrevIn = 0f;
                    _hpPrevOut = 0f;
                    output[i] = 0f;
                    continue;
                }

                // 1-pole DC-blocking high-pass (~70 Hz)
                float hp = _hpAlpha * (_hpPrevOut + raw - _hpPrevIn);
                _hpPrevIn = raw;
                _hpPrevOut = hp;

                // Envelope follower + hysteresis noise gate (-60 dB threshold)
                float abs = MathF.Abs(hp);
                float envCoeff = abs > _envelope ? _envAttackCoeff : _envReleaseCoeff;
                _envelope += (abs - _envelope) * envCoeff;

                if (_envelope >= GATE_OPEN_THRESHOLD)
                {
                    _gateOpen = true;
                    _gateHoldRemaining = _gateHoldSamples;
                }
                else if (_gateOpen)
                {
                    if (_envelope >= GATE_CLOSE_THRESHOLD)
                    {
                        _gateHoldRemaining = _gateHoldSamples;
                    }
                    else if (_gateHoldRemaining > 0)
                    {
                        _gateHoldRemaining--;
                    }
                    else
                    {
                        _gateOpen = false;
                    }
                }

                float targetGate = _gateOpen ? 1f : 0f;
                float gateCoeff = targetGate > _gateGain ? _gateAttackCoeff : _gateReleaseCoeff;
                _gateGain += (targetGate - _gateGain) * gateCoeff;

                float gated = hp * _gateGain;
                output[i] = float.IsFinite(gated) ? gated : 0f;
            }
        }

        /// <summary>
        /// Stage 2 (post-pitch-shift): Preset preamp makeup gain, amp/cabinet voicing EQ, and 0.85 soft safety limiter.
        /// </summary>
        public void ProcessAmpAndSafety(Span<float> buffer, RealGuitarMonitorTone requestedTone, bool isTuning = false)
        {
            RealGuitarMonitorTone tone = ResolveEffectiveTone(requestedTone, isTuning);
            if (tone != _lastActiveTone)
            {
                ResetAmpFilters();
                _lastActiveTone = tone;
            }

            for (int i = 0; i < buffer.Length; i++)
            {
                float x = buffer[i];
                if (!float.IsFinite(x))
                {
                    ResetAmpFilters();
                    buffer[i] = 0f;
                    continue;
                }

                float shaped;
                switch (tone)
                {
                    case RealGuitarMonitorTone.Dry:
                        shaped = x * DRY_GAIN;
                        break;

                    case RealGuitarMonitorTone.Crunch:
                    {
                        float tight = _crunchHpAlpha * (_crunchHpPrevOut + x - _crunchHpPrevIn);
                        _crunchHpPrevIn = x;
                        _crunchHpPrevOut = tight;

                        float driven = tight * CRUNCH_DRIVE_GAIN;
                        float tube = MathF.Tanh(driven + CRUNCH_TUBE_BIAS) - CRUNCH_TUBE_BIAS_OFFSET;
                        float pres = _crunchPresenceEq.Process(tube);
                        shaped = _crunchCabLp.Process(pres) * CRUNCH_OUTPUT_TRIM;
                        break;
                    }

                    case RealGuitarMonitorTone.Acoustic:
                    {
                        float pre = x * ACOUSTIC_PRE_GAIN;
                        float body = _acousticBodyEq.Process(pre);
                        shaped = _acousticSparkleEq.Process(body);
                        break;
                    }

                    case RealGuitarMonitorTone.CleanAmp:
                    default:
                    {
                        float pre = x * CLEAN_AMP_PRE_GAIN;
                        // Subtle warm tube-clean compression above ~0.35 while preserving clean dynamic pick feel
                        float warmSat = 0.78f * MathF.Tanh(pre / 0.78f);
                        float warm = _cleanWarmthEq.Process(warmSat);
                        shaped = _cleanCabLp.Process(warm) * CLEAN_AMP_POST_TRIM;
                        break;
                    }
                }

                if (!float.IsFinite(shaped))
                {
                    ResetAmpFilters();
                    buffer[i] = 0f;
                    continue;
                }

                // Smooth C^1 brickwall safety ceiling (~0.85 peak, never clips or blasts)
                float absOut = MathF.Abs(shaped);
                if (absOut > LIMITER_KNEE)
                {
                    float limited = LIMITER_KNEE + LIMITER_HEADROOM * MathF.Tanh((absOut - LIMITER_KNEE) / LIMITER_HEADROOM);
                    shaped = shaped >= 0f ? limited : -limited;
                }

                buffer[i] = float.IsFinite(shaped) ? Math.Clamp(shaped, -SAFETY_CEILING, SAFETY_CEILING) : 0f;
            }
        }

        /// <summary>
        /// Full zero-latency mono monitor processing chain (<see cref="ProcessInputConditioning"/> + <see cref="ProcessAmpAndSafety"/>).
        /// Never mutates <paramref name="input"/>.
        /// </summary>
        public void Process(ReadOnlySpan<float> input, Span<float> output, RealGuitarMonitorTone requestedTone, bool isTuning = false)
        {
            int count = Math.Min(input.Length, output.Length);
            Span<float> slice = output.Slice(0, count);
            ProcessInputConditioning(input.Slice(0, count), slice);
            ProcessAmpAndSafety(slice, requestedTone, isTuning);
        }
    }
}
