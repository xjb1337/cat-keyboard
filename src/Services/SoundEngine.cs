using System;
using System.Collections.Generic;
using System.Diagnostics;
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
        ShiftNight = 14,
        RestChime = 15
    }

    public sealed class SoundEngine : IDisposable
    {
        private const int SampleRate = 22050;
        private const int BufferCount = 4;
        private const int BufferSamples = 448; // ~20ms per chunk for snappy low-latency feel
        private const int MaxVoices = 12;
        private const double IdleSuspendSeconds = 60.0;
        private const double DeviceStallTimeoutSeconds = 0.65;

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
        private readonly float[][] _profileTapClips = new float[5][];
        private readonly float[][] _profileSpaceClips = new float[5][];
        private readonly Dictionary<int, float[]> _keyClips = new Dictionary<int, float[]>();
        private readonly int[] _strikeLevels = { -3, -2, -1, 0, 1, 2, 3 };
        private int _strikeIndex = 7;
        private readonly List<ActiveVoice> _voices = new List<ActiveVoice>(MaxVoices);
        private readonly Random _rng = new Random();

        private volatile bool _enabled;
        private volatile bool _audioOutputAuthorized;
        private volatile float _masterVolume = 0.55f;
        private volatile int _soundProfileValue = 0;
        private volatile bool _running;
        private volatile bool _disposed;
        private long _lastActivityTick;

        private Thread _audioThread;
        private AutoResetEvent _bufferEvent;

        public SoundEngine()
        {
            _lastActivityTick = Stopwatch.GetTimestamp();
            PreSynthesizeClips();
        }

        public bool Enabled
        {
            get { return _enabled; }
            set
            {
                if (_disposed) return;
                _audioOutputAuthorized = value;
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

        public SoundProfileKind SoundProfile
        {
            get { return (SoundProfileKind)_soundProfileValue; }
            set
            {
                int idx = (int)value;
                if (idx < 0 || idx >= _profileTapClips.Length) idx = 0;
                _soundProfileValue = idx;
            }
        }

        public void PlayKey(int physicalKey)
        {
            PlayKeyForProfile(SoundProfile, physicalKey);
        }

        public void PlayKey(bool isSpace) { PlayKey(isSpace ? 0x39 : 0x1E); }

        public void PlayKeyForProfile(SoundProfileKind profile, bool isSpace)
        {
            PlayKeyForProfile(profile, isSpace ? 0x39 : 0x1E);
        }

        private void PlayKeyForProfile(SoundProfileKind profile, int key)
        {
            if (!_enabled || _disposed || _masterVolume <= 0.01f) return;
            int idx = (int)profile;
            if (idx < 0 || idx >= _profileTapClips.Length) idx = 0;
            key &= 1023;
            float[] clip = GetKeyClip(idx, key);
            float gain = profile == SoundProfileKind.Silent ? 0.43f : 0.70f;
            EnqueueVoice(clip, 1.0, gain * NextStrikeGain());
        }

        private float[] GetKeyClip(int profile, int key)
        {
            int cacheKey = profile * 1024 + key;
            float[] clip;
            if (_keyClips.TryGetValue(cacheKey, out clip)) return clip;

            bool wide = key == 0x39 || key == 0x1C || key == 0x11C;
            float[] source = wide ? _profileSpaceClips[profile] : _profileTapClips[profile];
            double pitch = 0.90 + (key * 37 % 101) * 0.0022;
            double brightness = -0.30 + (key * 53 % 97) * 0.007;
            // Anchor the home row and large keys to the auditioned sound, in physical scan-code order.
            switch (key)
            {
                case 0x1E: pitch = 0.976; brightness = 0.08; break; // A
                case 0x1F: pitch = 1.012; brightness = 0.06; break; // S
                case 0x20: pitch = 1.032; brightness = 0.02; break; // D
                case 0x21: pitch = 0.991; brightness = 0.09; break; // F
                case 0x39: pitch = 0.930; brightness = -0.06; break; // spacebar
                case 0x1C: pitch = 1.195; brightness = 0.18; break; // return
                case 0x11C: pitch = 1.25; brightness = 0.24; break; // keypad enter
                case 0x0E: pitch = 0.993; brightness = 0.16; break; // backspace
            }
            clip = new float[(int)((source.Length - 1) / pitch) + 1];
            double low = 0.0;
            double damping = key == 0x0E ? Math.Exp(-14.0 / SampleRate) : 1.0;
            double envelope = 1.0;
            for (int i = 0; i < clip.Length - 1; i++)
            {
                double pos = i * pitch;
                int j = (int)pos;
                double sample = source[j] + (source[j + 1] - source[j]) * (pos - j);
                low += 0.24 * (sample - low);
                clip[i] = (float)((sample + brightness * (sample - low)) * envelope);
                envelope *= damping;
            }
            _keyClips[cacheKey] = clip;
            return clip;
        }

        private float NextStrikeGain()
        {
            if (_strikeIndex == _strikeLevels.Length)
            {
                int last = _strikeLevels[_strikeIndex - 1];
                for (int i = _strikeIndex - 1; i > 0; i--)
                {
                    int j = _rng.Next(i + 1);
                    int tmp = _strikeLevels[i];
                    _strikeLevels[i] = _strikeLevels[j];
                    _strikeLevels[j] = tmp;
                }
                if (_strikeLevels[0] == last)
                {
                    _strikeLevels[0] = _strikeLevels[1];
                    _strikeLevels[1] = last;
                }
                _strikeIndex = 0;
            }
            return (float)Math.Pow(10.0, _strikeLevels[_strikeIndex++] / 20.0);
        }

        public void Play(CatSoundEffect effect)
        {
            if (!_enabled || _disposed || _masterVolume <= 0.01f) return;

            if (effect == CatSoundEffect.KeyTap)
            {
                PlayKey(false);
                return;
            }
            if (effect == CatSoundEffect.KeySpace)
            {
                PlayKey(true);
                return;
            }

            float[] clip;
            if (!_clips.TryGetValue(effect, out clip) || clip == null)
            {
                return;
            }

            double pitch = 1.0;
            float gain = 1.0f;

            if (effect == CatSoundEffect.MouseClickLeft || effect == CatSoundEffect.MouseClickRight)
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
            else if (effect == CatSoundEffect.RestChime)
            {
                gain = 0.84f;
            }

            EnqueueVoice(clip, pitch, gain);
        }

        public void PlayMeow(CatVariant variant)
        {
            if (!_enabled || _disposed || _masterVolume <= 0.01f) return;
            CatSoundEffect baseEffect = CatCatalog.IsDarkMood(variant)
                ? CatSoundEffect.MeowBlue
                : CatSoundEffect.MeowSiamese;
            float[] clip;
            if (!_clips.TryGetValue(baseEffect, out clip) || clip == null) return;

            double basePitch = 1.0;
            if (variant == CatVariant.Orange) basePitch = 0.92;
            else if (variant == CatVariant.Tuxedo) basePitch = 1.08;
            else if (variant == CatVariant.Calico) basePitch = 1.06;

            double pitch = basePitch * (0.96 + _rng.NextDouble() * 0.09);
            EnqueueVoice(clip, pitch, 0.86f);
        }

        private void EnqueueVoice(float[] clip, double pitch, float gain)
        {
            Interlocked.Exchange(ref _lastActivityTick, Stopwatch.GetTimestamp());
            bool shouldWake = false;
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
                shouldWake = _audioOutputAuthorized && _enabled && !_disposed && !_running;
            }
            if (shouldWake)
            {
                StartAudioThread();
            }
        }

        private bool IsIdleExpired()
        {
            lock (_lock)
            {
                if (_voices.Count > 0) return false;
            }
            long last = Interlocked.Read(ref _lastActivityTick);
            double idleSec = (Stopwatch.GetTimestamp() - last) / (double)Stopwatch.Frequency;
            return idleSec >= IdleSuspendSeconds;
        }

        private void StartAudioThread()
        {
            Interlocked.Exchange(ref _lastActivityTick, Stopwatch.GetTimestamp());
            lock (_lock)
            {
                if (_running || _disposed || !_audioOutputAuthorized || !_enabled) return;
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

            uint hdrSize = (uint)Marshal.SizeOf(typeof(WAVEHDR));
            int retryDelayMs = 200;

            try
            {
                while (_running && _enabled && !_disposed)
                {
                    if (IsIdleExpired())
                    {
                        break;
                    }

                    IntPtr hWaveOut = IntPtr.Zero;
                    IntPtr eventHandle = ev.SafeWaitHandle.DangerousGetHandle();
                    int openRes = waveOutOpen(out hWaveOut, WAVE_MAPPER, ref fmt, eventHandle, IntPtr.Zero, CALLBACK_EVENT);
                    if (openRes != 0 || hWaveOut == IntPtr.Zero)
                    {
                        ev.WaitOne(retryDelayMs);
                        retryDelayMs = Math.Min(2000, retryDelayMs * 2);
                        continue;
                    }

                    retryDelayMs = 200;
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
                                if (waveOutWrite(hWaveOut, hdrPtrs[i], hdrSize) != 0)
                                {
                                    throw new InvalidOperationException("waveOutWrite failed on initial prime");
                                }
                            }
                        }

                        long lastBufferDoneTick = Stopwatch.GetTimestamp();

                        while (_running && _enabled && !_disposed)
                        {
                            ev.WaitOne(25);
                            if (!_running || !_enabled || _disposed) break;

                            bool anyDone = false;
                            bool deviceLost = false;
                            for (int i = 0; i < BufferCount; i++)
                            {
                                if (!prepared[i]) continue;
                                WAVEHDR hdr = (WAVEHDR)Marshal.PtrToStructure(hdrPtrs[i], typeof(WAVEHDR));
                                if ((hdr.dwFlags & WHDR_DONE) != 0)
                                {
                                    anyDone = true;
                                    MixIntoBuffer(pcmBuffers[i]);
                                    if (waveOutWrite(hWaveOut, hdrPtrs[i], hdrSize) != 0)
                                    {
                                        deviceLost = true;
                                        break;
                                    }
                                }
                            }

                            long nowTick = Stopwatch.GetTimestamp();
                            if (anyDone)
                            {
                                lastBufferDoneTick = nowTick;
                            }
                            else if ((nowTick - lastBufferDoneTick) / (double)Stopwatch.Frequency >= DeviceStallTimeoutSeconds)
                            {
                                // Output device disconnected or stalled (e.g., Bluetooth headset switch)
                                deviceLost = true;
                            }

                            if (deviceLost)
                            {
                                break;
                            }

                            if (IsIdleExpired())
                            {
                                _running = false;
                                break;
                            }
                        }
                    }
                    catch
                    {
                        if (_running && _enabled && !_disposed)
                        {
                            ev.WaitOne(150);
                        }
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
                    }
                }
            }
            finally
            {
                lock (_lock)
                {
                    if (object.ReferenceEquals(_audioThread, Thread.CurrentThread))
                    {
                        _running = false;
                        _audioThread = null;
                        _bufferEvent = null;
                    }
                }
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
                Interlocked.Exchange(ref _lastActivityTick, Stopwatch.GetTimestamp());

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
            // 5 distinct mechanical & cute keyboard sound profiles
            _profileTapClips[(int)SoundProfileKind.Thock] = SynthMechanicalKey(235.0, 0.042, 0.42);
            _profileSpaceClips[(int)SoundProfileKind.Thock] = SynthMechanicalKey(152.0, 0.056, 0.50);

            _profileTapClips[(int)SoundProfileKind.Clicky] = SynthClickyKey(3550.0, 290.0, 0.036);
            _profileSpaceClips[(int)SoundProfileKind.Clicky] = SynthClickyKey(2800.0, 195.0, 0.048);

            _profileTapClips[(int)SoundProfileKind.Tactile] = SynthTactileKey(390.0, 0.040);
            _profileSpaceClips[(int)SoundProfileKind.Tactile] = SynthTactileKey(240.0, 0.052);

            _profileTapClips[(int)SoundProfileKind.Silent] = SynthSilentKey(168.0, 0.032);
            _profileSpaceClips[(int)SoundProfileKind.Silent] = SynthSilentKey(122.0, 0.042);

            _profileTapClips[(int)SoundProfileKind.PawSoft] = SynthPawKey(320.0, 0.048);
            _profileSpaceClips[(int)SoundProfileKind.PawSoft] = SynthPawKey(230.0, 0.062);

            _clips[CatSoundEffect.KeyTap] = _profileTapClips[0];
            _clips[CatSoundEffect.KeySpace] = _profileSpaceClips[0];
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
            _clips[CatSoundEffect.RestChime] = SynthArpeggio(new double[] { 659.25, 783.99, 987.77, 1318.5 }, 0.095, 0.32);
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
                double freq = baseFreq * (1.0 + 0.95 * Math.Exp(-t * 155.0));
                phase += 2.0 * Math.PI * freq / SampleRate;
                double body = Math.Sin(phase) * Math.Exp(-t * 82.0) * thockAmp;

                double rawNoise = r.NextDouble() * 2.0 - 1.0;
                lpNoise = lpNoise * 0.62 + rawNoise * 0.38;
                double snap = lpNoise * Math.Exp(-t * 360.0) * 0.38;

                double env = (i < 18) ? (i / 18.0) : 1.0;
                buf[i] = (float)((body + snap) * env);
            }
            return buf;
        }

        private float[] SynthClickyKey(double clickFreq, double bodyFreq, double durationSec)
        {
            int n = (int)(SampleRate * durationSec);
            float[] buf = new float[n];
            Random r = new Random(112);
            double lp = 0.0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double raw = r.NextDouble() * 2.0 - 1.0;
                lp = lp * 0.28 + raw * 0.72;
                double hp = raw - lp;

                // Sharp click jacket snap + slight secondary rebound click at 6ms
                double click1 = (Math.Sin(2.0 * Math.PI * clickFreq * t) * 0.45 + hp * 0.55) * Math.Exp(-t * 480.0);
                double click2 = 0.0;
                if (t > 0.006)
                {
                    double t2 = t - 0.006;
                    click2 = (Math.Sin(2.0 * Math.PI * (clickFreq * 1.18) * t2) * 0.35 + hp * 0.30) * Math.Exp(-t2 * 420.0);
                }
                double body = Math.Sin(2.0 * Math.PI * bodyFreq * t) * Math.Exp(-t * 115.0) * 0.28;
                double env = (i < 8) ? (i / 8.0) : 1.0;
                buf[i] = (float)((click1 * 0.68 + click2 * 0.45 + body) * env);
            }
            return buf;
        }

        private float[] SynthTactileKey(double bumpFreq, double durationSec)
        {
            int n = (int)(SampleRate * durationSec);
            float[] buf = new float[n];
            Random r = new Random(123);
            double phase = 0.0;
            double lp = 0.0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double freq = bumpFreq * (0.72 + 0.55 * Math.Exp(-t * 140.0));
                phase += 2.0 * Math.PI * freq / SampleRate;
                double bump = Math.Sin(phase) * Math.Exp(-t * 105.0) * 0.36;

                double raw = r.NextDouble() * 2.0 - 1.0;
                lp = lp * 0.72 + raw * 0.28;
                double tactileTick = lp * Math.Exp(-t * 280.0) * 0.28;
                double secondary = (t > 0.008)
                    ? Math.Sin(2.0 * Math.PI * (bumpFreq * 0.65) * (t - 0.008)) * Math.Exp(-(t - 0.008) * 140.0) * 0.22
                    : 0.0;

                double env = (i < 16) ? (i / 16.0) : 1.0;
                buf[i] = (float)((bump + tactileTick + secondary) * env);
            }
            return buf;
        }

        private float[] SynthSilentKey(double lowFreq, double durationSec)
        {
            int n = (int)(SampleRate * durationSec);
            float[] buf = new float[n];
            Random r = new Random(134);
            double lp1 = 0.0;
            double lp2 = 0.0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double u = t / durationSec;
                double raw = r.NextDouble() * 2.0 - 1.0;
                lp1 = lp1 * 0.86 + raw * 0.14;
                lp2 = lp2 * 0.84 + lp1 * 0.16;

                double thump = Math.Sin(2.0 * Math.PI * lowFreq * t) * Math.Exp(-t * 110.0) * 0.26;
                double cushion = lp2 * Math.Exp(-t * 180.0) * 0.28;
                double env = Math.Sin(Math.Min(1.0, u * 4.0) * Math.PI * 0.5);
                buf[i] = (float)((thump + cushion) * env);
            }
            return buf;
        }

        private float[] SynthPawKey(double startHz, double durationSec)
        {
            int n = (int)(SampleRate * durationSec);
            float[] buf = new float[n];
            double phase = 0.0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double u = t / durationSec;
                // Cute soft plush pop pitch glide
                double freq = startHz * (0.58 + 0.55 * Math.Exp(-t * 68.0));
                phase += 2.0 * Math.PI * freq / SampleRate;
                double pop = (Math.Sin(phase) * 0.72 + Math.Sin(phase * 2.0) * 0.18) * Math.Exp(-t * 62.0);
                double chime = Math.Sin(2.0 * Math.PI * (startHz * 3.1) * t) * Math.Exp(-t * 145.0) * 0.12;
                double env = Math.Min(1.0, u / 0.10) * Math.Min(1.0, (1.0 - u) / 0.25);
                buf[i] = (float)((pop + chime) * env * 0.48);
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

                freq *= (1.0 + Math.Sin(2.0 * Math.PI * 6.5 * t) * 0.012);
                phase += 2.0 * Math.PI * freq / SampleRate;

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
                double s =
                    Math.Sin(2.0 * Math.PI * 2637.0 * t) * Math.Exp(-t * 14.0) * 0.42 +
                    Math.Sin(2.0 * Math.PI * 3951.0 * t) * Math.Exp(-t * 20.0) * 0.26 +
                    Math.Sin(2.0 * Math.PI * 5320.0 * t) * Math.Exp(-t * 28.0) * 0.16;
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
                double noise = r.NextDouble() * 2.0 - 1.0;
                lp = lp * 0.58 + noise * 0.42;
                double pat = (lp * 0.55 + Math.Sin(2.0 * Math.PI * 240.0 * t) * 0.45) * Math.Exp(-t * 95.0);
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
            _audioOutputAuthorized = false;
            _enabled = false;
            StopAudioThread(false);
        }
    }
}
