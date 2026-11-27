using System;
using System.Windows.Media;
using CatKeyboard.Models;

namespace CatKeyboard.Visuals
{
    public struct ThemePalette
    {
        // Cat coat & facial features
        public Color FurLight;
        public Color FurBase;
        public Color FurShadow;
        public Color FurRim;
        public Color Outline;
        public Color MaskCenter;
        public Color MaskEdge;
        public Color EarOuter;
        public Color EarOuterRight;
        public Color InnerEar;
        public Color EyeTop;
        public Color EyeBottom;
        public Color EyePupil;
        public Color Blush;
        public Color Nose;
        public Color Mouth;
        public Color Whisker;
        public Color PawTip;
        public Color PawWrist;
        public Color PawPad;
        public Color Collar;
        public Color Charm;

        // Desk, Full Keyboard & Mouse
        public Color DeskTopLight;
        public Color DeskTopDark;
        public Color DeskFront;
        public Color DeskOutline;
        public Color KeyboardBody;
        public Color KeyboardTray;
        public Color KeyCap;
        public Color KeyCapMod;
        public Color KeyCapLegend;
        public Color KeyCapLit;
        public Color KeyCapLitText;
        public Color MousePad;
        public Color MouseBody;
        public Color MouseLit;
        public Color MouseWheel;

        // Bubbles
        public Color BubbleBg;
        public Color BubbleBorder;
        public Color BubbleText;
        public Color BubbleMouseBg;
        public Color BubbleMouseBorder;
        public Color BubbleShiftBg;
        public Color BubbleShiftBorder;
        public Color BubblePrivacyBg;
        public Color BubblePrivacyBorder;
        public Color BubbleInteractBg;
        public Color BubbleInteractBorder;
        public Color BubbleReminderBg;
        public Color BubbleReminderBorder;
        public Color AccentSpark;

        // 1. Seal-Point Siamese Cat (暹罗猫)
        public static readonly ThemePalette DaySiamese = new ThemePalette
        {
            FurLight = Color.FromRgb(252, 246, 236),
            FurBase = Color.FromRgb(242, 229, 210),
            FurShadow = Color.FromRgb(218, 198, 174),
            FurRim = Color.FromArgb(140, 255, 255, 255),
            Outline = Color.FromRgb(64, 46, 40),
            MaskCenter = Color.FromArgb(245, 76, 52, 42),
            MaskEdge = Color.FromArgb(0, 118, 86, 68),
            EarOuter = Color.FromRgb(74, 52, 44),
            EarOuterRight = Color.FromRgb(74, 52, 44),
            InnerEar = Color.FromRgb(216, 152, 150),
            EyeTop = Color.FromRgb(42, 128, 222),
            EyeBottom = Color.FromRgb(126, 212, 255),
            EyePupil = Color.FromRgb(22, 28, 44),
            Blush = Color.FromArgb(125, 255, 142, 166),
            Nose = Color.FromRgb(46, 32, 28),
            Mouth = Color.FromRgb(236, 216, 200),
            Whisker = Color.FromArgb(200, 124, 98, 84),
            PawTip = Color.FromRgb(82, 58, 48),
            PawWrist = Color.FromRgb(238, 224, 204),
            PawPad = Color.FromRgb(198, 134, 146),
            Collar = Color.FromRgb(98, 180, 232),
            Charm = Color.FromRgb(255, 212, 98),

            DeskTopLight = Color.FromRgb(252, 238, 218),
            DeskTopDark = Color.FromRgb(236, 214, 186),
            DeskFront = Color.FromRgb(206, 178, 144),
            DeskOutline = Color.FromRgb(78, 58, 48),
            KeyboardBody = Color.FromRgb(234, 236, 242),
            KeyboardTray = Color.FromRgb(196, 200, 212),
            KeyCap = Color.FromRgb(254, 254, 255),
            KeyCapMod = Color.FromRgb(236, 240, 248),
            KeyCapLegend = Color.FromRgb(96, 102, 116),
            KeyCapLit = Color.FromRgb(94, 184, 252),
            KeyCapLitText = Color.FromRgb(255, 255, 255),
            MousePad = Color.FromRgb(226, 220, 232),
            MouseBody = Color.FromRgb(252, 252, 255),
            MouseLit = Color.FromRgb(94, 184, 252),
            MouseWheel = Color.FromRgb(255, 166, 106),

            BubbleBg = Color.FromArgb(246, 255, 252, 248),
            BubbleBorder = Color.FromRgb(78, 58, 48),
            BubbleText = Color.FromRgb(48, 36, 32),
            BubbleMouseBg = Color.FromArgb(246, 236, 248, 255),
            BubbleMouseBorder = Color.FromRgb(58, 136, 204),
            BubbleShiftBg = Color.FromArgb(250, 255, 245, 214),
            BubbleShiftBorder = Color.FromRgb(218, 148, 44),
            BubblePrivacyBg = Color.FromArgb(244, 244, 240, 248),
            BubblePrivacyBorder = Color.FromRgb(128, 110, 150),
            BubbleInteractBg = Color.FromArgb(250, 255, 240, 245),
            BubbleInteractBorder = Color.FromRgb(234, 116, 152),
            BubbleReminderBg = Color.FromArgb(250, 255, 242, 232),
            BubbleReminderBorder = Color.FromRgb(204, 120, 92),
            AccentSpark = Color.FromRgb(102, 194, 255)
        };

