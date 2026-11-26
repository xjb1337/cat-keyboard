using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using CatKeyboard.Models;

namespace CatKeyboard.Services
{
    public enum CatSoundEffect
    {
        KeyTap = 0,
        KeySpace = 1,
        MouseClickLeft = 2,
        MouseClickRight = 3,
        MouseScroll = 4,
        MeowSiamese = 5,
        MeowBlue = 6,
        Purr = 7,
        Bell = 8,
        Boop = 9,
        EarTickle = 10,
        HighFive = 11,
        BadgeChime = 12,
        ShiftDay = 13,
        ShiftNight = 14
    }

    public sealed class SoundEngine : IDisposable
    {
        private const int SampleRate = 22050;
        private const int BufferCount = 4;
        private const int BufferSamples = 448; // ~20ms per chunk for snappy low-latency feel
        private const int MaxVoices = 12;

        private const uint WAVE_MAPPER = 0xFFFFFFFFu;
        private const uint CALLBACK_EVENT = 0x00050000u;
        private const uint WHDR_DONE = 0x00000001u;

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [DllImport("winmm.dll")]
        private static extern int waveOutOpen(out IntPtr hWaveOut, uint uDeviceID, ref WAVEFORMATEX lpFormat, IntPtr dwCallback, IntPtr dwInstance, uint fdwOpen);

