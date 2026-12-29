#nullable enable
using System;

namespace YARG.Gameplay.Player
{
    /// <summary>
    /// Low-latency (~12.7 ms @ 48 kHz), zero-allocation mono WSOLA cross-correlation pitch shifter
    /// ported from <c>Native/YargAudio/src/dsp/PitchShifter.cpp</c> and tuned specifically for live
    /// Real Guitar monitoring (leaving <c>yarg_audio.dll</c> 100% untouched for full-song stems).
    /// </summary>
    public sealed class LowLatencyGuitarPitchShifter
    {
        public const float MIN_RATIO = 0.5f;
        public const float MAX_RATIO = 2.0f;

        private const double FADE_SECONDS = 0.0035;          // 3.5 ms
        private const double HALF_JUMP_SECONDS = 0.005;      // 5.0 ms
        private const double HALF_SEARCH_SECONDS = 0.004;    // 4.0 ms -> search window [6.0 ms, 14.0 ms]
        private const double RETURN_SEARCH_SECONDS = 0.0015; // 1.5 ms
        private const double SMOOTHING_SECONDS = 0.003;      // 3.0 ms
        private const double RETRY_SECONDS = 0.001;          // 1.0 ms
        private const float GOOD_CORRELATION = 0.80f;
        private const double DECIMATED_RATE = 12000.0;
        private const double GLIDE_PER_FRAME = 0.004;
        private const double RATIO_SNAP = 1e-7;
        private const int MARGIN_FRAMES = 8;
        private const int MIN_CORRELATION_FRAMES = 24;
        private const float SILENCE_ENERGY_PER_FRAME = 1e-10f;
        private const int MIN_SAMPLE_RATE = 8000;
        private const int MAX_SAMPLE_RATE = 384000;

        private int _sampleRate;
        private int _nominalDelay;
        private int _fadeFrames;
        private int _halfJump;
        private int _halfSearch;
        private int _returnSearch;
        private int _retryFrames;
        private int _retryWindow;
        private int _retryCountdown;
        private int _decimation = 1;
        private int _chunkFrames;
        private ulong _ringMask;

        private float[] _ring = Array.Empty<float>();
        private float[] _fadeLinear = Array.Empty<float>();
        private float[] _fadePower = Array.Empty<float>();
        private float[] _scratchA = Array.Empty<float>();
        private float[] _scratchB = Array.Empty<float>();

        private ulong _written;
        private double _smoothing = 1.0;
        private double _target = 1.0;
        private double _ratio = 1.0;
        private double _delay;
        private double _nextDelay;
        private bool _fading;
        private int _fadePosition;
        private float _fadeCurveBlend;
        private ulong _spliceCount;

        public int SampleRate => _sampleRate;
        public int Latency => _nominalDelay;
        public double LatencySeconds => _sampleRate > 0 ? _nominalDelay / (double) _sampleRate : 0.0;
        public double LatencyMilliseconds => LatencySeconds * 1000.0;
        public ulong SpliceCount => _spliceCount;
        public bool IsConfigured => _sampleRate > 0 && _ring.Length > 0;

        public static int LatencyFrames(int sampleRate)
        {
            if (sampleRate < MIN_SAMPLE_RATE || sampleRate > MAX_SAMPLE_RATE)
            {
                return 0;
            }

            return FramesFor(HALF_JUMP_SECONDS, sampleRate) +
                FramesFor(HALF_SEARCH_SECONDS, sampleRate) +
                FramesFor(FADE_SECONDS, sampleRate) +
                MARGIN_FRAMES;
        }

        private static int FramesFor(double seconds, int sampleRate)
        {
            return Math.Max(1, (int) Math.Round(seconds * sampleRate, MidpointRounding.AwayFromZero));
        }

        private static int MaximumDelay(int sampleRate)
        {
            return LatencyFrames(sampleRate) +
                FramesFor(HALF_JUMP_SECONDS, sampleRate) +
                FramesFor(HALF_SEARCH_SECONDS, sampleRate) +
                FramesFor(FADE_SECONDS, sampleRate) +
                MARGIN_FRAMES;
        }