        // 2. British Shorthair Blue Cat (英短蓝猫)
        public static readonly ThemePalette NightBlue = new ThemePalette
        {
            FurLight = Color.FromRgb(146, 158, 176),
            FurBase = Color.FromRgb(118, 129, 148),
            FurShadow = Color.FromRgb(88, 97, 114),
            FurRim = Color.FromArgb(175, 204, 216, 242),
            Outline = Color.FromRgb(34, 38, 52),
            MaskCenter = Color.FromArgb(0, 0, 0, 0),
            MaskEdge = Color.FromArgb(0, 0, 0, 0),
            EarOuter = Color.FromRgb(106, 116, 136),
            EarOuterRight = Color.FromRgb(106, 116, 136),
            InnerEar = Color.FromRgb(166, 134, 152),
            EyeTop = Color.FromRgb(236, 142, 34),
            EyeBottom = Color.FromRgb(255, 218, 102),
            EyePupil = Color.FromRgb(24, 20, 30),
            Blush = Color.FromArgb(108, 255, 138, 168),
            Nose = Color.FromRgb(56, 58, 72),
            Mouth = Color.FromRgb(40, 44, 58),
            Whisker = Color.FromArgb(200, 214, 222, 238),
            PawTip = Color.FromRgb(112, 123, 142),
            PawWrist = Color.FromRgb(128, 140, 158),
            PawPad = Color.FromRgb(158, 126, 142),
            Collar = Color.FromRgb(116, 104, 184),
            Charm = Color.FromRgb(255, 218, 114),

            DeskTopLight = Color.FromRgb(56, 61, 82),
            DeskTopDark = Color.FromRgb(42, 46, 64),
            DeskFront = Color.FromRgb(28, 31, 46),
            DeskOutline = Color.FromRgb(148, 158, 200),
            KeyboardBody = Color.FromRgb(38, 42, 58),
            KeyboardTray = Color.FromRgb(24, 27, 40),
            KeyCap = Color.FromRgb(64, 70, 96),
            KeyCapMod = Color.FromRgb(52, 57, 80),
            KeyCapLegend = Color.FromRgb(198, 206, 228),
            KeyCapLit = Color.FromRgb(248, 186, 78),
            KeyCapLitText = Color.FromRgb(30, 24, 18),
            MousePad = Color.FromRgb(36, 40, 58),
            MouseBody = Color.FromRgb(60, 66, 90),
            MouseLit = Color.FromRgb(248, 186, 78),
            MouseWheel = Color.FromRgb(124, 220, 250),

            BubbleBg = Color.FromArgb(244, 34, 38, 54),
            BubbleBorder = Color.FromRgb(158, 168, 214),
            BubbleText = Color.FromRgb(244, 246, 255),
            BubbleMouseBg = Color.FromArgb(244, 34, 46, 64),
            BubbleMouseBorder = Color.FromRgb(248, 188, 86),
            BubbleShiftBg = Color.FromArgb(248, 46, 42, 70),
            BubbleShiftBorder = Color.FromRgb(255, 212, 106),
            BubblePrivacyBg = Color.FromArgb(244, 44, 38, 58),
            BubblePrivacyBorder = Color.FromRgb(176, 148, 208),
            BubbleInteractBg = Color.FromArgb(248, 58, 38, 56),
            BubbleInteractBorder = Color.FromRgb(246, 138, 178),
            BubbleReminderBg = Color.FromArgb(248, 62, 44, 38),
            BubbleReminderBorder = Color.FromRgb(236, 156, 114),
            AccentSpark = Color.FromRgb(255, 206, 104)
        };

