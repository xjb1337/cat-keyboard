using System;
using System.Collections.Generic;

namespace CatKeyboard.Visuals
{
    public enum BubbleKind
    {
        Keyboard = 0,
        Mouse = 1,
        Shift = 2,
        Privacy = 3,
        Interact = 4,
        MaskedInput = 5,
        Reminder = 6
    }

    public sealed class BubbleItem
    {
        public string BaseText;
        public int Count;
        public BubbleKind Kind;
        public double Age;
        public double Lifetime;
        public double AnchorOffsetX;
        public double TargetY;
        public double CurrentY;
        public double PopTimer;

        public string DisplayText
        {
            get
            {
                if (Count > 1)
                {
                    return string.Format("{0} ×{1}", BaseText, Count);
                }
                return BaseText;
            }
        }
    }

    public sealed class BubbleManager
    {
        private const int MaxBubbles = 3;
        private readonly List<BubbleItem> _items = new List<BubbleItem>(4);
        private int _staggerIndex;
        private static readonly double[] StaggerOffsets = new double[] { 0.0, -34.0, 36.0, -16.0, 18.0 };

        public IList<BubbleItem> Items
        {
            get { return _items; }
        }

        public void Push(string text, BubbleKind kind, bool allowCoalesce)
        {
            if (string.IsNullOrEmpty(text)) return;

            if (allowCoalesce && _items.Count > 0)
            {
                BubbleItem latest = _items[_items.Count - 1];
                if (latest.Kind == kind && latest.BaseText == text && latest.Age < 0.65)
                {
                    if (kind != BubbleKind.MaskedInput) latest.Count++;
                    latest.Age = 0.0;
                    latest.PopTimer = 0.16;
                    return;
                }
            }

            double lifetime = 1.45;
            if (kind == BubbleKind.Shift) lifetime = 2.4;
            else if (kind == BubbleKind.Interact) lifetime = 1.85;
            else if (kind == BubbleKind.Reminder) lifetime = 5.6;

            double offsetX = (kind == BubbleKind.Shift || kind == BubbleKind.Reminder)
                ? 0.0
                : StaggerOffsets[_staggerIndex++ % StaggerOffsets.Length];

            for (int i = 0; i < _items.Count; i++)
            {
                _items[i].TargetY -= 36.0;
            }

            while (_items.Count >= MaxBubbles)
            {
                _items.RemoveAt(0);
            }

            BubbleItem item = new BubbleItem
            {
                BaseText = text,
                Count = 1,
                Kind = kind,
                Age = 0.0,
                Lifetime = lifetime,
                AnchorOffsetX = offsetX,
                TargetY = 82.0,
                CurrentY = 94.0,
                PopTimer = 0.20
            };
            _items.Add(item);
        }

        public void ClearInputBubbles()
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (_items[i].Kind == BubbleKind.Keyboard || _items[i].Kind == BubbleKind.Mouse || _items[i].Kind == BubbleKind.MaskedInput)
                {
                    _items.RemoveAt(i);
                }
            }
        }

        public void Update(double dt)
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                BubbleItem b = _items[i];
                b.Age += dt;
                if (b.PopTimer > 0)
                {
                    b.PopTimer = Math.Max(0.0, b.PopTimer - dt);
                }

                double driftRate = (b.Kind == BubbleKind.Reminder) ? 2.8 : 10.0;
                b.TargetY -= dt * driftRate;
                double lerp = Math.Min(1.0, dt * 14.0);
                b.CurrentY += (b.TargetY - b.CurrentY) * lerp;

                if (b.Age >= b.Lifetime)
                {
                    _items.RemoveAt(i);
                }
            }
        }
    }
}
