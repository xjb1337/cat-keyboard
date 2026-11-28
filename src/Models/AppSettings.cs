using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;

namespace CatKeyboard.Models
{
    public enum CatVariant
    {
        White = 0,   // 暹罗猫 (Siamese)
        Black = 1,   // 英短蓝猫 (British Shorthair Blue)
        Orange = 2,  // 橘猫 (Orange Tabby)
        Tuxedo = 3,  // 奶牛猫 (Tuxedo)
        Calico = 4   // 三花猫 (Calico)
    }

    public enum ShiftMode
    {
        Auto = 0,
        ForceWhite = 1,
        ForceBlack = 2,
        Fixed = 3
    }

    public enum PrivacyMaskStyle
    {
        MaskDots = 0,
        HideCompletely = 1
    }

    public enum BubbleFilterMode
    {
        All = 0,
        ShortcutsOnly = 1
    }

    public enum SoundProfileKind
    {
        Thock = 0,
        Clicky = 1,
        Tactile = 2,
        Silent = 3,
        PawSoft = 4
    }

    public enum KeyboardThemeKind
    {
        Auto = 0,
        WarmCream = 1,
        NightAmber = 2,
        SakuraPink = 3,
        MatchaGreen = 4,
        CyberDark = 5
    }

    public enum CatAccessoryKind
    {
        None = 0,
        RoundGlasses = 1,
        BowTie = 2,
        Headphones = 3,
        MiniCrown = 4
    }

    public enum HeadwearKind { None, Headphones, MiniCrown }

    [DataContract]
    public struct CatOutfit
    {
        [DataMember] public bool Glasses { get; set; }
        [DataMember] public bool Bow { get; set; }
        private HeadwearKind _head;
        [DataMember] public HeadwearKind Head
        {
            get { return _head; }
            set { _head = value == HeadwearKind.Headphones || value == HeadwearKind.MiniCrown ? value : HeadwearKind.None; }
        }

        public static CatOutfit FromAccessory(CatAccessoryKind accessory)
        {
            return new CatOutfit {
                Glasses = accessory == CatAccessoryKind.RoundGlasses,
                Bow = accessory == CatAccessoryKind.BowTie,
                Head = accessory == CatAccessoryKind.Headphones ? HeadwearKind.Headphones :
                    accessory == CatAccessoryKind.MiniCrown ? HeadwearKind.MiniCrown : HeadwearKind.None
            };
        }
    }

    [DataContract]
    public struct HotkeyBinding
    {
        [DataMember] public uint Modifiers { get; set; }
        [DataMember] public uint VirtualKey { get; set; }

        public bool IsEmpty
        {
            get { return VirtualKey == 0; }
        }

        public static HotkeyBinding Empty
        {
            get { return new HotkeyBinding { Modifiers = 0, VirtualKey = 0 }; }
        }

        public static HotkeyBinding DefaultPrivacy
        {
            get { return new HotkeyBinding { Modifiers = 0x0002u | 0x0001u, VirtualKey = 0x50u }; }
        }

        public static HotkeyBinding DefaultLock
        {
            get { return new HotkeyBinding { Modifiers = 0x0002u | 0x0001u, VirtualKey = 0x4Cu }; }
        }

        public bool EqualsBinding(HotkeyBinding other)
        {
            if (IsEmpty && other.IsEmpty) return true;
            return Modifiers == other.Modifiers && VirtualKey == other.VirtualKey;
        }

        public override bool Equals(object obj)
        {
            if (!(obj is HotkeyBinding)) return false;
            return EqualsBinding((HotkeyBinding)obj);
        }

        public override int GetHashCode()
        {
            if (IsEmpty) return 0;
            return (int)((Modifiers << 16) ^ VirtualKey);
        }

        public static bool IsValidBinding(uint modifiers, uint vk)
        {
            if (vk == 0) return true;
            if (CatKeyboard.Services.KeyFormatter.IsModifier((int)vk)) return false;
            if ((modifiers & 0x000Fu) != 0) return true;
            return vk >= 0x70u && vk <= 0x7Bu;
        }

