using System;
using System.Collections.Generic;

namespace CatKeyboard.Services
{
    public enum PawSide
    {
        Left = 0,
        Right = 1,
        Either = 2
    }

    public static class KeyFormatter
    {
        private static readonly HashSet<int> LeftHalfKeys = new HashSet<int>
        {
            0x1B, // Esc
            0xC0, // `~
            0x31, 0x32, 0x33, 0x34, 0x35, // 1-5
            0x09, // Tab
            0x51, 0x57, 0x45, 0x52, 0x54, // Q W E R T
            0x14, // Caps
            0x41, 0x53, 0x44, 0x46, 0x47, // A S D F G
            0xA0, // LShift
            0x5A, 0x58, 0x43, 0x56, 0x42, // Z X C V B
            0xA2, 0x5B, 0xA4, // LCtrl, LWin, LAlt
            0x70, 0x71, 0x72, 0x73, 0x74  // F1-F5
        };

        private static readonly HashSet<int> ModifierKeys = new HashSet<int>
        {
            0x10, 0x11, 0x12,
            0xA0, 0xA1, // L/R Shift
            0xA2, 0xA3, // L/R Ctrl
            0xA4, 0xA5, // L/R Alt
            0x5B, 0x5C  // L/R Win
        };

        public static bool IsModifier(int vk)
        {
            return ModifierKeys.Contains(vk);
        }

        public static bool IsSensitiveKey(int vk)
        {
            // Letters, digits, numpad digits, OEM punctuation, Space
            if (vk >= 0x30 && vk <= 0x39) return true; // 0-9
            if (vk >= 0x41 && vk <= 0x5A) return true; // A-Z
            if (vk >= 0x60 && vk <= 0x6F) return true; // Numpad
            if (vk >= 0xBA && vk <= 0xC0) return true; // OEM
            if (vk >= 0xDB && vk <= 0xDF) return true; // OEM
            if (vk == 0x20) return true; // Space
            return false;
        }

        public static PawSide GetPawSide(int vk)
        {
            if (vk == 0x20) return PawSide.Either; // Space
            return LeftHalfKeys.Contains(vk) ? PawSide.Left : PawSide.Right;
        }

        // Returns normalized horizontal column [0..1] on the virtual keyboard for paw targeting
        public static double GetKeyboardColumnHint(int vk)
        {
            switch (vk)
            {
                case 0x1B: case 0xC0: case 0x09: case 0x14: case 0xA0: case 0xA2: return 0.08;
                case 0x31: case 0x51: case 0x41: case 0x5A: case 0x5B: return 0.16;
                case 0x32: case 0x57: case 0x53: case 0x58: case 0xA4: return 0.24;
                case 0x33: case 0x45: case 0x44: case 0x43: return 0.32;
                case 0x34: case 0x52: case 0x46: case 0x56: return 0.40;
                case 0x35: case 0x54: case 0x47: case 0x42: return 0.47;
                case 0x20: return 0.50;
                case 0x36: case 0x59: case 0x48: case 0x4E: return 0.56;
                case 0x37: case 0x55: case 0x4A: case 0x4D: return 0.64;
                case 0x38: case 0x49: case 0x4B: case 0xBC: return 0.72;
                case 0x39: case 0x4F: case 0x4C: case 0xBE: return 0.80;
                case 0x30: case 0x50: case 0xBA: case 0xBF: return 0.86;
                default:
                    return LeftHalfKeys.Contains(vk) ? 0.28 : 0.88;
            }
        }

        public static string FormatKey(int vk, bool ctrl, bool alt, bool shift, bool win)
        {
            string baseName = GetSingleKeyName(vk);
            if (string.IsNullOrEmpty(baseName))
            {
                return string.Empty;
            }

            if (IsModifier(vk))
            {
                return baseName;
            }

            List<string> parts = new List<string>(4);
            if (ctrl) parts.Add("Ctrl");
            if (win) parts.Add("Win");
            if (alt) parts.Add("Alt");

            bool includeShift = shift && (ctrl || alt || win || !IsPlainAlphaNum(vk));
            if (includeShift)
            {
                parts.Add("Shift");
            }

            parts.Add(baseName);
            return string.Join(" + ", parts.ToArray());
        }

        private static bool IsPlainAlphaNum(int vk)
        {
            return (vk >= 0x41 && vk <= 0x5A) || (vk >= 0x30 && vk <= 0x39);
        }

        public static string GetSingleKeyName(int vk)
        {
            if (vk >= 0x41 && vk <= 0x5A)
            {
                return ((char)vk).ToString();
            }
            if (vk >= 0x30 && vk <= 0x39)
            {
                return ((char)vk).ToString();
            }
            if (vk >= 0x70 && vk <= 0x7B)
            {
                return "F" + (vk - 0x6F).ToString();
            }
            if (vk >= 0x60 && vk <= 0x69)
            {
                return "Num " + (vk - 0x60).ToString();
            }

            switch (vk)
            {
                case 0x08: return "Backspace ⌫";
                case 0x09: return "Tab ⇥";
                case 0x0D: return "Enter ↵";
                case 0x10:
                case 0xA0:
                case 0xA1: return "Shift";
                case 0x11:
                case 0xA2:
                case 0xA3: return "Ctrl";
                case 0x12:
                case 0xA4:
                case 0xA5: return "Alt";
                case 0x13: return "Pause";
                case 0x14: return "Caps";
                case 0x1B: return "Esc";
                case 0x20: return "Space";
                case 0x21: return "PgUp";
                case 0x22: return "PgDn";
                case 0x23: return "End";
                case 0x24: return "Home";
                case 0x25: return "←";
                case 0x26: return "↑";
                case 0x27: return "→";
                case 0x28: return "↓";
                case 0x2C: return "PrtSc";
                case 0x2D: return "Ins";
                case 0x2E: return "Del";
                case 0x5B:
                case 0x5C: return "Win";
                case 0x5D: return "Menu";
                case 0x6A: return "Num *";
                case 0x6B: return "Num +";
                case 0x6D: return "Num -";
                case 0x6E: return "Num .";
                case 0x6F: return "Num /";
                case 0x90: return "NumLock";
                case 0x91: return "ScrLk";
                case 0xAD: return "静音";
                case 0xAE: return "音量-";
                case 0xAF: return "音量+";
                case 0xB0: return "下一曲";
                case 0xB1: return "上一曲";
                case 0xB3: return "播放/暂停";
                case 0xBA: return ";";
                case 0xBB: return "=";
                case 0xBC: return ",";
                case 0xBD: return "-";
                case 0xBE: return ".";
                case 0xBF: return "/";
                case 0xC0: return "`";
                case 0xDB: return "[";
                case 0xDC: return "\\";
                case 0xDD: return "]";
                case 0xDE: return "'";
                default:
                    return string.Format("Key {0:X2}", vk);
            }
        }
    }
}