        private static int NextPowerOfTwo(int value)
        {
            int result = 1;
            while (result < value)
            {
                result <<= 1;
            }
            return result;
        }

        public bool Configure(int sampleRate)
        {
            int nominal = LatencyFrames(sampleRate);
            if (nominal == 0)
            {
                return false;
            }

            _sampleRate = sampleRate;
            _nominalDelay = nominal;
            _fadeFrames = FramesFor(FADE_SECONDS, sampleRate);
            _halfJump = FramesFor(HALF_JUMP_SECONDS, sampleRate);
            _halfSearch = FramesFor(HALF_SEARCH_SECONDS, sampleRate);
            _returnSearch = FramesFor(RETURN_SEARCH_SECONDS, sampleRate);
            _retryFrames = FramesFor(RETRY_SECONDS, sampleRate);
            _retryWindow = _halfSearch / 2;
            _decimation = Math.Max(1, (int) Math.Round(sampleRate / DECIMATED_RATE, MidpointRounding.AwayFromZero));
            _smoothing = 1.0 - Math.Exp(-1.0 / (SMOOTHING_SECONDS * sampleRate));

            int maxDelay = MaximumDelay(sampleRate);
            int ringFrames = NextPowerOfTwo(2 * maxDelay + 64);
            _ringMask = (ulong) (ringFrames - 1);
            _chunkFrames = ringFrames - maxDelay - MARGIN_FRAMES;

            int maxSpan = 2 * Math.Max(_halfSearch, _returnSearch);
            _ring = new float[ringFrames];
            _fadeLinear = new float[_fadeFrames];
            _fadePower = new float[_fadeFrames];
            _scratchA = new float[_fadeFrames + 4];
            _scratchB = new float[(maxSpan + _fadeFrames) / _decimation + 8];

            for (int i = 0; i < _fadeFrames; i++)
            {
                double x = (i + 0.5) / _fadeFrames;
                _fadeLinear[i] = (float) (0.5 - 0.5 * Math.Cos(Math.PI * x));
                _fadePower[i] = (float) Math.Sin(0.5 * Math.PI * x);
            }

            _target = 1.0;
            Reset();
            return true;
        }

        public void Reset()
        {
            if (_ring.Length > 0)
            {
                Array.Clear(_ring, 0, _ring.Length);
            }

            _written = _ringMask + 1;
            _ratio = _target;
            _delay = _nominalDelay;
            _nextDelay = _nominalDelay;
            _fading = false;
            _fadePosition = 0;
            _retryCountdown = 0;
        }

        public void SetRatio(float ratio)
        {
            if (!float.IsFinite(ratio))
            {
                ratio = 1.0f;
            }

            _target = Math.Clamp(ratio, MIN_RATIO, MAX_RATIO);
        }

        public void SetSemitones(int semitones)
        {
            int clamped = Math.Clamp(semitones, -12, 12);
            SetRatio(MathF.Pow(2f, clamped / 12f));
        }

        public bool Settled =>
            !_fading && _target == 1.0 && _ratio == 1.0 && _delay == _nominalDelay;

        public void Process(float[] mono, int frames)
        {
            if (mono == null || frames <= 0)
            {
                return;
            }

            Process(mono.AsSpan(0, Math.Min(frames, mono.Length)));
        }

        public void Process(Span<float> mono)
        {
            if (!IsConfigured || mono.IsEmpty)
            {
                return;
            }

            int offset = 0;
            int remaining = mono.Length;
            while (remaining > 0)
            {
                int count = Math.Min(remaining, _chunkFrames);
                Span<float> chunk = mono.Slice(offset, count);
                WriteRing(chunk);
                if (Settled)
                {
                    CopyDelayed(chunk);
                }
                else
                {
                    ProcessShifting(chunk);
                }

                offset += count;
                remaining -= count;
            }
        }