        // 3. Orange Tabby Cat (大橘猫)
        public static readonly ThemePalette OrangeTabby = new ThemePalette
        {
            FurLight = Color.FromRgb(255, 204, 132),
            FurBase = Color.FromRgb(242, 166, 86),
            FurShadow = Color.FromRgb(214, 128, 52),
            FurRim = Color.FromArgb(140, 255, 242, 216),
            Outline = Color.FromRgb(88, 48, 24),
            MaskCenter = Color.FromArgb(0, 0, 0, 0),
            MaskEdge = Color.FromArgb(0, 0, 0, 0),
            EarOuter = Color.FromRgb(218, 134, 56),
            EarOuterRight = Color.FromRgb(218, 134, 56),
            InnerEar = Color.FromRgb(248, 178, 170),
            EyeTop = Color.FromRgb(104, 168, 54),
            EyeBottom = Color.FromRgb(192, 232, 112),
            EyePupil = Color.FromRgb(30, 24, 18),
            Blush = Color.FromArgb(128, 255, 130, 136),
            Nose = Color.FromRgb(226, 116, 118),
            Mouth = Color.FromRgb(92, 50, 26),
            Whisker = Color.FromArgb(205, 138, 76, 38),
            PawTip = Color.FromRgb(255, 244, 226),
            PawWrist = Color.FromRgb(244, 174, 96),
            PawPad = Color.FromRgb(240, 146, 152),
            Collar = Color.FromRgb(94, 176, 128),
            Charm = Color.FromRgb(255, 216, 98),

            DeskTopLight = Color.FromRgb(254, 240, 216),
            DeskTopDark = Color.FromRgb(240, 214, 178),
            DeskFront = Color.FromRgb(212, 178, 136),
            DeskOutline = Color.FromRgb(96, 62, 38),
            KeyboardBody = Color.FromRgb(244, 236, 224),
            KeyboardTray = Color.FromRgb(210, 198, 182),
            KeyCap = Color.FromRgb(255, 252, 246),
            KeyCapMod = Color.FromRgb(245, 224, 196),
            KeyCapLegend = Color.FromRgb(110, 82, 58),
            KeyCapLit = Color.FromRgb(234, 134, 68),
            KeyCapLitText = Color.FromRgb(255, 255, 255),
            MousePad = Color.FromRgb(234, 222, 206),
            MouseBody = Color.FromRgb(255, 250, 242),
            MouseLit = Color.FromRgb(234, 134, 68),
            MouseWheel = Color.FromRgb(94, 176, 128),

            BubbleBg = Color.FromArgb(248, 255, 251, 244),
            BubbleBorder = Color.FromRgb(108, 66, 38),
            BubbleText = Color.FromRgb(64, 38, 22),
            BubbleMouseBg = Color.FromArgb(248, 242, 252, 244),
            BubbleMouseBorder = Color.FromRgb(78, 158, 108),
            BubbleShiftBg = Color.FromArgb(250, 255, 242, 208),
            BubbleShiftBorder = Color.FromRgb(224, 142, 46),
            BubblePrivacyBg = Color.FromArgb(244, 246, 240, 246),
            BubblePrivacyBorder = Color.FromRgb(136, 112, 148),
            BubbleInteractBg = Color.FromArgb(250, 255, 238, 242),
            BubbleInteractBorder = Color.FromRgb(236, 112, 144),
            BubbleReminderBg = Color.FromArgb(250, 255, 242, 226),
            BubbleReminderBorder = Color.FromRgb(208, 118, 76),
            AccentSpark = Color.FromRgb(255, 174, 78)
        };