        [DllImport("winmm.dll")]
        private static extern int waveOutPrepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, uint uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutUnprepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, uint uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutWrite(IntPtr hWaveOut, IntPtr lpWaveOutHdr, uint uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutReset(IntPtr hWaveOut);

        [DllImport("winmm.dll")]
        private static extern int waveOutClose(IntPtr hWaveOut);

        private sealed class ActiveVoice
        {
            public float[] Samples;
            public double Position;
            public double PitchRatio;
            public float Gain;
        }

        private readonly object _lock = new object();
        private readonly Dictionary<CatSoundEffect, float[]> _clips = new Dictionary<CatSoundEffect, float[]>();
        private readonly List<ActiveVoice> _voices = new List<ActiveVoice>(MaxVoices);
        private readonly Random _rng = new Random();

        private volatile bool _enabled;
        private volatile float _masterVolume = 0.55f;
        private volatile bool _running;
        private volatile bool _disposed;

        private Thread _audioThread;
        private AutoResetEvent _bufferEvent;

        public SoundEngine()
        {
            PreSynthesizeClips();
        }

        public bool Enabled
        {
            get { return _enabled; }
            set
            {
                if (_disposed) return;
                if (_enabled == value) return;
                _enabled = value;
                if (value)
                {
                    StartAudioThread();
                }
                else
                {
                    StopAudioThread(true);
                }
            }
        }

        public double Volume
        {
            get { return _masterVolume; }
            set
            {
                double v = value;
                if (v < 0.0) v = 0.0;
                if (v > 1.0) v = 1.0;
                _masterVolume = (float)v;
            }
        }

        public void Play(CatSoundEffect effect)
        {
            if (!_enabled || _disposed || _masterVolume <= 0.01f) return;

            float[] clip;
            if (!_clips.TryGetValue(effect, out clip) || clip == null)
            {
                return;
            }

            double pitch = 1.0;
            float gain = 1.0f;

            if (effect == CatSoundEffect.KeyTap)
            {
                pitch = 0.92 + _rng.NextDouble() * 0.18;
                gain = 0.72f;
            }
            else if (effect == CatSoundEffect.KeySpace)
            {
                pitch = 0.96 + _rng.NextDouble() * 0.08;
                gain = 0.80f;
            }
            else if (effect == CatSoundEffect.MouseClickLeft || effect == CatSoundEffect.MouseClickRight)
            {
                pitch = 0.95 + _rng.NextDouble() * 0.10;
                gain = 0.65f;
            }
            else if (effect == CatSoundEffect.MouseScroll)
            {
                pitch = 0.94 + _rng.NextDouble() * 0.14;
                gain = 0.42f;
            }
            else if (effect == CatSoundEffect.MeowSiamese || effect == CatSoundEffect.MeowBlue)
            {
                pitch = 0.95 + _rng.NextDouble() * 0.11;
                gain = 0.86f;
            }
            else if (effect == CatSoundEffect.Bell)
            {
                pitch = 0.97 + _rng.NextDouble() * 0.06;
                gain = 0.75f;
            }
            else if (effect == CatSoundEffect.Purr)
            {
                gain = 0.78f;
            }

            lock (_lock)
            {
                if (_voices.Count >= MaxVoices)
                {
                    _voices.RemoveAt(0);
                }
                _voices.Add(new ActiveVoice
                {
                    Samples = clip,
                    Position = 0.0,
                    PitchRatio = pitch,
                    Gain = gain
                });
            }
        }

        public void PlayMeow(CatVariant variant)
        {
            Play(variant == CatVariant.Black ? CatSoundEffect.MeowBlue : CatSoundEffect.MeowSiamese);
        }

        private void StartAudioThread()
        {
            lock (_lock)
            {
                if (_running || _disposed) return;
                _running = true;
                _bufferEvent = new AutoResetEvent(false);
                _audioThread = new Thread(AudioThreadLoop);
                _audioThread.IsBackground = true;
                _audioThread.Priority = ThreadPriority.AboveNormal;
                _audioThread.Name = "CatKeyboard.AudioMixer";
                _audioThread.Start();
            }
        }

        private void StopAudioThread(bool waitForExit)
        {
            Thread t = null;
            AutoResetEvent ev = null;
            lock (_lock)
            {
                if (!_running) return;
                _running = false;
                _voices.Clear();
                t = _audioThread;
                ev = _bufferEvent;
                _audioThread = null;
                _bufferEvent = null;
            }

            if (ev != null)
            {
                try { ev.Set(); } catch { }
            }
            if (waitForExit && t != null && t.IsAlive)
            {
                try { t.Join(500); } catch { }
            }
        }

        private void AudioThreadLoop()
        {
            IntPtr hWaveOut = IntPtr.Zero;
            AutoResetEvent ev;
            lock (_lock)
            {
                ev = _bufferEvent;
            }
            if (ev == null) return;

            WAVEFORMATEX fmt = new WAVEFORMATEX
            {
                wFormatTag = 1,
                nChannels = 1,
                nSamplesPerSec = (uint)SampleRate,
                wBitsPerSample = 16,
                nBlockAlign = 2,
                nAvgBytesPerSec = (uint)(SampleRate * 2),
                cbSize = 0
            };

            IntPtr eventHandle = ev.SafeWaitHandle.DangerousGetHandle();
            int openRes = waveOutOpen(out hWaveOut, WAVE_MAPPER, ref fmt, eventHandle, IntPtr.Zero, CALLBACK_EVENT);
            if (openRes != 0 || hWaveOut == IntPtr.Zero)
            {
                _running = false;
                try { ev.Dispose(); } catch { }
                return;
            }

            uint hdrSize = (uint)Marshal.SizeOf(typeof(WAVEHDR));
            short[][] pcmBuffers = new short[BufferCount][];
            GCHandle[] pcmHandles = new GCHandle[BufferCount];
            IntPtr[] hdrPtrs = new IntPtr[BufferCount];
            bool[] prepared = new bool[BufferCount];

            try
            {
                for (int i = 0; i < BufferCount; i++)
                {
                    pcmBuffers[i] = new short[BufferSamples];
                    pcmHandles[i] = GCHandle.Alloc(pcmBuffers[i], GCHandleType.Pinned);
                    hdrPtrs[i] = Marshal.AllocHGlobal((int)hdrSize);

                    WAVEHDR hdr = new WAVEHDR
                    {
                        lpData = pcmHandles[i].AddrOfPinnedObject(),
                        dwBufferLength = (uint)(BufferSamples * 2),
                        dwFlags = 0
                    };
                    Marshal.StructureToPtr(hdr, hdrPtrs[i], false);

                    if (waveOutPrepareHeader(hWaveOut, hdrPtrs[i], hdrSize) == 0)
                    {
                        prepared[i] = true;
                        MixIntoBuffer(pcmBuffers[i]);
                        waveOutWrite(hWaveOut, hdrPtrs[i], hdrSize);
                    }
                }

                while (_running)
                {
                    ev.WaitOne(25);
                    if (!_running) break;

                    for (int i = 0; i < BufferCount; i++)
                    {
                        if (!prepared[i]) continue;
                        WAVEHDR hdr = (WAVEHDR)Marshal.PtrToStructure(hdrPtrs[i], typeof(WAVEHDR));
                        if ((hdr.dwFlags & WHDR_DONE) != 0)
                        {
                            MixIntoBuffer(pcmBuffers[i]);
                            waveOutWrite(hWaveOut, hdrPtrs[i], hdrSize);
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                try { waveOutReset(hWaveOut); } catch { }
                for (int i = 0; i < BufferCount; i++)
                {
                    if (prepared[i] && hdrPtrs[i] != IntPtr.Zero)
                    {
                        try { waveOutUnprepareHeader(hWaveOut, hdrPtrs[i], hdrSize); } catch { }
                    }
                    if (hdrPtrs[i] != IntPtr.Zero)
                    {
                        Marshal.FreeHGlobal(hdrPtrs[i]);
                    }
                    if (pcmHandles[i].IsAllocated)
                    {
                        pcmHandles[i].Free();
                    }
                }
                try { waveOutClose(hWaveOut); } catch { }
                try { ev.Dispose(); } catch { }
            }
        }

        private void MixIntoBuffer(short[] dest)
        {
            Array.Clear(dest, 0, dest.Length);
            float vol = _masterVolume;

            lock (_lock)
            {
                if (_voices.Count == 0) return;

                for (int i = 0; i < dest.Length; i++)
                {
                    double sum = 0.0;
                    for (int v = _voices.Count - 1; v >= 0; v--)
                    {
                        ActiveVoice voice = _voices[v];
                        int idx = (int)voice.Position;
                        if (idx >= voice.Samples.Length - 1)
                        {
                            _voices.RemoveAt(v);
                            continue;
                        }
                        double frac = voice.Position - idx;
                        double s = voice.Samples[idx] + (voice.Samples[idx + 1] - voice.Samples[idx]) * frac;
                        sum += s * voice.Gain;
                        voice.Position += voice.PitchRatio;
                    }

                    // Gentle soft-clipping limiter so simultaneous keys + chimes never distort
                    double scaled = Math.Tanh(sum * vol * 1.15);
                    int pcm = (int)(scaled * 30000.0);
                    if (pcm > 32767) pcm = 32767;
                    if (pcm < -32768) pcm = -32768;
                    dest[i] = (short)pcm;
                }
            }
        }

        private void PreSynthesizeClips()
        {
            _clips[CatSoundEffect.KeyTap] = SynthMechanicalKey(235.0, 0.042, 0.42);
            _clips[CatSoundEffect.KeySpace] = SynthMechanicalKey(152.0, 0.056, 0.50);
            _clips[CatSoundEffect.MouseClickLeft] = SynthMouseClick(2450.0, 0.022);
            _clips[CatSoundEffect.MouseClickRight] = SynthMouseClick(1980.0, 0.022);
            _clips[CatSoundEffect.MouseScroll] = SynthMouseScroll();
            _clips[CatSoundEffect.MeowSiamese] = SynthMeow(610.0, 775.0, 515.0, 0.27);
            _clips[CatSoundEffect.MeowBlue] = SynthMeow(450.0, 555.0, 380.0, 0.30);
            _clips[CatSoundEffect.Purr] = SynthPurr(0.42);
            _clips[CatSoundEffect.Bell] = SynthBell(0.28);
            _clips[CatSoundEffect.Boop] = SynthBoop();
            _clips[CatSoundEffect.EarTickle] = SynthEarTickle();
            _clips[CatSoundEffect.HighFive] = SynthHighFive();
            _clips[CatSoundEffect.BadgeChime] = SynthArpeggio(new double[] { 1046.5, 1318.5, 1568.0 }, 0.055, 0.19);
            _clips[CatSoundEffect.ShiftDay] = SynthArpeggio(new double[] { 523.25, 659.25, 783.99, 1046.5 }, 0.075, 0.24);
            _clips[CatSoundEffect.ShiftNight] = SynthArpeggio(new double[] { 783.99, 659.25, 587.33, 523.25 }, 0.085, 0.26);
        }

        private float[] SynthMechanicalKey(double baseFreq, double durationSec, double thockAmp)
        {
            int n = (int)(SampleRate * durationSec);
            float[] buf = new float[n];
            Random r = new Random(101);
            double phase = 0.0;
            double lpNoise = 0.0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                // Creamy keycap "thock" body resonance with quick pitch drop
                double freq = baseFreq * (1.0 + 0.95 * Math.Exp(-t * 155.0));
                phase += 2.0 * Math.PI * freq / SampleRate;
                double body = Math.Sin(phase) * Math.Exp(-t * 82.0) * thockAmp;

                // Subtle tactile switch snap in the first 7ms
                double rawNoise = r.NextDouble() * 2.0 - 1.0;
                lpNoise = lpNoise * 0.62 + rawNoise * 0.38;
                double snap = lpNoise * Math.Exp(-t * 360.0) * 0.38;

                double env = (i < 18) ? (i / 18.0) : 1.0;
                buf[i] = (float)((body + snap) * env);
            }
            return buf;
        }

        private float[] SynthMouseClick(double clickFreq, double durationSec)
        {
            int n = (int)(SampleRate * durationSec);
            float[] buf = new float[n];
            Random r = new Random(202);
            double lp = 0.0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double raw = r.NextDouble() * 2.0 - 1.0;
                lp = lp * 0.35 + raw * 0.65;
                double tick = (Math.Sin(2.0 * Math.PI * clickFreq * t) * 0.42 + (raw - lp) * 0.55) * Math.Exp(-t * 280.0);
                double body = Math.Sin(2.0 * Math.PI * 360.0 * t) * Math.Exp(-t * 160.0) * 0.22;
                double env = (i < 10) ? (i / 10.0) : 1.0;
                buf[i] = (float)((tick + body) * env * 0.85);
            }
            return buf;
        }

        private float[] SynthMouseScroll()
        {
            int n = (int)(SampleRate * 0.014);
            float[] buf = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double s = Math.Sin(2.0 * Math.PI * 1250.0 * t) * Math.Exp(-t * 340.0) * 0.45;
                buf[i] = (float)s;
            }
            return buf;
        }

        private float[] SynthMeow(double startHz, double peakHz, double endHz, double durationSec)
        {
            int n = (int)(SampleRate * durationSec);
            float[] buf = new float[n];
            double phase = 0.0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double u = t / durationSec;

                // Smooth cat-like pitch arc: gentle rise to "ia" peak, soft glide down to "ow"
                double freq;
                if (u < 0.34)
                {
                    double a = u / 0.34;
                    freq = startHz + (peakHz - startHz) * Math.Sin(a * Math.PI * 0.5);
                }
                else
                {
                    double a = (u - 0.34) / 0.66;
                    freq = peakHz + (endHz - peakHz) * (a * a * (3.0 - 2.0 * a));
                }

                // Subtle cute vocal vibrato
                freq *= (1.0 + Math.Sin(2.0 * Math.PI * 6.5 * t) * 0.012);
                phase += 2.0 * Math.PI * freq / SampleRate;

                // Soft vocal harmonic blend (warm rounded vowel timbre)
                double vowelShift = Math.Sin(u * Math.PI);
                double wave =
                    Math.Sin(phase) * 0.62 +
                    Math.Sin(phase * 2.0) * (0.24 + 0.14 * vowelShift) +
                    Math.Sin(phase * 3.0) * (0.09 + 0.08 * vowelShift) +
                    Math.Sin(phase * 4.0) * 0.04 * vowelShift;

                double attack = Math.Min(1.0, u / 0.14);
                double release = Math.Min(1.0, (1.0 - u) / 0.28);
                double env = attack * release;

                buf[i] = (float)(wave * env * 0.44);
            }
            return buf;
        }

