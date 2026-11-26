using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace CatKeyboard.Models
{
    public enum CatVariant
    {
        White = 0,
        Black = 1
    }

    public enum ShiftMode
    {
        Auto = 0,
        ForceWhite = 1,
        ForceBlack = 2
    }

    public enum PrivacyMaskStyle
    {
        MaskDots = 0,
        HideCompletely = 1
    }

    [DataContract]
    public class AppSettings
    {
        [DataMember] public double? WindowLeft { get; set; }
        [DataMember] public double? WindowTop { get; set; }
        [DataMember] public double Scale { get; set; }
        [DataMember] public double Opacity { get; set; }
        [DataMember] public bool IsLockedClickThrough { get; set; }

        [DataMember] public int ShiftModeValue { get; set; }
        [DataMember] public int DayStartHour { get; set; }
        [DataMember] public int DayStartMinute { get; set; }
        [DataMember] public int NightStartHour { get; set; }
        [DataMember] public int NightStartMinute { get; set; }

        [DataMember] public bool ShowBubbles { get; set; }
        [DataMember] public bool ShowScrollBubbles { get; set; }
        [DataMember] public bool PrivacyAutoPassword { get; set; }
        [DataMember] public int PrivacyMaskStyleValue { get; set; }
        [DataMember] public bool AutoStart { get; set; }

        [DataMember] public bool SoundInitialized { get; set; }
        [DataMember] public bool SoundEnabled { get; set; }
        [DataMember] public bool SoundTyping { get; set; }
        [DataMember] public bool SoundInteract { get; set; }
        [DataMember] public double SoundVolume { get; set; }

        public ShiftMode ShiftMode
        {
            get { return (ShiftMode)ShiftModeValue; }
            set { ShiftModeValue = (int)value; }
        }

        public PrivacyMaskStyle PrivacyMaskStyle
        {
            get { return (PrivacyMaskStyle)PrivacyMaskStyleValue; }
            set { PrivacyMaskStyleValue = (int)value; }
        }

        public AppSettings()
        {
            Scale = 1.0;
            Opacity = 1.0;
            IsLockedClickThrough = false;
            ShiftMode = ShiftMode.Auto;
            DayStartHour = 6;
            DayStartMinute = 0;
            NightStartHour = 18;
            NightStartMinute = 0;
            ShowBubbles = true;
            ShowScrollBubbles = true;
            PrivacyAutoPassword = true;
            PrivacyMaskStyle = PrivacyMaskStyle.MaskDots;
            AutoStart = false;

            SoundInitialized = true;
            SoundEnabled = true;
            SoundTyping = true;
            SoundInteract = true;
            SoundVolume = 0.55;
        }

        public static string SettingsFilePath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "CatKeyboard");
                return Path.Combine(dir, "settings.json");
            }
        }

        public static AppSettings Load()
        {
            return LoadFromFile(SettingsFilePath);
        }

        internal static AppSettings LoadFromFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    // Older releases wrote a UTF-8 BOM.
                    int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
                    using (MemoryStream ms = new MemoryStream(bytes, start, bytes.Length - start))
                    {
                        DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppSettings));
                        AppSettings loaded = serializer.ReadObject(ms) as AppSettings;
                        if (loaded != null)
                        {
                            if (!loaded.SoundInitialized)
                            {
                                loaded.SoundInitialized = true;
                                loaded.SoundEnabled = true;
                                loaded.SoundTyping = true;
                                loaded.SoundInteract = true;
                                loaded.SoundVolume = 0.55;
                            }
                            loaded.Clamp();
                            return loaded;
                        }
                    }
                }
            }
            catch
            {
            }
            return new AppSettings();
        }

        public void Save()
        {
            SaveToFile(SettingsFilePath);
        }

        internal void SaveToFile(string path)
        {
            string temporaryPath = null;
            try
            {
                Clamp();
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppSettings));
                temporaryPath = Path.Combine(dir, Path.GetRandomFileName());
                using (FileStream stream = File.Open(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    serializer.WriteObject(stream, this);
                    stream.Flush(false);
                }
                if (File.Exists(path)) File.Replace(temporaryPath, path, null);
                else File.Move(temporaryPath, path);
                temporaryPath = null;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally
            {
                if (temporaryPath != null)
                {
                    try { File.Delete(temporaryPath); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        public void Clamp()
        {
            if (Scale < 0.5) Scale = 0.5;
            if (Scale > 2.0) Scale = 2.0;
            if (Opacity < 0.3) Opacity = 0.3;
            if (Opacity > 1.0) Opacity = 1.0;
            if (DayStartHour < 0 || DayStartHour > 23) DayStartHour = 6;
            if (DayStartMinute < 0 || DayStartMinute > 59) DayStartMinute = 0;
            if (NightStartHour < 0 || NightStartHour > 23) NightStartHour = 18;
            if (NightStartMinute < 0 || NightStartMinute > 59) NightStartMinute = 0;
            if (ShiftModeValue < 0 || ShiftModeValue > 2) ShiftModeValue = 0;
            if (PrivacyMaskStyleValue < 0 || PrivacyMaskStyleValue > 1) PrivacyMaskStyleValue = 0;
            if (SoundVolume < 0.05) SoundVolume = 0.05;
            if (SoundVolume > 1.0) SoundVolume = 1.0;
        }
    }
}
