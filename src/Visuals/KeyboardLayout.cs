using System;
using System.Collections.Generic;

namespace CatKeyboard.Visuals
{
    public sealed class KeyCapSpec
    {
        public int VkCode;
        public int AltVkCode; // Optional secondary VK (e.g. generic Shift/Ctrl/Alt or numpad alias)
        public string Label;
        public double X;      // Normalized units from keyboard left (total width ~15.0u)
        public double Y;      // Row index (0..5)
        public double Width;  // Width in key units (1.0u = standard letter key)
        public double Glow;   // 0..1 visual highlight & press animation
        public bool IsHeld;
    }

    public sealed class FullKeyboardModel
    {
        public const double TotalUnitsX = 15.0;
        public const int RowCount = 6;

        private readonly List<KeyCapSpec> _keys = new List<KeyCapSpec>(90);
        private readonly Dictionary<int, KeyCapSpec> _vkMap = new Dictionary<int, KeyCapSpec>();

        public IList<KeyCapSpec> Keys
        {
            get { return _keys; }
        }

        public bool HasActiveGlow
        {
            get
            {
                for (int i = 0; i < _keys.Count; i++)
                {
                    KeyCapSpec k = _keys[i];
                    if (k.IsHeld || k.Glow > 0.005) return true;
                }
                return false;
            }
        }

        public FullKeyboardModel()
        {
            BuildAnsiFullLayout();
        }

        private void BuildAnsiFullLayout()
        {
            // Row 0: Function Row (15.0u total)
            double x = 0.0;
            AddKey(0x1B, 0, "Esc", ref x, 0, 1.0);
            x += 0.25;
            AddKey(0x70, 0, "F1", ref x, 0, 0.92);
            AddKey(0x71, 0, "F2", ref x, 0, 0.92);
            AddKey(0x72, 0, "F3", ref x, 0, 0.92);
            AddKey(0x73, 0, "F4", ref x, 0, 0.92);
            x += 0.20;
            AddKey(0x74, 0, "F5", ref x, 0, 0.92);
            AddKey(0x75, 0, "F6", ref x, 0, 0.92);
            AddKey(0x76, 0, "F7", ref x, 0, 0.92);
            AddKey(0x77, 0, "F8", ref x, 0, 0.92);
            x += 0.20;
            AddKey(0x78, 0, "F9", ref x, 0, 0.92);
            AddKey(0x79, 0, "F10", ref x, 0, 0.92);
            AddKey(0x7A, 0, "F11", ref x, 0, 0.92);
            AddKey(0x7B, 0, "F12", ref x, 0, 0.92);
            x += 0.20;
            AddKey(0x2D, 0, "Ins", ref x, 0, 0.95);
            AddKey(0x2E, 0, "Del", ref x, 0, 1.16);

            // Row 1: Number Row (15.0u total)
            x = 0.0;
            AddKey(0xC0, 0, "`", ref x, 1, 1.0);
            AddKey(0x31, 0, "1", ref x, 1, 1.0);
            AddKey(0x32, 0, "2", ref x, 1, 1.0);
            AddKey(0x33, 0, "3", ref x, 1, 1.0);
            AddKey(0x34, 0, "4", ref x, 1, 1.0);
            AddKey(0x35, 0, "5", ref x, 1, 1.0);
            AddKey(0x36, 0, "6", ref x, 1, 1.0);
            AddKey(0x37, 0, "7", ref x, 1, 1.0);
            AddKey(0x38, 0, "8", ref x, 1, 1.0);
            AddKey(0x39, 0, "9", ref x, 1, 1.0);
            AddKey(0x30, 0, "0", ref x, 1, 1.0);
            AddKey(0xBD, 0, "-", ref x, 1, 1.0);
            AddKey(0xBB, 0, "=", ref x, 1, 1.0);
            AddKey(0x08, 0, "⌫", ref x, 1, 2.0);

            // Row 2: QWERTY Row (15.0u total)
            x = 0.0;
            AddKey(0x09, 0, "Tab", ref x, 2, 1.45);
            AddKey(0x51, 0, "Q", ref x, 2, 1.0);
            AddKey(0x57, 0, "W", ref x, 2, 1.0);
            AddKey(0x45, 0, "E", ref x, 2, 1.0);
            AddKey(0x52, 0, "R", ref x, 2, 1.0);
            AddKey(0x54, 0, "T", ref x, 2, 1.0);
            AddKey(0x59, 0, "Y", ref x, 2, 1.0);
            AddKey(0x55, 0, "U", ref x, 2, 1.0);
            AddKey(0x49, 0, "I", ref x, 2, 1.0);
            AddKey(0x4F, 0, "O", ref x, 2, 1.0);
            AddKey(0x50, 0, "P", ref x, 2, 1.0);
            AddKey(0xDB, 0, "[", ref x, 2, 1.0);
            AddKey(0xDD, 0, "]", ref x, 2, 1.0);
            AddKey(0xDC, 0, "\\", ref x, 2, 1.55);

            // Row 3: ASDF Row (15.0u total)
            x = 0.0;
            AddKey(0x14, 0, "Caps", ref x, 3, 1.75);
            AddKey(0x41, 0, "A", ref x, 3, 1.0);
            AddKey(0x53, 0, "S", ref x, 3, 1.0);
            AddKey(0x44, 0, "D", ref x, 3, 1.0);
            AddKey(0x46, 0, "F", ref x, 3, 1.0);
            AddKey(0x47, 0, "G", ref x, 3, 1.0);
            AddKey(0x48, 0, "H", ref x, 3, 1.0);
            AddKey(0x4A, 0, "J", ref x, 3, 1.0);
            AddKey(0x4B, 0, "K", ref x, 3, 1.0);
            AddKey(0x4C, 0, "L", ref x, 3, 1.0);
            AddKey(0xBA, 0, ";", ref x, 3, 1.0);
            AddKey(0xDE, 0, "'", ref x, 3, 1.0);
            AddKey(0x0D, 0, "↵", ref x, 3, 2.25);

            // Row 4: ZXCV Row + Up arrow (15.0u total)
            x = 0.0;
            AddKey(0xA0, 0x10, "Shift", ref x, 4, 2.20);
            AddKey(0x5A, 0, "Z", ref x, 4, 1.0);
            AddKey(0x58, 0, "X", ref x, 4, 1.0);
            AddKey(0x43, 0, "C", ref x, 4, 1.0);
            AddKey(0x56, 0, "V", ref x, 4, 1.0);
            AddKey(0x42, 0, "B", ref x, 4, 1.0);
            AddKey(0x4E, 0, "N", ref x, 4, 1.0);
            AddKey(0x4D, 0, "M", ref x, 4, 1.0);
            AddKey(0xBC, 0, ",", ref x, 4, 1.0);
            AddKey(0xBE, 0, ".", ref x, 4, 1.0);
            AddKey(0xBF, 0, "/", ref x, 4, 1.0);
            AddKey(0xA1, 0, "Shift", ref x, 4, 1.80);
            AddKey(0x26, 0, "↑", ref x, 4, 1.0);

            // Row 5: Bottom Row + Spacebar + Left/Down/Right arrows (15.0u total)
            x = 0.0;
            AddKey(0xA2, 0x11, "Ctrl", ref x, 5, 1.25);
            AddKey(0x5B, 0x5C, "Win", ref x, 5, 1.15);
            AddKey(0xA4, 0x12, "Alt", ref x, 5, 1.15);
            AddKey(0x20, 0, "", ref x, 5, 5.45);
            AddKey(0xA5, 0, "Alt", ref x, 5, 1.0);
            AddKey(0x5D, 0, "Menu", ref x, 5, 1.0);
            AddKey(0xA3, 0, "Ctrl", ref x, 5, 1.0);
            AddKey(0x25, 0, "←", ref x, 5, 1.0);
            AddKey(0x28, 0, "↓", ref x, 5, 1.0);
            AddKey(0x27, 0, "→", ref x, 5, 1.0);
        }

