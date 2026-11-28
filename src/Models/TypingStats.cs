using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace CatKeyboard.Models
{
    [DataContract]
    public class DailyStatEntry
    {
        [DataMember] public string DateKey { get; set; }
        [DataMember] public int KeyPresses { get; set; }
        [DataMember] public int MouseClicks { get; set; }
        [DataMember] public int PetCount { get; set; }
        [DataMember] public int PeakWpm { get; set; }
        [DataMember] public int ActiveSeconds { get; set; }
    }

    [DataContract]
    public class StatsStore
    {
        [DataMember] public List<DailyStatEntry> Days { get; set; }

        public StatsStore()
        {
            Days = new List<DailyStatEntry>();
        }

        public static string StatsFilePath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "CatKeyboard");
                return Path.Combine(dir, "stats.json");
            }
        }

        public static StatsStore Load()
        {
            return LoadFromFile(StatsFilePath);
        }

        internal static StatsStore LoadFromFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
                    using (MemoryStream ms = new MemoryStream(bytes, start, bytes.Length - start))
                    {
                        DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(StatsStore));
                        StatsStore loaded = serializer.ReadObject(ms) as StatsStore;
                        if (loaded != null)
                        {
                            if (loaded.Days == null) loaded.Days = new List<DailyStatEntry>();
                            loaded.PruneOldDays(DateTime.Now);
                            return loaded;
                        }
                    }
                }
            }
            catch
            {
            }
            return new StatsStore();
        }

        public void Save()
        {
            SaveToFile(StatsFilePath);
        }

        internal bool SaveToFile(string path)
        {
            string tempPath = null;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(StatsStore));
                tempPath = Path.Combine(dir, Path.GetRandomFileName());
                using (FileStream fs = File.Open(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    serializer.WriteObject(fs, this);
                    fs.Flush(false);
                }
                if (File.Exists(path)) File.Replace(tempPath, path, null);
                else File.Move(tempPath, path);
                tempPath = null;
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            finally
            {
                if (tempPath != null)
                {
                    try { File.Delete(tempPath); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        public DailyStatEntry GetOrCreateDay(DateTime date)
        {
            string key = date.ToString("yyyy-MM-dd");
            for (int i = 0; i < Days.Count; i++)
            {
                if (Days[i].DateKey == key) return Days[i];
            }
            DailyStatEntry entry = new DailyStatEntry { DateKey = key };
            Days.Add(entry);
            PruneOldDays(date);
            return entry;
        }

        public void PruneOldDays(DateTime today)
        {
            DateTime cutoff = today.Date.AddDays(-6);
            for (int i = Days.Count - 1; i >= 0; i--)
            {
                DateTime parsed;
                if (Days[i] == null || string.IsNullOrEmpty(Days[i].DateKey) ||
                    !DateTime.TryParseExact(Days[i].DateKey, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out parsed) ||
                    parsed.Date < cutoff)
                {
                    Days.RemoveAt(i);
                }
            }
            Days.Sort(delegate(DailyStatEntry a, DailyStatEntry b)
            {
                return string.Compare(a.DateKey, b.DateKey, StringComparison.Ordinal);
            });
        }
    }

    public sealed class TypingStatsTracker
    {
        private const double WpmWindowSeconds = 12.0;
        private const double ActiveWindowSeconds = 30.0;
        private const double IdleResetSeconds = 300.0; // 5 minutes idle resets continuous session

        private readonly string _statsFilePath;
        private readonly StatsStore _store;
        private readonly Queue<double> _recentKeyTimes = new Queue<double>();
        private double _clockSeconds;
        private double _smoothedWpm;
        private double _idleSeconds = IdleResetSeconds;
        private double _continuousActiveSeconds;
        private double _activeSecondAccum;
        private double _saveTimer;
        private bool _dirty;
        private bool _reminderPending;

        public event Action<int> RestReminderTriggered;

        public TypingStatsTracker() : this(StatsStore.StatsFilePath) { }

        internal TypingStatsTracker(string statsFilePath)
        {
            _statsFilePath = statsFilePath;
            _store = StatsStore.LoadFromFile(statsFilePath);
            _store.GetOrCreateDay(DateTime.Now);
        }

        public DailyStatEntry Today
        {
            get { return _store.GetOrCreateDay(DateTime.Now); }
        }

        public int CurrentWpm
        {
            get { return (int)Math.Round(_smoothedWpm); }
        }

        public double ContinuousActiveMinutes
        {
            get { return _continuousActiveSeconds / 60.0; }
        }

        public bool IsReminderPending
        {
            get { return _reminderPending; }
        }

        public IList<DailyStatEntry> GetLast7Days()
        {
            DateTime today = DateTime.Now.Date;
            List<DailyStatEntry> list = new List<DailyStatEntry>(7);
            for (int offset = 6; offset >= 0; offset--)
            {
                DateTime d = today.AddDays(-offset);
                string key = d.ToString("yyyy-MM-dd");
                DailyStatEntry found = null;
                for (int i = 0; i < _store.Days.Count; i++)
                {
                    if (_store.Days[i].DateKey == key)
                    {
                        found = _store.Days[i];
                        break;
                    }
                }
                list.Add(found ?? new DailyStatEntry { DateKey = key });
            }
            return list;
        }

        public void RecordKeyPress()
        {
            DailyStatEntry today = Today;
            today.KeyPresses++;
            _recentKeyTimes.Enqueue(_clockSeconds);
            _idleSeconds = 0.0;
            _dirty = true;
        }

        public void RecordMouseClick()
        {
            DailyStatEntry today = Today;
            today.MouseClicks++;
            _idleSeconds = 0.0;
            _dirty = true;
        }

        public void RecordPetInteraction()
        {
            DailyStatEntry today = Today;
            today.PetCount++;
            _idleSeconds = 0.0;
            _dirty = true;
        }

        public void AcknowledgeRestReminder()
        {
            _reminderPending = false;
            _continuousActiveSeconds = 0.0;
        }

        public void ResetToday()
        {
            DailyStatEntry today = Today;
            today.KeyPresses = 0;
            today.MouseClicks = 0;
            today.PetCount = 0;
            today.PeakWpm = 0;
            today.ActiveSeconds = 0;
            _recentKeyTimes.Clear();
            _smoothedWpm = 0.0;
            _idleSeconds = IdleResetSeconds;
            _continuousActiveSeconds = 0.0;
            _activeSecondAccum = 0.0;
            _reminderPending = false;
            _dirty = true;
            _saveTimer = 0.0;
            Flush();
        }

        public void Update(double dt, bool restReminderEnabled, int restReminderMinutes)
        {
            if (dt <= 0.0 || double.IsNaN(dt) || double.IsInfinity(dt)) return;
            double activeTime = Math.Min(dt, Math.Max(0.0, ActiveWindowSeconds - _idleSeconds));
            _clockSeconds += dt;
            _idleSeconds += dt;

            // Prune WPM window
            while (_recentKeyTimes.Count > 0 && (_clockSeconds - _recentKeyTimes.Peek()) > WpmWindowSeconds)
            {
                _recentKeyTimes.Dequeue();
            }

            // Compute smooth WPM (5 keystrokes = 1 word)
            double rawWpm = 0.0;
            if (_recentKeyTimes.Count >= 2)
            {
                double span = Math.Max(2.5, Math.Min(WpmWindowSeconds, _clockSeconds - _recentKeyTimes.Peek() + 0.6));
                rawWpm = (_recentKeyTimes.Count / 5.0) * (60.0 / span);
                if (rawWpm > 260.0) rawWpm = 260.0;
            }
            double blend = Math.Min(1.0, dt * (rawWpm > _smoothedWpm ? 5.5 : 2.2));
            _smoothedWpm += (rawWpm - _smoothedWpm) * blend;
            if (_smoothedWpm < 0.4 && rawWpm <= 0.0) _smoothedWpm = 0.0;

            int roundedWpm = (int)Math.Round(_smoothedWpm);
            if (roundedWpm > 0)
            {
                DailyStatEntry today = Today;
                if (roundedWpm > today.PeakWpm)
                {
                    today.PeakWpm = roundedWpm;
                    _dirty = true;
                }
            }

            // Continuous active session tracking (counts when user interacted within last 30s)
            if (activeTime > 0.0)
            {
                _continuousActiveSeconds += activeTime;
                _activeSecondAccum += activeTime;
                if (_activeSecondAccum >= 1.0)
                {
                    int whole = (int)_activeSecondAccum;
                    _activeSecondAccum -= whole;
                    Today.ActiveSeconds += whole;
                    _dirty = true;
                }
            }
            if (_idleSeconds >= IdleResetSeconds)
            {
                _continuousActiveSeconds = 0.0;
                _reminderPending = false;
            }

            // Sedentary reminder check
            if (restReminderEnabled && !_reminderPending && restReminderMinutes >= 10)
            {
                if (_continuousActiveSeconds >= restReminderMinutes * 60.0)
                {
                    _reminderPending = true;
                    Action<int> handler = RestReminderTriggered;
                    if (handler != null)
                    {
                        handler(restReminderMinutes);
                    }
                }
            }

            // Periodic save every 15 seconds if dirty
            if (_dirty)
            {
                _saveTimer += dt;
                if (_saveTimer >= 15.0)
                {
                    _saveTimer = 0.0;
                    Flush();
                }
            }
        }

        public void Flush()
        {
            if (_dirty && _store.SaveToFile(_statsFilePath))
            {
                _dirty = false;
            }
        }
    }
}