        private void WriteRing(ReadOnlySpan<float> input)
        {
            int frames = input.Length;
            int ringFrames = (int) (_ringMask + 1);
            int start = (int) (_written & _ringMask);
            int first = Math.Min(frames, ringFrames - start);
            input.Slice(0, first).CopyTo(_ring.AsSpan(start, first));
            if (frames > first)
            {
                input.Slice(first, frames - first).CopyTo(_ring.AsSpan(0, frames - first));
            }
            _written += (ulong) frames;
        }

        private void CopyDelayed(Span<float> output)
        {
            int frames = output.Length;
            int ringFrames = (int) (_ringMask + 1);
            int start = (int) ((_written - (ulong) frames - (ulong) _nominalDelay) & _ringMask);
            int first = Math.Min(frames, ringFrames - start);
            _ring.AsSpan(start, first).CopyTo(output.Slice(0, first));
            if (frames > first)
            {
                _ring.AsSpan(0, frames - first).CopyTo(output.Slice(first, frames - first));
            }
        }

        private float ReadTap(ulong frame, double delay)
        {
            double position = (double) frame - delay;
            double whole = Math.Floor(position);
            float t = (float) (position - whole);
            ulong baseIdx = (ulong) (long) whole;

            float ym1 = _ring[(int) ((baseIdx - 1) & _ringMask)];
            float y0 = _ring[(int) (baseIdx & _ringMask)];
            float y1 = _ring[(int) ((baseIdx + 1) & _ringMask)];
            float y2 = _ring[(int) ((baseIdx + 2) & _ringMask)];

            float c1 = 0.5f * (y1 - ym1);
            float c2 = ym1 - 2.5f * y0 + 2.0f * y1 - 0.5f * y2;
            float c3 = 0.5f * (y2 - ym1) + 1.5f * (y0 - y1);
            return ((c3 * t + c2) * t + c1) * t + y0;
        }

        private void ProcessShifting(Span<float> output)
        {
            int frames = output.Length;
            ulong baseFrame = _written - (ulong) frames;
            for (int i = 0; i < frames; i++)
            {
                ulong frame = baseFrame + (ulong) i;
                _ratio += (_target - _ratio) * _smoothing;
                if (Math.Abs(_target - _ratio) < RATIO_SNAP)
                {
                    _ratio = _target;
                }

                float sample;
                if (_fading)
                {
                    int inIdx = _fadePosition;
                    int outIdx = _fadeFrames - 1 - inIdx;
                    float gainIn = _fadeLinear[inIdx] + (_fadePower[inIdx] - _fadeLinear[inIdx]) * _fadeCurveBlend;
                    float gainOut = _fadeLinear[outIdx] + (_fadePower[outIdx] - _fadeLinear[outIdx]) * _fadeCurveBlend;
                    sample = gainOut * ReadTap(frame, _delay) + gainIn * ReadTap(frame, _nextDelay);
                }
                else
                {
                    sample = ReadTap(frame, _delay);
                }

                output[i] = float.IsFinite(sample) ? sample : 0f;

                double step = 1.0 - _ratio;
                _delay += step;
                if (_fading)
                {
                    _nextDelay += step;
                    if (++_fadePosition >= _fadeFrames)
                    {
                        _delay = _nextDelay;
                        _fading = false;
                    }
                }

                if (!_fading)
                {
                    MaybeStartSplice(frame + 1);
                }
            }
        }

        private void MaybeStartSplice(ulong nextFrame)
        {
            long jump = 2L * _halfJump;
            long search = _halfSearch;
            double offset = _delay - _nominalDelay;

            if (_ratio != 1.0)
            {
                long sign = _ratio < 1.0 ? 1L : -1L;
                double drift = sign * offset;
                if (drift >= _halfJump)
                {
                    long centre = sign * jump;
                    StartSplice(nextFrame, centre - search, centre + search, centre,
                        force: drift >= _halfJump + _retryWindow);
                }
                return;
            }

            if (_target != 1.0 || _delay == _nominalDelay)
            {
                return;
            }

            if (Math.Abs(offset) > _returnSearch)
            {
                long centre = (long) Math.Round(offset, MidpointRounding.AwayFromZero);
                long range = _returnSearch;
                StartSplice(nextFrame, centre - range, centre + range, centre, force: true);
                return;
            }

            _delay = Math.Abs(offset) <= GLIDE_PER_FRAME
                ? _nominalDelay
                : _delay - (offset >= 0.0 ? GLIDE_PER_FRAME : -GLIDE_PER_FRAME);
        }

