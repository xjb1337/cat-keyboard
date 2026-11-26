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
        public Color MaskCenter;   // Siamese seal-point dark mask (alpha=0 for Blue cat)
        public Color MaskEdge;
        public Color EarOuter;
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
        public Color AccentSpark;

        // Day: Seal-Point Siamese Cat (暹罗猫)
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
            AccentSpark = Color.FromRgb(102, 194, 255)
        };

        // Night: British Shorthair Blue Cat (英短蓝猫)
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
            AccentSpark = Color.FromRgb(255, 206, 104)
        };

        public static ThemePalette ForVariant(CatVariant variant)
        {
            return variant == CatVariant.Black ? NightBlue : DaySiamese;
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