        public string FormatDisplay()
        {
            if (IsEmpty) return "未设置";
            List<string> parts = new List<string>(5);
            if ((Modifiers & 0x0002u) != 0) parts.Add("Ctrl");
            if ((Modifiers & 0x0008u) != 0) parts.Add("Win");
            if ((Modifiers & 0x0001u) != 0) parts.Add("Alt");
            if ((Modifiers & 0x0004u) != 0) parts.Add("Shift");
            string keyName = CatKeyboard.Services.KeyFormatter.GetSingleKeyName((int)VirtualKey);
            if (string.IsNullOrEmpty(keyName))
            {
                keyName = string.Format("Key {0:X2}", VirtualKey);
            }
            parts.Add(keyName);
            return string.Join(" + ", parts.ToArray());
        }
    }

    public enum EdgeDockSide
    {
        None = 0,
        Left = 1,
        Right = 2
    }

    public enum FullscreenBehavior
    {
        HideAndMute = 0,
        MuteOnly = 1,
        DoNothing = 2
    }

    public enum StatsOverlayMode
    {
        SmartHover = 0,
        Always = 1,
        Off = 2
    }

    public static class CatCatalog
    {
        public static readonly CatVariant[] AllBreeds = new CatVariant[]
        {
            CatVariant.White,
            CatVariant.Black,
            CatVariant.Orange,
            CatVariant.Tuxedo,
            CatVariant.Calico
        };

        public static string GetDisplayName(CatVariant variant)
        {
            switch (variant)
            {
                case CatVariant.White: return "暹罗猫";
                case CatVariant.Black: return "英短蓝猫";
                case CatVariant.Orange: return "橘猫";
                case CatVariant.Tuxedo: return "奶牛猫";
                case CatVariant.Calico: return "三花猫";
                default: return "暹罗猫";
            }
        }

        public static string GetShortName(CatVariant variant)
        {
            switch (variant)
            {
                case CatVariant.White: return "暹罗猫";
                case CatVariant.Black: return "蓝猫";
                case CatVariant.Orange: return "大橘";
                case CatVariant.Tuxedo: return "奶牛猫";
                case CatVariant.Calico: return "三花猫";
                default: return "暹罗猫";
            }
        }

        public static bool IsDarkMood(CatVariant variant)
        {
            return variant == CatVariant.Black || variant == CatVariant.Tuxedo;
        }

        public static CatVariant NextBreed(CatVariant current)
        {
            int next = ((int)current + 1) % AllBreeds.Length;
            return (CatVariant)next;
        }

        public static string GetSoundProfileName(SoundProfileKind profile)
        {
            switch (profile)
            {
                case SoundProfileKind.Thock: return "麻将音";
                case SoundProfileKind.Clicky: return "清脆青轴";
                case SoundProfileKind.Tactile: return "段落茶轴";
                case SoundProfileKind.Silent: return "静音软垫";
                case SoundProfileKind.PawSoft: return "猫爪肉垫";
                default: return "麻将音";
            }
        }

        public static string GetKeyboardThemeName(KeyboardThemeKind theme)
        {
            switch (theme)
            {
                case KeyboardThemeKind.Auto: return "随猫自动";
                case KeyboardThemeKind.WarmCream: return "奶油暖白";
                case KeyboardThemeKind.NightAmber: return "暗夜琥珀";
                case KeyboardThemeKind.SakuraPink: return "樱花粉键";
                case KeyboardThemeKind.MatchaGreen: return "抹茶奶绿";
                case KeyboardThemeKind.CyberDark: return "极客赛博";
                default: return "随猫自动";
            }
        }

        public static string GetAccessoryName(CatAccessoryKind accessory)
        {
            switch (accessory)
            {
                case CatAccessoryKind.None: return "无配饰";
                case CatAccessoryKind.RoundGlasses: return "圆框眼镜";
                case CatAccessoryKind.BowTie: return "蝴蝶结";
                case CatAccessoryKind.Headphones: return "头戴耳机";
                case CatAccessoryKind.MiniCrown: return "迷你皇冠";
                default: return "无配饰";
            }
        }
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