        private void AddKey(int vk, int altVk, string label, ref double x, int row, double width)
        {
            KeyCapSpec spec = new KeyCapSpec
            {
                VkCode = vk,
                AltVkCode = altVk,
                Label = label,
                X = x,
                Y = row,
                Width = width
            };
            _keys.Add(spec);
            if (vk != 0 && !_vkMap.ContainsKey(vk)) _vkMap[vk] = spec;
            if (altVk != 0 && !_vkMap.ContainsKey(altVk)) _vkMap[altVk] = spec;
            x += width;
        }

        public KeyCapSpec FindKey(int vk)
        {
            KeyCapSpec spec;
            if (_vkMap.TryGetValue(vk, out spec))
            {
                return spec;
            }
            return null;
        }

        public bool OnKeyDown(int vk, out double normX, out double normY)
        {
            KeyCapSpec spec = FindKey(vk);
            if (spec != null)
            {
                spec.IsHeld = true;
                spec.Glow = 1.0;
                normX = (spec.X + spec.Width * 0.5) / TotalUnitsX;
                normY = (spec.Y + 0.5) / RowCount;
                return true;
            }
            normX = 0.5;
            normY = 0.5;
            return false;
        }

        public void OnKeyUp(int vk)
        {
            KeyCapSpec spec = FindKey(vk);
            if (spec != null)
            {
                spec.IsHeld = false;
            }
        }

        public void Update(double dt)
        {
            double decay = dt * 4.8;
            for (int i = 0; i < _keys.Count; i++)
            {
                KeyCapSpec k = _keys[i];
                if (k.IsHeld)
                {
                    k.Glow = 1.0;
                }
                else if (k.Glow > 0.0)
                {
                    k.Glow = Math.Max(0.0, k.Glow - decay);
                }
            }
        }
    }
}