        // 4. Tuxedo Cat (奶牛猫)
        public static readonly ThemePalette Tuxedo = new ThemePalette
        {
            FurLight = Color.FromRgb(66, 70, 84),
            FurBase = Color.FromRgb(44, 48, 60),
            FurShadow = Color.FromRgb(28, 30, 40),
            FurRim = Color.FromArgb(170, 206, 214, 238),
            Outline = Color.FromRgb(20, 22, 32),
            MaskCenter = Color.FromArgb(0, 0, 0, 0),
            MaskEdge = Color.FromArgb(0, 0, 0, 0),
            EarOuter = Color.FromRgb(40, 44, 56),
            EarOuterRight = Color.FromRgb(40, 44, 56),
            InnerEar = Color.FromRgb(222, 158, 174),
            EyeTop = Color.FromRgb(42, 182, 118),
            EyeBottom = Color.FromRgb(134, 240, 174),
            EyePupil = Color.FromRgb(16, 22, 20),
            Blush = Color.FromArgb(118, 255, 134, 166),
            Nose = Color.FromRgb(236, 146, 162),
            Mouth = Color.FromRgb(54, 58, 72),
            Whisker = Color.FromArgb(220, 232, 236, 246),
            PawTip = Color.FromRgb(250, 251, 255),
            PawWrist = Color.FromRgb(46, 50, 62),
            PawPad = Color.FromRgb(232, 150, 168),
            Collar = Color.FromRgb(216, 94, 88),
            Charm = Color.FromRgb(255, 218, 112),

            DeskTopLight = Color.FromRgb(50, 54, 68),
            DeskTopDark = Color.FromRgb(36, 39, 52),
            DeskFront = Color.FromRgb(24, 26, 36),
            DeskOutline = Color.FromRgb(146, 154, 184),
            KeyboardBody = Color.FromRgb(34, 37, 48),
            KeyboardTray = Color.FromRgb(20, 22, 32),
            KeyCap = Color.FromRgb(58, 62, 78),
            KeyCapMod = Color.FromRgb(46, 50, 64),
            KeyCapLegend = Color.FromRgb(206, 212, 228),
            KeyCapLit = Color.FromRgb(82, 218, 154),
            KeyCapLitText = Color.FromRgb(18, 28, 24),
            MousePad = Color.FromRgb(32, 35, 46),
            MouseBody = Color.FromRgb(56, 60, 76),
            MouseLit = Color.FromRgb(82, 218, 154),
            MouseWheel = Color.FromRgb(236, 128, 118),

            BubbleBg = Color.FromArgb(244, 30, 33, 44),
            BubbleBorder = Color.FromRgb(150, 160, 192),
            BubbleText = Color.FromRgb(246, 248, 255),
            BubbleMouseBg = Color.FromArgb(244, 28, 46, 44),
            BubbleMouseBorder = Color.FromRgb(86, 214, 156),
            BubbleShiftBg = Color.FromArgb(248, 44, 40, 62),
            BubbleShiftBorder = Color.FromRgb(255, 212, 108),
            BubblePrivacyBg = Color.FromArgb(244, 42, 36, 54),
            BubblePrivacyBorder = Color.FromRgb(176, 148, 208),
            BubbleInteractBg = Color.FromArgb(248, 58, 36, 52),
            BubbleInteractBorder = Color.FromRgb(246, 138, 178),
            BubbleReminderBg = Color.FromArgb(248, 58, 40, 36),
            BubbleReminderBorder = Color.FromRgb(234, 146, 108),
            AccentSpark = Color.FromRgb(98, 232, 168)
        };