        private float[] SynthPurr(double durationSec)
        {
            int n = (int)(SampleRate * durationSec);
            float[] buf = new float[n];
            Random r = new Random(303);
            double lp1 = 0.0;
            double lp2 = 0.0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double u = t / durationSec;

                // Cozy 26Hz purr flutter modulating a soft warm chest rumble
                double flutter = 0.55 + 0.45 * Math.Sin(2.0 * Math.PI * 26.0 * t);
                double tone = Math.Sin(2.0 * Math.PI * 82.0 * t) * 0.45 + Math.Sin(2.0 * Math.PI * 164.0 * t) * 0.18;

                double noise = r.NextDouble() * 2.0 - 1.0;
                lp1 = lp1 * 0.88 + noise * 0.12;
                lp2 = lp2 * 0.86 + lp1 * 0.14;

                double env = Math.Sin(u * Math.PI);
                buf[i] = (float)((tone + lp2 * 0.95) * flutter * env * 0.48);
            }
            return buf;
        }

        private float[] SynthBell(double durationSec)
        {
            int n = (int)(SampleRate * durationSec);
            float[] buf = new float[n];

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                // Sparkling cat-collar metal bell partials
                double s =
                    Math.Sin(2.0 * Math.PI * 2637.0 * t) * Math.Exp(-t * 14.0) * 0.42 +
                    Math.Sin(2.0 * Math.PI * 3951.0 * t) * Math.Exp(-t * 20.0) * 0.26 +
                    Math.Sin(2.0 * Math.PI * 5320.0 * t) * Math.Exp(-t * 28.0) * 0.16;
                // Tiny secondary jingle bounce at 55ms
                if (t > 0.055)
                {
                    double t2 = t - 0.055;
                    s += (Math.Sin(2.0 * Math.PI * 2793.0 * t2) * Math.Exp(-t2 * 16.0) * 0.28 +
                          Math.Sin(2.0 * Math.PI * 4186.0 * t2) * Math.Exp(-t2 * 22.0) * 0.16);
                }
                double env = (i < 24) ? (i / 24.0) : 1.0;
                buf[i] = (float)(s * env * 0.55);
            }
            return buf;
        }

        private float[] SynthBoop()
        {
            double dur = 0.105;
            int n = (int)(SampleRate * dur);
            float[] buf = new float[n];
            double phase = 0.0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double u = t / dur;
                double freq = 340.0 + 360.0 * Math.Sin(u * Math.PI * 0.72);
                phase += 2.0 * Math.PI * freq / SampleRate;
                double env = Math.Sin(u * Math.PI) * Math.Exp(-t * 8.0);
                buf[i] = (float)(Math.Sin(phase) * env * 0.52);
            }
            return buf;
        }

        private float[] SynthEarTickle()
        {
            double dur = 0.095;
            int n = (int)(SampleRate * dur);
            float[] buf = new float[n];
            double phase = 0.0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double u = t / dur;
                double freq = 660.0 + 340.0 * u + Math.Sin(t * 95.0) * 35.0;
                phase += 2.0 * Math.PI * freq / SampleRate;
                double env = Math.Sin(u * Math.PI);
                buf[i] = (float)((Math.Sin(phase) * 0.7 + Math.Sin(phase * 2.0) * 0.2) * env * 0.34);
            }
            return buf;
        }

        private float[] SynthHighFive()
        {
            double dur = 0.18;
            int n = (int)(SampleRate * dur);
            float[] buf = new float[n];
            Random r = new Random(404);
            double lp = 0.0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                // Soft cushioned paw pat
                double noise = r.NextDouble() * 2.0 - 1.0;
                lp = lp * 0.58 + noise * 0.42;
                double pat = (lp * 0.55 + Math.Sin(2.0 * Math.PI * 240.0 * t) * 0.45) * Math.Exp(-t * 95.0);
                // Happy tiny pop chime right after pat
                double pop = (Math.Sin(2.0 * Math.PI * 880.0 * t) * 0.32 + Math.Sin(2.0 * Math.PI * 1318.5 * t) * 0.20) * Math.Exp(-t * 22.0);
                double env = (i < 16) ? (i / 16.0) : 1.0;
                buf[i] = (float)((pat * 0.65 + pop * 0.55) * env * 0.72);
            }
            return buf;
        }

        private float[] SynthArpeggio(double[] freqs, double stepSec, double noteDurSec)
        {
            double totalSec = stepSec * (freqs.Length - 1) + noteDurSec;
            int n = (int)(SampleRate * totalSec);
            float[] buf = new float[n];

            for (int k = 0; k < freqs.Length; k++)
            {
                int startSample = (int)(k * stepSec * SampleRate);
                int len = (int)(noteDurSec * SampleRate);
                double f = freqs[k];
                for (int i = 0; i < len && (startSample + i) < n; i++)
                {
                    double t = (double)i / SampleRate;
                    double attack = (i < 60) ? (i / 60.0) : 1.0;
                    double decay = Math.Exp(-t * 11.5);
                    double s = (Math.Sin(2.0 * Math.PI * f * t) * 0.72 + Math.Sin(2.0 * Math.PI * f * 2.0 * t) * 0.18) * attack * decay * 0.36;
                    buf[startSample + i] += (float)s;
                }
            }
            return buf;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _enabled = false;
            StopAudioThread(false);
        }
    }
}