        // V2 extended settings (fully backward-compatible with v1 settings.json)
        [DataMember] public bool V2Initialized { get; set; }
        [DataMember] public int DayCatVariantValue { get; set; }
        [DataMember] public int NightCatVariantValue { get; set; }
        [DataMember] public int FixedCatVariantValue { get; set; }
        [DataMember] public int KeyboardThemeValue { get; set; }
        [DataMember] public int AccessoryValue { get; set; }
        [DataMember(EmitDefaultValue = false)] private Dictionary<int, CatOutfit> Outfits { get; set; }
        [DataMember] public int BubbleFilterValue { get; set; }
        [DataMember] public int SoundProfileValue { get; set; }
        [DataMember] public int FullscreenBehaviorValue { get; set; }
        [DataMember] public int StatsOverlayModeValue { get; set; }
        [DataMember] public bool SnapToEdges { get; set; }
        [DataMember] public bool AltDragWhenLocked { get; set; }
        [DataMember] public bool RestReminderEnabled { get; set; }
        [DataMember] public int RestReminderMinutes { get; set; }

        // V3 persistent preferences & updater state (non-destructive migration)
        [DataMember] public bool V3Initialized { get; set; }
        [DataMember] public bool ManualPrivacy { get; set; }
        [DataMember] public int LastSettingsTab { get; set; }
        [DataMember] public bool AutoCheckUpdates { get; set; }
        [DataMember] public string SkippedUpdateVersion { get; set; }

        // V4 customizable global hotkeys (non-destructive migration)
        [DataMember] public bool V4Initialized { get; set; }
        [DataMember] public HotkeyBinding PrivacyHotkey { get; set; }
        [DataMember] public HotkeyBinding LockHotkey { get; set; }
        [DataMember] public HotkeyBinding MuteHotkey { get; set; }
        [DataMember] public HotkeyBinding NextCatHotkey { get; set; }

        // V5 edge docking preference (non-destructive migration)
        [DataMember] public bool V5Initialized { get; set; }
        [DataMember] public bool AutoDockToEdges { get; set; }

        private static readonly object SaveLock = new object();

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

        public CatVariant DayCatVariant
        {
            get { return (CatVariant)DayCatVariantValue; }
            set { DayCatVariantValue = (int)value; }
        }

        public CatVariant NightCatVariant
        {
            get { return (CatVariant)NightCatVariantValue; }
            set { NightCatVariantValue = (int)value; }
        }

        public CatVariant FixedCatVariant
        {
            get { return (CatVariant)FixedCatVariantValue; }
            set { FixedCatVariantValue = (int)value; }
        }

        public KeyboardThemeKind KeyboardTheme
        {
            get { return (KeyboardThemeKind)KeyboardThemeValue; }
            set { KeyboardThemeValue = (int)value; }
        }

        public CatAccessoryKind Accessory
        {
            get { return (CatAccessoryKind)AccessoryValue; }
            set { AccessoryValue = (int)value; }
        }

        public CatOutfit GetOutfit(CatVariant cat)
        {
            CatOutfit outfit;
            return Outfits != null && Outfits.TryGetValue((int)cat, out outfit)
                ? outfit : CatOutfit.FromAccessory(Accessory);
        }

        public void SetOutfit(CatVariant cat, CatOutfit outfit)
        {
            if (Outfits == null) Outfits = new Dictionary<int, CatOutfit>();
            Outfits[(int)cat] = outfit;
        }

        public BubbleFilterMode BubbleFilter
        {
            get { return (BubbleFilterMode)BubbleFilterValue; }
            set { BubbleFilterValue = (int)value; }
        }

        public SoundProfileKind SoundProfile
        {
            get { return (SoundProfileKind)SoundProfileValue; }
            set { SoundProfileValue = (int)value; }
        }

        public FullscreenBehavior FullscreenBehavior
        {
            get { return (FullscreenBehavior)FullscreenBehaviorValue; }
            set { FullscreenBehaviorValue = (int)value; }
        }

        public StatsOverlayMode StatsOverlayMode
        {
            get { return (StatsOverlayMode)StatsOverlayModeValue; }
            set { StatsOverlayModeValue = (int)value; }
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

            ApplyV2Defaults();
            ApplyV3Defaults();
            ApplyV4Defaults();
            ApplyV5Defaults();
        }