        // 5. Calico Cat (三花猫)
        public static readonly ThemePalette Calico = new ThemePalette
        {
            FurLight = Color.FromRgb(255, 251, 244),
            FurBase = Color.FromRgb(248, 241, 230),
            FurShadow = Color.FromRgb(226, 214, 198),
            FurRim = Color.FromArgb(140, 255, 255, 255),
            Outline = Color.FromRgb(68, 50, 42),
            MaskCenter = Color.FromArgb(0, 0, 0, 0),
            MaskEdge = Color.FromArgb(0, 0, 0, 0),
            EarOuter = Color.FromRgb(228, 138, 66),
            EarOuterRight = Color.FromRgb(78, 54, 44),
            InnerEar = Color.FromRgb(240, 172, 174),
            EyeTop = Color.FromRgb(198, 132, 36),
            EyeBottom = Color.FromRgb(252, 214, 104),
            EyePupil = Color.FromRgb(28, 22, 20),
            Blush = Color.FromArgb(130, 255, 138, 162),
            Nose = Color.FromRgb(232, 138, 148),
            Mouth = Color.FromRgb(82, 58, 48),
            Whisker = Color.FromArgb(195, 128, 104, 88),
            PawTip = Color.FromRgb(254, 250, 244),
            PawWrist = Color.FromRgb(244, 234, 220),
            PawPad = Color.FromRgb(238, 148, 164),
            Collar = Color.FromRgb(204, 120, 92),
            Charm = Color.FromRgb(255, 216, 104),

            DeskTopLight = Color.FromRgb(252, 244, 232),
            DeskTopDark = Color.FromRgb(238, 224, 204),
            DeskFront = Color.FromRgb(210, 192, 168),
            DeskOutline = Color.FromRgb(84, 62, 52),
            KeyboardBody = Color.FromRgb(242, 236, 232),
            KeyboardTray = Color.FromRgb(206, 198, 194),
            KeyCap = Color.FromRgb(255, 254, 252),
            KeyCapMod = Color.FromRgb(244, 228, 220),
            KeyCapLegend = Color.FromRgb(104, 88, 82),
            KeyCapLit = Color.FromRgb(216, 122, 92),
            KeyCapLitText = Color.FromRgb(255, 255, 255),
            MousePad = Color.FromRgb(236, 224, 218),
            MouseBody = Color.FromRgb(255, 252, 248),
            MouseLit = Color.FromRgb(216, 122, 92),
            MouseWheel = Color.FromRgb(240, 168, 86),

            BubbleBg = Color.FromArgb(248, 255, 252, 248),
            BubbleBorder = Color.FromRgb(86, 62, 52),
            BubbleText = Color.FromRgb(54, 38, 32),
            BubbleMouseBg = Color.FromArgb(246, 255, 244, 238),
            BubbleMouseBorder = Color.FromRgb(204, 120, 92),
            BubbleShiftBg = Color.FromArgb(250, 255, 244, 214),
            BubbleShiftBorder = Color.FromRgb(220, 148, 48),
            BubblePrivacyBg = Color.FromArgb(244, 244, 240, 248),
            BubblePrivacyBorder = Color.FromRgb(128, 110, 150),
            BubbleInteractBg = Color.FromArgb(250, 255, 238, 244),
            BubbleInteractBorder = Color.FromRgb(234, 116, 152),
            BubbleReminderBg = Color.FromArgb(250, 255, 242, 230),
            BubbleReminderBorder = Color.FromRgb(204, 120, 92),
            AccentSpark = Color.FromRgb(238, 148, 102)
        };

        public static ThemePalette ForVariant(CatVariant variant)
        {
            switch (variant)
            {
                case CatVariant.Black: return NightBlue;
                case CatVariant.Orange: return OrangeTabby;
                case CatVariant.Tuxedo: return Tuxedo;
                case CatVariant.Calico: return Calico;
                default: return DaySiamese;
            }
        }