        private void StartSplice(ulong nextFrame, long lagLow, long lagHigh, long fallbackLag, bool force)
        {
            if (_retryCountdown > 0 && !force)
            {
                _retryCountdown--;
                return;
            }

            long start = (long) Math.Floor((double) nextFrame - _delay);
            long available = (long) nextFrame - 2L - start - Math.Max(lagHigh, 0L);
            int length = (int) Math.Clamp(available, 0L, _fadeFrames);

            float correlation = 0f;
            long lag = fallbackLag;
            if (length >= MIN_CORRELATION_FRAMES)
            {
                lag = FindBestLag(start, length, lagLow, lagHigh, fallbackLag, out correlation);
            }

            if (!force && length >= MIN_CORRELATION_FRAMES && correlation < GOOD_CORRELATION)
            {
                _retryCountdown = _retryFrames;
                return;
            }

            _retryCountdown = 0;
            _nextDelay = _delay - lag;
            _fadeCurveBlend = Math.Clamp(1.0f - correlation, 0.0f, 1.0f);
            _fadePosition = 0;
            _fading = true;
            _spliceCount++;
        }

        private float Mono(long frame) => _ring[(int) ((ulong) frame & _ringMask)];

        private long FindBestLag(long start, int length, long lagLow, long lagHigh, long fallbackLag, out float correlation)
        {
            int q = _decimation;
            int coarseLength = length / q;
            float energyA = 0f;
            for (int k = 0; k < coarseLength; k++)
            {
                float value = Mono(start + (long) k * q);
                _scratchA[k] = value;
                energyA += value * value;
            }

            if (coarseLength == 0 || energyA < SILENCE_ENERGY_PER_FRAME * coarseLength)
            {
                correlation = 1.0f;
                return fallbackLag;
            }

            int coarseSteps = (int) ((lagHigh - lagLow) / q);
            int totalCoarseB = coarseSteps + coarseLength;
            for (int m = 0; m < totalCoarseB; m++)
            {
                _scratchB[m] = Mono(start + lagLow + (long) m * q);
            }

            double energyB = 0.0;
            for (int k = 0; k < coarseLength; k++)
            {
                double v = _scratchB[k];
                energyB += v * v;
            }

            double bestScore = -2.0;
            long coarseLag = fallbackLag;
            for (int j = 0; j <= coarseSteps; j++)
            {
                if (j > 0)
                {
                    float leaving = _scratchB[j - 1];
                    float entering = _scratchB[j + coarseLength - 1];
                    energyB = Math.Max(0.0, energyB - leaving * leaving + entering * entering);
                }

                double dot = 0.0;
                for (int k = 0; k < coarseLength; k++)
                {
                    dot += _scratchA[k] * _scratchB[j + k];
                }

                double score = dot / Math.Sqrt(energyA * energyB + 1e-20);
                if (score > bestScore)
                {
                    bestScore = score;
                    coarseLag = lagLow + (long) j * q;
                }
            }

            double fullEnergyA = 0.0;
            for (int k = 0; k < length; k++)
            {
                float v = Mono(start + k);
                _scratchA[k] = v;
                fullEnergyA += v * v;
            }

            long refineLow = Math.Max(lagLow, coarseLag - q + 1);
            long refineHigh = Math.Min(lagHigh, coarseLag + q - 1);
            bestScore = -2.0;
            long bestLag = coarseLag;
            for (long lag = refineLow; lag <= refineHigh; lag++)
            {
                double dot = 0.0;
                double energyLag = 0.0;
                for (int k = 0; k < length; k++)
                {
                    float value = Mono(start + lag + k);
                    dot += _scratchA[k] * value;
                    energyLag += value * value;
                }

                double score = dot / Math.Sqrt(fullEnergyA * energyLag + 1e-20);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestLag = lag;
                }
            }

            correlation = (float) bestScore;
            return bestLag;
        }
    }
}