        private void ApplyV2Defaults()
        {
            V2Initialized = true;
            DayCatVariant = CatVariant.White;
            NightCatVariant = CatVariant.Black;
            FixedCatVariant = CatVariant.White;
            KeyboardTheme = KeyboardThemeKind.Auto;
            Accessory = CatAccessoryKind.None;
            Outfits = null;
            BubbleFilter = BubbleFilterMode.All;
            SoundProfile = SoundProfileKind.Thock;
            FullscreenBehavior = FullscreenBehavior.HideAndMute;
            StatsOverlayMode = StatsOverlayMode.SmartHover;
            SnapToEdges = true;
            AltDragWhenLocked = true;
            RestReminderEnabled = true;
            RestReminderMinutes = 45;
        }

        private void ApplyV3Defaults()
        {
            V3Initialized = true;
            ManualPrivacy = false;
            LastSettingsTab = 0;
            AutoCheckUpdates = true;
            SkippedUpdateVersion = string.Empty;
        }

        private void ApplyV4Defaults()
        {
            V4Initialized = true;
            PrivacyHotkey = HotkeyBinding.DefaultPrivacy;
            LockHotkey = HotkeyBinding.DefaultLock;
            MuteHotkey = HotkeyBinding.Empty;
            NextCatHotkey = HotkeyBinding.Empty;
        }

        private void ApplyV5Defaults()
        {
            V5Initialized = true;
            AutoDockToEdges = true;
        }

        public void ResetToDefaults(bool preserveWindowPosition)
        {
            double? savedLeft = preserveWindowPosition ? WindowLeft : null;
            double? savedTop = preserveWindowPosition ? WindowTop : null;
            bool savedAutoStart = AutoStart;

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
            AutoStart = savedAutoStart;

            SoundInitialized = true;
            SoundEnabled = true;
            SoundTyping = true;
            SoundInteract = true;
            SoundVolume = 0.55;

            ApplyV2Defaults();
            ApplyV3Defaults();
            ApplyV4Defaults();
            ApplyV5Defaults();

            WindowLeft = savedLeft;
            WindowTop = savedTop;
            Clamp();
        }

        public static bool IsPortableMode
        {
            get
            {
                string portablePath = GetPortableSettingsPath();
                return !string.IsNullOrEmpty(portablePath) && File.Exists(portablePath);
            }
        }

        private static string GetPortableSettingsPath()
        {
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(exePath))
                {
                    string dir = Path.GetDirectoryName(exePath);
                    if (!string.IsNullOrEmpty(dir))
                    {
                        return Path.Combine(dir, "settings.json");
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static string SettingsDirectory
        {
            get
            {
                return Path.GetDirectoryName(SettingsFilePath);
            }
        }

        public static string SettingsFilePath
        {
            get
            {
                string portablePath = GetPortableSettingsPath();
                if (!string.IsNullOrEmpty(portablePath) && File.Exists(portablePath))
                {
                    return portablePath;
                }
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
            AppSettings loaded = TryDeserializeFile(path);
            if (loaded == null)
            {
                string backupPath = path + ".bak";
                loaded = TryDeserializeFile(backupPath);
                if (loaded != null)
                {
                    // Heal corrupted primary settings file from backup automatically.
                    loaded.WriteSettings(path, null);
                }
            }
            if (loaded != null)
            {
                return loaded;
            }
            return new AppSettings();
        }

        private static AppSettings TryDeserializeFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes == null || bytes.Length == 0) return null;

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
                        if (!loaded.V2Initialized)
                        {
                            loaded.ApplyV2Defaults();
                            if (loaded.ShiftMode == ShiftMode.ForceWhite)
                            {
                                loaded.FixedCatVariant = CatVariant.White;
                            }
                            else if (loaded.ShiftMode == ShiftMode.ForceBlack)
                            {
                                loaded.FixedCatVariant = CatVariant.Black;
                            }
                        }
                        if (!loaded.V3Initialized)
                        {
                            loaded.ApplyV3Defaults();
                        }
                        if (!loaded.V4Initialized)
                        {
                            loaded.ApplyV4Defaults();
                        }
                        if (!loaded.V5Initialized)
                        {
                            loaded.ApplyV5Defaults();
                        }
                        loaded.Clamp();
                        return loaded;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public void Save()
        {
            SaveToFile(SettingsFilePath);
        }

        internal void SaveToFile(string path)
        {
            WriteSettings(path, path + ".bak");
        }

        private void WriteSettings(string path, string backupPath)
        {
            lock (SaveLock)
            {
                Clamp();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    try { Directory.CreateDirectory(dir); } catch { return; }
                }

                byte[] payload;
                try
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppSettings));
                    using (MemoryStream ms = new MemoryStream())
                    {
                        serializer.WriteObject(ms, this);
                        payload = ms.ToArray();
                    }
                }
                catch
                {
                    return;
                }