        public static ThemePalette ApplyKeyboardTheme(ThemePalette p, KeyboardThemeKind kbTheme)
        {
            switch (kbTheme)
            {
                case KeyboardThemeKind.WarmCream:
                    p.KeyboardBody = Color.FromRgb(238, 234, 226);
                    p.KeyboardTray = Color.FromRgb(204, 198, 188);
                    p.KeyCap = Color.FromRgb(255, 253, 249);
                    p.KeyCapMod = Color.FromRgb(236, 228, 218);
                    p.KeyCapLegend = Color.FromRgb(94, 86, 78);
                    p.KeyCapLit = Color.FromRgb(204, 120, 92);
                    p.KeyCapLitText = Color.FromRgb(255, 255, 255);
                    p.MouseBody = Color.FromRgb(255, 253, 249);
                    p.MouseLit = Color.FromRgb(204, 120, 92);
                    p.MousePad = Color.FromRgb(228, 220, 210);
                    p.AccentSpark = Color.FromRgb(226, 142, 108);
                    break;
                case KeyboardThemeKind.NightAmber:
                    p.KeyboardBody = Color.FromRgb(34, 34, 42);
                    p.KeyboardTray = Color.FromRgb(20, 20, 26);
                    p.KeyCap = Color.FromRgb(56, 58, 70);
                    p.KeyCapMod = Color.FromRgb(44, 46, 58);
                    p.KeyCapLegend = Color.FromRgb(206, 206, 216);
                    p.KeyCapLit = Color.FromRgb(242, 176, 72);
                    p.KeyCapLitText = Color.FromRgb(28, 22, 14);
                    p.MouseBody = Color.FromRgb(52, 54, 66);
                    p.MouseLit = Color.FromRgb(242, 176, 72);
                    p.MousePad = Color.FromRgb(36, 36, 46);
                    p.AccentSpark = Color.FromRgb(255, 202, 104);
                    break;
                case KeyboardThemeKind.SakuraPink:
                    p.KeyboardBody = Color.FromRgb(248, 226, 234);
                    p.KeyboardTray = Color.FromRgb(224, 192, 204);
                    p.KeyCap = Color.FromRgb(255, 248, 251);
                    p.KeyCapMod = Color.FromRgb(246, 206, 220);
                    p.KeyCapLegend = Color.FromRgb(128, 76, 96);
                    p.KeyCapLit = Color.FromRgb(236, 108, 148);
                    p.KeyCapLitText = Color.FromRgb(255, 255, 255);
                    p.MouseBody = Color.FromRgb(255, 246, 250);
                    p.MouseLit = Color.FromRgb(236, 108, 148);
                    p.MousePad = Color.FromRgb(242, 214, 226);
                    p.AccentSpark = Color.FromRgb(255, 134, 174);
                    break;
                case KeyboardThemeKind.MatchaGreen:
                    p.KeyboardBody = Color.FromRgb(218, 232, 216);
                    p.KeyboardTray = Color.FromRgb(182, 202, 180);
                    p.KeyCap = Color.FromRgb(250, 252, 246);
                    p.KeyCapMod = Color.FromRgb(198, 220, 194);
                    p.KeyCapLegend = Color.FromRgb(64, 92, 68);
                    p.KeyCapLit = Color.FromRgb(92, 176, 128);
                    p.KeyCapLitText = Color.FromRgb(255, 255, 255);
                    p.MouseBody = Color.FromRgb(248, 252, 246);
                    p.MouseLit = Color.FromRgb(92, 176, 128);
                    p.MousePad = Color.FromRgb(208, 224, 204);
                    p.AccentSpark = Color.FromRgb(112, 204, 148);
                    break;
                case KeyboardThemeKind.CyberDark:
                    p.KeyboardBody = Color.FromRgb(24, 28, 40);
                    p.KeyboardTray = Color.FromRgb(14, 16, 26);
                    p.KeyCap = Color.FromRgb(40, 46, 66);
                    p.KeyCapMod = Color.FromRgb(30, 36, 54);
                    p.KeyCapLegend = Color.FromRgb(142, 220, 232);
                    p.KeyCapLit = Color.FromRgb(62, 224, 214);
                    p.KeyCapLitText = Color.FromRgb(14, 24, 30);
                    p.MouseBody = Color.FromRgb(38, 44, 62);
                    p.MouseLit = Color.FromRgb(62, 224, 214);
                    p.MousePad = Color.FromRgb(26, 30, 44);
                    p.AccentSpark = Color.FromRgb(84, 240, 230);
                    break;
            }
            return p;
        }

        public static ThemePalette ForVariantAndKeyboard(CatVariant variant, KeyboardThemeKind kbTheme)
        {
            return ApplyKeyboardTheme(ForVariant(variant), kbTheme);
        }

        public static ThemePalette Lerp(ThemePalette a, ThemePalette b, double t)
        {
            if (t <= 0.0) return a;
            if (t >= 1.0) return b;
            return new ThemePalette
            {
                FurLight = LerpColor(a.FurLight, b.FurLight, t),
                FurBase = LerpColor(a.FurBase, b.FurBase, t),
                FurShadow = LerpColor(a.FurShadow, b.FurShadow, t),
                FurRim = LerpColor(a.FurRim, b.FurRim, t),
                Outline = LerpColor(a.Outline, b.Outline, t),
                MaskCenter = LerpColor(a.MaskCenter, b.MaskCenter, t),
                MaskEdge = LerpColor(a.MaskEdge, b.MaskEdge, t),
                EarOuter = LerpColor(a.EarOuter, b.EarOuter, t),
                EarOuterRight = LerpColor(a.EarOuterRight, b.EarOuterRight, t),
                InnerEar = LerpColor(a.InnerEar, b.InnerEar, t),
                EyeTop = LerpColor(a.EyeTop, b.EyeTop, t),
                EyeBottom = LerpColor(a.EyeBottom, b.EyeBottom, t),
                EyePupil = LerpColor(a.EyePupil, b.EyePupil, t),
                Blush = LerpColor(a.Blush, b.Blush, t),
                Nose = LerpColor(a.Nose, b.Nose, t),
                Mouth = LerpColor(a.Mouth, b.Mouth, t),
                Whisker = LerpColor(a.Whisker, b.Whisker, t),
                PawTip = LerpColor(a.PawTip, b.PawTip, t),
                PawWrist = LerpColor(a.PawWrist, b.PawWrist, t),
                PawPad = LerpColor(a.PawPad, b.PawPad, t),
                Collar = LerpColor(a.Collar, b.Collar, t),
                Charm = LerpColor(a.Charm, b.Charm, t),

                DeskTopLight = LerpColor(a.DeskTopLight, b.DeskTopLight, t),
                DeskTopDark = LerpColor(a.DeskTopDark, b.DeskTopDark, t),
                DeskFront = LerpColor(a.DeskFront, b.DeskFront, t),
                DeskOutline = LerpColor(a.DeskOutline, b.DeskOutline, t),
                KeyboardBody = LerpColor(a.KeyboardBody, b.KeyboardBody, t),
                KeyboardTray = LerpColor(a.KeyboardTray, b.KeyboardTray, t),
                KeyCap = LerpColor(a.KeyCap, b.KeyCap, t),
                KeyCapMod = LerpColor(a.KeyCapMod, b.KeyCapMod, t),
                KeyCapLegend = LerpColor(a.KeyCapLegend, b.KeyCapLegend, t),
                KeyCapLit = LerpColor(a.KeyCapLit, b.KeyCapLit, t),
                KeyCapLitText = LerpColor(a.KeyCapLitText, b.KeyCapLitText, t),
                MousePad = LerpColor(a.MousePad, b.MousePad, t),
                MouseBody = LerpColor(a.MouseBody, b.MouseBody, t),
                MouseLit = LerpColor(a.MouseLit, b.MouseLit, t),
                MouseWheel = LerpColor(a.MouseWheel, b.MouseWheel, t),

                BubbleBg = LerpColor(a.BubbleBg, b.BubbleBg, t),
                BubbleBorder = LerpColor(a.BubbleBorder, b.BubbleBorder, t),
                BubbleText = LerpColor(a.BubbleText, b.BubbleText, t),
                BubbleMouseBg = LerpColor(a.BubbleMouseBg, b.BubbleMouseBg, t),
                BubbleMouseBorder = LerpColor(a.BubbleMouseBorder, b.BubbleMouseBorder, t),
                BubbleShiftBg = LerpColor(a.BubbleShiftBg, b.BubbleShiftBg, t),
                BubbleShiftBorder = LerpColor(a.BubbleShiftBorder, b.BubbleShiftBorder, t),
                BubblePrivacyBg = LerpColor(a.BubblePrivacyBg, b.BubblePrivacyBg, t),
                BubblePrivacyBorder = LerpColor(a.BubblePrivacyBorder, b.BubblePrivacyBorder, t),
                BubbleInteractBg = LerpColor(a.BubbleInteractBg, b.BubbleInteractBg, t),
                BubbleInteractBorder = LerpColor(a.BubbleInteractBorder, b.BubbleInteractBorder, t),
                BubbleReminderBg = LerpColor(a.BubbleReminderBg, b.BubbleReminderBg, t),
                BubbleReminderBorder = LerpColor(a.BubbleReminderBorder, b.BubbleReminderBorder, t),
                AccentSpark = LerpColor(a.AccentSpark, b.AccentSpark, t)
            };
        }

        public static Color LerpColor(Color a, Color b, double t)
        {
            byte ca = (byte)(a.A + (b.A - a.A) * t);
            byte cr = (byte)(a.R + (b.R - a.R) * t);
            byte cg = (byte)(a.G + (b.G - a.G) * t);
            byte cb = (byte)(a.B + (b.B - a.B) * t);
            return Color.FromArgb(ca, cr, cg, cb);
        }
    }
}