                for (int attempt = 0; attempt < 4; attempt++)
                {
                    string temporaryPath = null;
                    try
                    {
                        temporaryPath = Path.Combine(dir, Path.GetRandomFileName());
                        using (FileStream stream = File.Open(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            stream.Write(payload, 0, payload.Length);
                            stream.Flush(true);
                        }

                        if (File.Exists(path))
                        {
                            File.Replace(temporaryPath, path, backupPath, true);
                        }
                        else
                        {
                            File.Move(temporaryPath, path);
                        }
                        temporaryPath = null;
                        return;
                    }
                    catch (IOException)
                    {
                        if (attempt < 3) Thread.Sleep(25 * (attempt + 1));
                    }
                    catch (UnauthorizedAccessException)
                    {
                        if (attempt < 3) Thread.Sleep(25 * (attempt + 1));
                    }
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

                // Fallback direct write if atomic File.Replace is blocked by AV/indexer
                try
                {
                    File.WriteAllBytes(path, payload);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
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
            if (ShiftModeValue < 0 || ShiftModeValue > 3) ShiftModeValue = 0;
            if (PrivacyMaskStyleValue < 0 || PrivacyMaskStyleValue > 1) PrivacyMaskStyleValue = 0;
            if (SoundVolume < 0.05) SoundVolume = 0.05;
            if (SoundVolume > 1.0) SoundVolume = 1.0;

            if (DayCatVariantValue < 0 || DayCatVariantValue > 4) DayCatVariantValue = 0;
            if (NightCatVariantValue < 0 || NightCatVariantValue > 4) NightCatVariantValue = 1;
            if (FixedCatVariantValue < 0 || FixedCatVariantValue > 4) FixedCatVariantValue = 0;
            if (KeyboardThemeValue < 0 || KeyboardThemeValue > 5) KeyboardThemeValue = 0;
            if (AccessoryValue < 0 || AccessoryValue > 4) AccessoryValue = 0;
            if (BubbleFilterValue < 0 || BubbleFilterValue > 1) BubbleFilterValue = 0;
            if (SoundProfileValue < 0 || SoundProfileValue > 4) SoundProfileValue = 0;
            if (FullscreenBehaviorValue < 0 || FullscreenBehaviorValue > 2) FullscreenBehaviorValue = 0;
            if (StatsOverlayModeValue < 0 || StatsOverlayModeValue > 2) StatsOverlayModeValue = 0;
            if (RestReminderMinutes < 10) RestReminderMinutes = 10;
            if (RestReminderMinutes > 180) RestReminderMinutes = 180;
            if (LastSettingsTab < 0 || LastSettingsTab > 5) LastSettingsTab = 0;
            if (SkippedUpdateVersion == null) SkippedUpdateVersion = string.Empty;
            PrivacyHotkey = SanitizeHotkey(PrivacyHotkey);
            LockHotkey = SanitizeHotkey(LockHotkey);
            MuteHotkey = SanitizeHotkey(MuteHotkey);
            NextCatHotkey = SanitizeHotkey(NextCatHotkey);
        }

        private static HotkeyBinding SanitizeHotkey(HotkeyBinding binding)
        {
            uint mods = binding.Modifiers & 0x000Fu;
            if (!HotkeyBinding.IsValidBinding(mods, binding.VirtualKey))
            {
                return HotkeyBinding.Empty;
            }
            if (binding.VirtualKey == 0)
            {
                return HotkeyBinding.Empty;
            }
            return new HotkeyBinding { Modifiers = mods, VirtualKey = binding.VirtualKey };
        }
    }
}
