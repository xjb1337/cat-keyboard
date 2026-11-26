using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CatKeyboard.Models;
using CatKeyboard.Services;

namespace CatKeyboard.Visuals
{
    public enum CatHoverZone
    {
        None = 0,
        Head = 1,
        LeftEar = 2,
        RightEar = 3,
        Nose = 4,
        LeftCheek = 5,
        RightCheek = 6,
        CollarBell = 7,
        LeftPaw = 8,
        RightPaw = 9,
        AmbientBadge = 10
    }

    internal enum ParticleKind
    {
        Heart = 0,
        Sparkle = 1,
        Note = 2,
        Ring = 3
    }

    internal sealed class FloatingParticle
    {
        public ParticleKind Kind;
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public double Age;
        public double Lifetime;
        public double Size;
        public double Phase;
        public Color Color;
    }

    public sealed class CatCanvasRenderer : FrameworkElement
    {
        public const double LogicalWidth = 410.0;
        public const double LogicalHeight = 346.0;

        private readonly BubbleManager _bubbles = new BubbleManager();
        private readonly FullKeyboardModel _keyboard = new FullKeyboardModel();
        private readonly Random _rng = new Random();

        // Active variant & handover transition (White = Siamese Day, Black = British Shorthair Blue Night)
        private CatVariant _activeVariant = CatVariant.White;
        private CatVariant _fromVariant = CatVariant.White;
        private CatVariant _toVariant = CatVariant.White;
        private bool _isHandoverActive;
        private double _handoverTimer;
        private bool _handoverBubbleShown;
        private const double HandoverDuration = 2.2;

        // Time & idle micro-animations
        private double _elapsed;
        private double _idleSeconds;
        private bool _isSleeping;
        private double _sleepBlend;
        private double _wakeBounce;

        // Blinking & ear twitch
        private double _blinkCountdown = 2.6;
        private double _blinkProgress;
        private double _earTwitchCountdown = 4.0;
        private double _leftEarAngle;
        private double _rightEarAngle;

        // Typing excitement
        private readonly Queue<double> _recentPressTimes = new Queue<double>();
        private double _excitement;

        // Paw states with exact 2D key targeting on full keyboard
        private double _leftPawDown;
        private double _leftPawHoldTimer;
        private double _leftTargetNormX = 0.24;
        private double _leftTargetNormY = 0.50;
        private double _leftSparkTimer;

        private double _rightPawDown;
        private double _rightPawHoldTimer;
        private double _rightTargetNormX = 0.72;
        private double _rightTargetNormY = 0.50;
        private double _rightSparkTimer;

        private bool _altPawToggle;

        // Smart dual-mode: Right paw mouse tracking
        private double _mouseModeBlend;
        private double _mouseActivityTimer;
        private double _mouseTargetX;
        private double _mouseTargetY;
        private double _mouseCurrX;
        private double _mouseCurrY;

        private bool _mouseLeftHeld;
        private bool _mouseRightHeld;
        private bool _mouseMiddleHeld;
        private double _mouseLeftGlow;
        private double _mouseRightGlow;
        private double _mouseWheelGlow;
        private double _mouseSideGlow;
        private double _mouseWheelNudge;
        private double _mouseClickPress;

        private readonly HashSet<int> _heldKeys = new HashSet<int>();

        // Direct mouse-over & tactile cat interaction state
        private readonly List<FloatingParticle> _particles = new List<FloatingParticle>(20);
        private bool _hasLocalCursor;
        private Point _localCursor;
        private Point _prevLocalCursor;
        private bool _hasPrevLocalCursor;
        private CatHoverZone _hoverZone = CatHoverZone.None;
        private CatHoverZone _lastReactedZone = CatHoverZone.None;
        private double _cursorNearBlend;
        private double _cursorGazeX;
        private double _cursorGazeY;
        private double _crossEyeBlend;

        private double _petIntensity;
        private double _petDistanceAccum;
        private double _heartSpawnCooldown;
        private double _interactBubbleCooldown;
        private double _interactSoundCooldown;
        private bool _allowInteractBubbles = true;

        public event Action<CatSoundEffect> SoundRequested;

        private double _headLeanX;
        private double _headLeanY;
        private double _earTickleLeft;
        private double _earTickleRight;
        private double _cheekSquishLeft;
        private double _cheekSquishRight;
        private double _noseBoopTimer;
        private double _bellAngle;
        private double _bellVelocity;
        private double _badgeHoverBlend;
        private double _badgeSpinBoost;
        private double _pawGreetLeft;
        private double _pawGreetRight;
        private double _highFiveLeftTimer;
        private double _highFiveRightTimer;

        public bool UseCompactLegends { get; set; }

        private bool _isPrivacyActive;
        public bool IsPrivacyActive
        {
            get { return _isPrivacyActive; }
            set
            {
                if (_isPrivacyActive == value) return;
                _isPrivacyActive = value;
                if (!value) return;
                ClearInputBubbles();
                _heldKeys.Clear();
                foreach (KeyCapSpec key in _keyboard.Keys)
                {
                    key.IsHeld = false;
                    key.Glow = 0;
                }
                _leftTargetNormX = 0.24;
                _rightTargetNormX = 0.72;
                _leftTargetNormY = _rightTargetNormY = 0.50;
                _leftSparkTimer = _rightSparkTimer = 0;
                InvalidateVisual();
            }
        }

        public void TapWithoutKeyPosition()
        {
            WakeUp();
            _leftTargetNormX = 0.24;
            _leftTargetNormY = 0.50;
            _leftPawDown = 1.0;
            _leftPawHoldTimer = 0.11;
        }

        // Keyboard layout geometry constants (inside tilted desk transform — keyboard on viewer's RIGHT = cat's left)
        private const double KbX = 124.0;
        private const double KbY = 232.0;
        private const double KbW = 262.0;
        private const double KbH = 88.0;
        private const double KbPadX = 6.0;
        private const double KbPadY = 6.0;

        private static readonly Typeface BubbleTypeface = new Typeface(
            new FontFamily("Microsoft YaHei UI, Segoe UI"),
            FontStyles.Normal,
            FontWeights.Bold,
            FontStretches.Normal);

        private static readonly Typeface LegendTypeface = new Typeface(
            new FontFamily("Segoe UI, Arial"),
            FontStyles.Normal,
            FontWeights.SemiBold,
            FontStretches.Normal);

        private static readonly Typeface SleepTypeface = new Typeface(
            new FontFamily("Segoe UI, Comic Sans MS"),
            FontStyles.Italic,
            FontWeights.Bold,
            FontStretches.Normal);

        public CatCanvasRenderer()
        {
            Width = LogicalWidth;
            Height = LogicalHeight;
            SnapsToDevicePixels = false;
            IsHitTestVisible = true;
        }

        public CatVariant CurrentVariant
        {
            get { return _isHandoverActive ? _toVariant : _activeVariant; }
        }

        public void SetInitialVariant(CatVariant variant)
        {
            _activeVariant = variant;
            _fromVariant = variant;
            _toVariant = variant;
            _isHandoverActive = false;
            InvalidateVisual();
        }

        public void StartShiftHandover(CatVariant targetVariant, bool forcePlayEvenIfSame)
        {
            if (_isHandoverActive)
            {
                _toVariant = targetVariant;
                return;
            }
            if (!forcePlayEvenIfSame && _activeVariant == targetVariant)
            {
                return;
            }

            _fromVariant = _activeVariant;
            _toVariant = targetVariant;
            _isHandoverActive = true;
            _handoverTimer = 0.0;
            _handoverBubbleShown = false;
            WakeUp();
        }

        public void ShowBubble(string text, BubbleKind kind, bool allowCoalesce)
        {
            _bubbles.Push(text, kind, allowCoalesce);
        }

        public void ClearInputBubbles()
        {
            _bubbles.ClearInputBubbles();
        }

        public void OnKeyDown(int vk)
        {
            WakeUp();
            if (IsPrivacyActive || _keyboard.FindKey(vk) == null)
            {
                TapWithoutKeyPosition();
                return;
            }
            bool isRepeat = _heldKeys.Contains(vk);
            _heldKeys.Add(vk);

            if (!isRepeat)
            {
                _recentPressTimes.Enqueue(_elapsed);
            }

            double keyNormX, keyNormY;
            _keyboard.OnKeyDown(vk, out keyNormX, out keyNormY);

            PawSide side = KeyFormatter.GetPawSide(vk);
            if (side == PawSide.Either)
            {
                if (_mouseActivityTimer > 0.15)
                {
                    side = PawSide.Left;
                }
                else
                {
                    _altPawToggle = !_altPawToggle;
                    side = _altPawToggle ? PawSide.Left : PawSide.Right;
                }
                keyNormX = (side == PawSide.Left) ? 0.36 : 0.56;
                keyNormY = 0.90;
            }

            if (side == PawSide.Left)
            {
                _leftTargetNormX = Clamp(keyNormX, 0.04, 0.52);
                _leftTargetNormY = Clamp(keyNormY, 0.08, 0.94);
                _leftPawDown = 1.0;
                _leftPawHoldTimer = 0.11;
                if (!isRepeat) _leftSparkTimer = 0.14;
            }
            else
            {
                _mouseActivityTimer = 0.0;
                _rightTargetNormX = Clamp(keyNormX, 0.48, 0.96);
                _rightTargetNormY = Clamp(keyNormY, 0.08, 0.94);
                _rightPawDown = 1.0;
                _rightPawHoldTimer = 0.11;
                if (!isRepeat) _rightSparkTimer = 0.14;
            }
        }

        public void OnKeyUp(int vk)
        {
            _heldKeys.Remove(vk);
            _keyboard.OnKeyUp(vk);
        }

        public void OnMouseMove(double normX, double normY)
        {
            double tx = (normX - 0.5) * 2.0;
            double ty = (normY - 0.5) * 2.0;
            if (Math.Abs(tx - _mouseTargetX) > 0.015 || Math.Abs(ty - _mouseTargetY) > 0.015)
            {
                WakeUp();
                _mouseTargetX = Clamp(tx, -1.0, 1.0);
                _mouseTargetY = Clamp(ty, -1.0, 1.0);
                _mouseActivityTimer = 2.0;
            }
        }

        public void OnMouseButtonDown(MouseButtonKind button)
        {
            WakeUp();
            _recentPressTimes.Enqueue(_elapsed);
            _mouseActivityTimer = 2.4;
            _mouseClickPress = 1.0;
            _rightSparkTimer = 0.13;

            switch (button)
            {
                case MouseButtonKind.Left:
                    _mouseLeftHeld = true;
                    _mouseLeftGlow = 1.0;
                    break;
                case MouseButtonKind.Right:
                    _mouseRightHeld = true;
                    _mouseRightGlow = 1.0;
                    break;
                case MouseButtonKind.Middle:
                    _mouseMiddleHeld = true;
                    _mouseWheelGlow = 1.0;
                    break;
                case MouseButtonKind.X1:
                case MouseButtonKind.X2:
                    _mouseSideGlow = 1.0;
                    break;
            }
        }

        public void OnMouseButtonUp(MouseButtonKind button)
        {
            switch (button)
            {
                case MouseButtonKind.Left: _mouseLeftHeld = false; break;
                case MouseButtonKind.Right: _mouseRightHeld = false; break;
                case MouseButtonKind.Middle: _mouseMiddleHeld = false; break;
            }
        }

        public void OnMouseWheel(int delta)
        {
            WakeUp();
            _mouseActivityTimer = 2.0;
            _mouseWheelGlow = 1.0;
            _mouseWheelNudge = delta > 0 ? -3.0 : 3.0;
            _mouseClickPress = 0.55;
        }

        public void WakeUp()
        {
            if (_isSleeping)
            {
                _isSleeping = false;
                _wakeBounce = 1.0;
            }
            _idleSeconds = 0.0;
        }

        public bool IsPointOnCatInteractiveArea(Point localPt)
        {
            return HitTestCatZone(localPt) != CatHoverZone.None;
        }

        public void UpdateCursorPosition(Point localPt, bool allowInteractBubbles)
        {
            _allowInteractBubbles = allowInteractBubbles;
            _prevLocalCursor = _hasLocalCursor ? _localCursor : localPt;
            _hasPrevLocalCursor = _hasLocalCursor;
            _localCursor = localPt;
            _hasLocalCursor = true;

            if (_isHandoverActive)
            {
                _hoverZone = CatHoverZone.None;
                return;
            }

            double moveDist = 0.0;
            double dxMove = 0.0;
            if (_hasPrevLocalCursor)
            {
                dxMove = _localCursor.X - _prevLocalCursor.X;
                double dyMove = _localCursor.Y - _prevLocalCursor.Y;
                moveDist = Math.Sqrt(dxMove * dxMove + dyMove * dyMove);
            }

            CatHoverZone zone = HitTestCatZone(localPt);
            bool zoneChanged = (zone != _hoverZone);
            _hoverZone = zone;

            if (zone != CatHoverZone.None)
            {
                WakeUp();
                // Pause mouse-on-mousepad mode while directly playing with the cat
                if (zone != CatHoverZone.AmbientBadge)
                {
                    _mouseActivityTimer = Math.Min(_mouseActivityTimer, 0.08);
                }
            }

            // Handle zone-specific hover & stroking responses
            if (zone == CatHoverZone.Head)
            {
                if (moveDist > 1.2 && moveDist < 80.0)
                {
                    _petIntensity = Clamp(_petIntensity + moveDist * 0.011, 0.0, 1.0);
                    _petDistanceAccum += moveDist;

                    if (_petDistanceAccum > 42.0 && _heartSpawnCooldown <= 0.0)
                    {
                        _petDistanceAccum = 0.0;
                        _heartSpawnCooldown = 0.24;
                        SpawnParticle(ParticleKind.Heart, localPt.X + (_rng.NextDouble() - 0.5) * 18.0, localPt.Y - 8.0,
                            (_rng.NextDouble() - 0.5) * 20.0, -34.0 - _rng.NextDouble() * 16.0, 1.05, 7.2,
                            Color.FromRgb(255, 118, 158));
                        if (_interactSoundCooldown <= 0.0)
                        {
                            RaiseSound(CatSoundEffect.Purr);
                            _interactSoundCooldown = 0.85;
                        }
                    }

                    if (_petIntensity > 0.62 && _interactBubbleCooldown <= 0.0)
                    {
                        EmitInteractBubble(PickPettingLine());
                        RaiseMeowSound();
                        _interactBubbleCooldown = 3.2;
                        _interactSoundCooldown = 0.90;
                    }
                }
            }
            else if (zone == CatHoverZone.LeftEar)
            {
                _earTickleLeft = Clamp(_earTickleLeft + 0.16 + moveDist * 0.015, 0.0, 1.0);
                if (zoneChanged || (moveDist > 8.0 && _heartSpawnCooldown <= 0.0))
                {
                    _leftEarAngle = -22.0;
                    _heartSpawnCooldown = 0.30;
                    SpawnParticle(ParticleKind.Sparkle, 154.0, 126.0, -16.0, -28.0, 0.72, 4.8, Color.FromRgb(255, 212, 102));
                    if (_interactSoundCooldown <= 0.0)
                    {
                        RaiseSound(CatSoundEffect.EarTickle);
                        _interactSoundCooldown = 0.45;
                    }
                    if (_interactBubbleCooldown <= 0.0 && _lastReactedZone != zone)
                    {
                        EmitInteractBubble(PickEarLine());
                        _interactBubbleCooldown = 2.6;
                        _lastReactedZone = zone;
                    }
                }
            }
            else if (zone == CatHoverZone.RightEar)
            {
                _earTickleRight = Clamp(_earTickleRight + 0.16 + moveDist * 0.015, 0.0, 1.0);
                if (zoneChanged || (moveDist > 8.0 && _heartSpawnCooldown <= 0.0))
                {
                    _rightEarAngle = 22.0;
                    _heartSpawnCooldown = 0.30;
                    SpawnParticle(ParticleKind.Sparkle, 250.0, 126.0, 16.0, -28.0, 0.72, 4.8, Color.FromRgb(255, 212, 102));
                    if (_interactSoundCooldown <= 0.0)
                    {
                        RaiseSound(CatSoundEffect.EarTickle);
                        _interactSoundCooldown = 0.45;
                    }
                    if (_interactBubbleCooldown <= 0.0 && _lastReactedZone != zone)
                    {
                        EmitInteractBubble(PickEarLine());
                        _interactBubbleCooldown = 2.6;
                        _lastReactedZone = zone;
                    }
                }
            }
            else if (zone == CatHoverZone.LeftCheek)
            {
                _cheekSquishLeft = Clamp(_cheekSquishLeft + 0.14 + moveDist * 0.012, 0.0, 1.0);
                if (moveDist > 1.5 && moveDist < 70.0)
                {
                    _petIntensity = Clamp(_petIntensity + moveDist * 0.008, 0.0, 1.0);
                    _petDistanceAccum += moveDist;
                    if (_petDistanceAccum > 48.0 && _heartSpawnCooldown <= 0.0)
                    {
                        _petDistanceAccum = 0.0;
                        _heartSpawnCooldown = 0.28;
                        SpawnParticle(ParticleKind.Heart, 152.0, 184.0, -14.0, -30.0, 0.95, 6.2, Color.FromRgb(255, 134, 170));
                        if (_interactSoundCooldown <= 0.0)
                        {
                            RaiseSound(CatSoundEffect.Purr);
                            _interactSoundCooldown = 0.85;
                        }
                    }
                    if (_petIntensity > 0.55 && _interactBubbleCooldown <= 0.0)
                    {
                        EmitInteractBubble(PickCheekLine());
                        RaiseMeowSound();
                        _interactBubbleCooldown = 3.2;
                        _interactSoundCooldown = 0.90;
                    }
                }
            }
            else if (zone == CatHoverZone.RightCheek)
            {
                _cheekSquishRight = Clamp(_cheekSquishRight + 0.14 + moveDist * 0.012, 0.0, 1.0);
                if (moveDist > 1.5 && moveDist < 70.0)
                {
                    _petIntensity = Clamp(_petIntensity + moveDist * 0.008, 0.0, 1.0);
                    _petDistanceAccum += moveDist;
                    if (_petDistanceAccum > 48.0 && _heartSpawnCooldown <= 0.0)
                    {
                        _petDistanceAccum = 0.0;
                        _heartSpawnCooldown = 0.28;
                        SpawnParticle(ParticleKind.Heart, 252.0, 184.0, 14.0, -30.0, 0.95, 6.2, Color.FromRgb(255, 134, 170));
                        if (_interactSoundCooldown <= 0.0)
                        {
                            RaiseSound(CatSoundEffect.Purr);
                            _interactSoundCooldown = 0.85;
                        }
                    }
                    if (_petIntensity > 0.55 && _interactBubbleCooldown <= 0.0)
                    {
                        EmitInteractBubble(PickCheekLine());
                        RaiseMeowSound();
                        _interactBubbleCooldown = 3.2;
                        _interactSoundCooldown = 0.90;
                    }
                }
            }
            else if (zone == CatHoverZone.CollarBell)
            {
                if (zoneChanged || moveDist > 2.0)
                {
                    double kick = (Math.Abs(dxMove) > 0.5) ? Clamp(dxMove * 18.0, -260.0, 260.0) : (_rng.NextDouble() < 0.5 ? -160.0 : 160.0);
                    _bellVelocity = Clamp(_bellVelocity + kick, -420.0, 420.0);
                    _petIntensity = Clamp(_petIntensity + moveDist * 0.006, 0.0, 0.85);
                    if (_heartSpawnCooldown <= 0.0)
                    {
                        _heartSpawnCooldown = 0.34;
                        SpawnParticle(ParticleKind.Note, 202.0 + (_rng.NextDouble() - 0.5) * 14.0, 220.0,
                            (_rng.NextDouble() - 0.5) * 24.0, -32.0, 0.95, 11.5, Color.FromRgb(255, 206, 84));
                    }
                    if (_interactSoundCooldown <= 0.0)
                    {
                        RaiseSound(CatSoundEffect.Bell);
                        _interactSoundCooldown = 0.42;
                    }
                    if (zoneChanged && _interactBubbleCooldown <= 0.0 && _lastReactedZone != zone)
                    {
                        EmitInteractBubble(PickBellLine());
                        _interactBubbleCooldown = 2.8;
                        _lastReactedZone = zone;
                    }
                }
            }
            else if (zone == CatHoverZone.AmbientBadge)
            {
                if (zoneChanged)
                {
                    _badgeSpinBoost = 1.0;
                    SpawnParticle(ParticleKind.Sparkle, 62.0, 134.0, 12.0, -24.0, 0.85, 5.2, Color.FromRgb(255, 224, 116));
                    if (_interactSoundCooldown <= 0.0)
                    {
                        RaiseSound(CatSoundEffect.BadgeChime);
                        _interactSoundCooldown = 0.55;
                    }
                }
            }
            else if (zone == CatHoverZone.None)
            {
                _lastReactedZone = CatHoverZone.None;
            }
        }

        public bool OnCatClick(Point localPt)
        {
            if (_isHandoverActive) return false;

            CatHoverZone zone = HitTestCatZone(localPt);
            if (zone == CatHoverZone.None) return false;

            WakeUp();
            _mouseActivityTimer = 0.0;

            switch (zone)
            {
                case CatHoverZone.Nose:
                    _noseBoopTimer = 1.0;
                    _wakeBounce = 0.85;
                    _leftEarAngle = -16.0;
                    _rightEarAngle = 16.0;
                    SpawnParticle(ParticleKind.Ring, 202.0, 184.0, 0.0, 0.0, 0.42, 16.0, Color.FromRgb(255, 132, 168));
                    SpawnParticle(ParticleKind.Sparkle, 192.0, 174.0, -22.0, -24.0, 0.72, 5.0, Color.FromRgb(255, 214, 102));
                    SpawnParticle(ParticleKind.Sparkle, 214.0, 174.0, 22.0, -24.0, 0.72, 5.0, Color.FromRgb(255, 214, 102));
                    EmitInteractBubble(PickNoseBoopLine());
                    RaiseSound(CatSoundEffect.Boop);
                    _interactBubbleCooldown = 0.9;
                    return true;

                case CatHoverZone.Head:
                    _petIntensity = Clamp(_petIntensity + 0.45, 0.0, 1.0);
                    _wakeBounce = 0.45;
                    SpawnParticle(ParticleKind.Heart, localPt.X - 8.0, localPt.Y - 6.0, -14.0, -38.0, 1.05, 7.5, Color.FromRgb(255, 112, 154));
                    SpawnParticle(ParticleKind.Heart, localPt.X + 10.0, localPt.Y - 10.0, 14.0, -42.0, 1.10, 6.4, Color.FromRgb(255, 152, 182));
                    EmitInteractBubble(PickPettingLine());
                    RaiseMeowSound();
                    _interactBubbleCooldown = 1.1;
                    return true;

                case CatHoverZone.LeftEar:
                    _earTickleLeft = 1.0;
                    _leftEarAngle = -28.0;
                    SpawnParticle(ParticleKind.Sparkle, 154.0, 124.0, -18.0, -30.0, 0.75, 5.2, Color.FromRgb(255, 212, 102));
                    EmitInteractBubble(PickEarLine());
                    RaiseSound(CatSoundEffect.EarTickle);
                    _interactBubbleCooldown = 1.0;
                    return true;

                case CatHoverZone.RightEar:
                    _earTickleRight = 1.0;
                    _rightEarAngle = 28.0;
                    SpawnParticle(ParticleKind.Sparkle, 250.0, 124.0, 18.0, -30.0, 0.75, 5.2, Color.FromRgb(255, 212, 102));
                    EmitInteractBubble(PickEarLine());
                    RaiseSound(CatSoundEffect.EarTickle);
                    _interactBubbleCooldown = 1.0;
                    return true;

                case CatHoverZone.LeftCheek:
                case CatHoverZone.RightCheek:
                    if (zone == CatHoverZone.LeftCheek) _cheekSquishLeft = 1.0;
                    else _cheekSquishRight = 1.0;
                    _petIntensity = Clamp(_petIntensity + 0.35, 0.0, 1.0);
                    SpawnParticle(ParticleKind.Heart, localPt.X, localPt.Y - 8.0,
                        zone == CatHoverZone.LeftCheek ? -16.0 : 16.0, -34.0, 0.95, 6.8, Color.FromRgb(255, 130, 168));
                    EmitInteractBubble(PickCheekLine());
                    RaiseMeowSound();
                    _interactBubbleCooldown = 1.0;
                    return true;

                case CatHoverZone.CollarBell:
                    _bellVelocity = (_rng.NextDouble() < 0.5 ? -360.0 : 360.0);
                    SpawnParticle(ParticleKind.Note, 194.0, 218.0, -18.0, -36.0, 1.0, 12.0, Color.FromRgb(255, 212, 92));
                    SpawnParticle(ParticleKind.Note, 210.0, 218.0, 18.0, -40.0, 1.05, 11.0, Color.FromRgb(126, 206, 255));
                    EmitInteractBubble(PickBellLine());
                    RaiseSound(CatSoundEffect.Bell);
                    _interactBubbleCooldown = 1.0;
                    return true;

                case CatHoverZone.LeftPaw:
                    _highFiveLeftTimer = 1.0;
                    _leftSparkTimer = 0.14;
                    SpawnParticle(ParticleKind.Ring, 266.0, 196.0, 0.0, 0.0, 0.40, 18.0, Color.FromRgb(255, 178, 102));
                    SpawnParticle(ParticleKind.Sparkle, 276.0, 184.0, 20.0, -28.0, 0.78, 5.2, Color.FromRgb(255, 214, 102));
                    EmitInteractBubble(PickHighFiveLine());
                    RaiseSound(CatSoundEffect.HighFive);
                    _interactBubbleCooldown = 0.9;
                    return true;

                case CatHoverZone.RightPaw:
                    _highFiveRightTimer = 1.0;
                    _rightSparkTimer = 0.14;
                    SpawnParticle(ParticleKind.Ring, 136.0, 198.0, 0.0, 0.0, 0.40, 18.0, Color.FromRgb(255, 178, 102));
                    SpawnParticle(ParticleKind.Sparkle, 126.0, 186.0, -20.0, -28.0, 0.78, 5.2, Color.FromRgb(255, 214, 102));
                    EmitInteractBubble(PickHighFiveLine());
                    RaiseSound(CatSoundEffect.HighFive);
                    _interactBubbleCooldown = 0.9;
                    return true;

                case CatHoverZone.AmbientBadge:
                    _badgeSpinBoost = 1.6;
                    SpawnParticle(ParticleKind.Sparkle, 50.0, 134.0, -18.0, -26.0, 0.9, 5.5, Color.FromRgb(255, 224, 112));
                    SpawnParticle(ParticleKind.Sparkle, 74.0, 134.0, 18.0, -28.0, 0.9, 5.0, Color.FromRgb(176, 218, 255));
                    EmitInteractBubble(_activeVariant == CatVariant.White ? "☀ 阳光暖洋洋~" : "☾ 月色真美~");
                    RaiseSound(CatSoundEffect.BadgeChime);
                    _interactBubbleCooldown = 1.2;
                    return true;
            }

            return false;
        }

        private CatHoverZone HitTestCatZone(Point pt)
        {
            double x = pt.X;
            double y = pt.Y;

            // Ambient Sun / Moon badge
            double bdx = x - 62.0;
            double bdy = y - 144.0;
            if (bdx * bdx + bdy * bdy <= 24.0 * 24.0)
            {
                return CatHoverZone.AmbientBadge;
            }

            // Raised paws (only when not actively slapping keyboard or gripping mouse)
            if (_leftPawDown < 0.35)
            {
                double lpx = x - 266.0;
                double lpy = y - 206.0;
                if (lpx * lpx + lpy * lpy <= 22.0 * 22.0)
                {
                    return CatHoverZone.LeftPaw;
                }
            }
            if (_rightPawDown < 0.35 && _mouseModeBlend < 0.35)
            {
                double rpx = x - 136.0;
                double rpy = y - 208.0;
                if (rpx * rpx + rpy * rpy <= 22.0 * 22.0)
                {
                    return CatHoverZone.RightPaw;
                }
            }

            // Nose (priority over face center)
            double ndx = x - 202.0;
            double ndy = y - 183.0;
            if (ndx * ndx + ndy * ndy <= 14.5 * 14.5)
            {
                return CatHoverZone.Nose;
            }

            // Collar bell & chin
            if (x >= 178.0 && x <= 226.0 && y >= 206.0 && y <= 236.0)
            {
                return CatHoverZone.CollarBell;
            }

            // Top of Head / Forehead (generous petting zone between ears)
            if (x >= 168.0 && x <= 236.0 && y >= 126.0 && y <= 172.0)
            {
                return CatHoverZone.Head;
            }

            // Left & Right Ears (outer pointed ear zones)
            if (x >= 132.0 && x <= 172.0 && y >= 106.0 && y <= 156.0)
            {
                return CatHoverZone.LeftEar;
            }
            if (x >= 232.0 && x <= 272.0 && y >= 106.0 && y <= 156.0)
            {
                return CatHoverZone.RightEar;
            }

            // Cheeks
            if (x >= 134.0 && x <= 186.0 && y >= 168.0 && y <= 216.0)
            {
                return CatHoverZone.LeftCheek;
            }
            if (x >= 218.0 && x <= 270.0 && y >= 168.0 && y <= 216.0)
            {
                return CatHoverZone.RightCheek;
            }

            return CatHoverZone.None;
        }

        private void EmitInteractBubble(string text)
        {
            if (!_allowInteractBubbles || IsPrivacyActive || string.IsNullOrEmpty(text))
            {
                return;
            }
            _bubbles.Push(text, BubbleKind.Interact, false);
        }

        private void RaiseSound(CatSoundEffect effect)
        {
            Action<CatSoundEffect> handler = SoundRequested;
            if (handler != null)
            {
                handler(effect);
            }
        }

        private void RaiseMeowSound()
        {
            RaiseSound(_activeVariant == CatVariant.Black ? CatSoundEffect.MeowBlue : CatSoundEffect.MeowSiamese);
        }

        private void SpawnParticle(ParticleKind kind, double x, double y, double vx, double vy, double lifetime, double size, Color color)
        {
            if (_particles.Count >= 18)
            {
                _particles.RemoveAt(0);
            }
            _particles.Add(new FloatingParticle
            {
                Kind = kind,
                X = x,
                Y = y,
                Vx = vx,
                Vy = vy,
                Age = 0.0,
                Lifetime = lifetime,
                Size = size,
                Phase = _rng.NextDouble() * Math.PI * 2.0,
                Color = color
            });
        }

        private string PickPettingLine()
        {
            string[] lines = (_activeVariant == CatVariant.Black)
                ? new string[] { "咕噜咕噜~", "蓝胖贴贴~", "摸头好舒服~", "呼噜噜~" }
                : new string[] { "呼噜呼噜~", "好舒服喵~", "再摸摸头~", "挖煤工开心~" };
            return lines[_rng.Next(lines.Length)];
        }

        private string PickEarLine()
        {
            string[] lines = new string[] { "耳朵痒痒~", "飞机耳启动!", "别挠耳朵啦~" };
            return lines[_rng.Next(lines.Length)];
        }

        private string PickNoseBoopLine()
        {
            string[] lines = new string[] { "Boop! 点到鼻子啦", "唔~ 鼻子痒!", "阿嚏~" };
            return lines[_rng.Next(lines.Length)];
        }

        private string PickCheekLine()
        {
            string[] lines = (_activeVariant == CatVariant.Black)
                ? new string[] { "别捏我发腮啦~", "蓝胖脸软软的~", "贴贴~" }
                : new string[] { "脸颊暖暖的~", "蹭蹭你的手~", "喵呜~" };
            return lines[_rng.Next(lines.Length)];
        }

        private string PickBellLine()
        {
            string[] lines = new string[] { "叮铃铃~", "挠下巴好爽~", "铃铛响啦♪" };
            return lines[_rng.Next(lines.Length)];
        }

        private string PickHighFiveLine()
        {
            string[] lines = new string[] { "啪! 击掌~", "摸到粉肉垫啦!", "Give me five!" };
            return lines[_rng.Next(lines.Length)];
        }

        public void Update(double dt)
        {
            if (dt > 0.05) dt = 0.05;
            _elapsed += dt;
            _idleSeconds += dt;

            if (_idleSeconds > 25.0 && !_isHandoverActive)
            {
                _isSleeping = true;
            }
            double sleepTarget = _isSleeping ? 1.0 : 0.0;
            _sleepBlend += (sleepTarget - _sleepBlend) * Math.Min(1.0, dt * 4.5);

            if (_wakeBounce > 0.0)
            {
                _wakeBounce = Math.Max(0.0, _wakeBounce - dt * 4.2);
            }

            if (_isHandoverActive)
            {
                _handoverTimer += dt;
                if (_handoverTimer >= 1.45 && !_handoverBubbleShown)
                {
                    _handoverBubbleShown = true;
                    string msg = (_toVariant == CatVariant.White)
                        ? "☀ 暹罗猫上岗啦!"
                        : "☾ 蓝猫接班啦!";
                    _bubbles.Push(msg, BubbleKind.Shift, false);
                    RaiseSound(_toVariant == CatVariant.White ? CatSoundEffect.ShiftDay : CatSoundEffect.ShiftNight);
                }

                if (_handoverTimer >= HandoverDuration)
                {
                    _activeVariant = _toVariant;
                    _fromVariant = _toVariant;
                    _isHandoverActive = false;
                    _handoverTimer = 0.0;
                }
            }

            while (_recentPressTimes.Count > 0 && (_elapsed - _recentPressTimes.Peek()) > 1.2)
            {
                _recentPressTimes.Dequeue();
            }
            double targetExcite = _recentPressTimes.Count >= 5
                ? Clamp((_recentPressTimes.Count - 4.0) / 6.0, 0.0, 1.0)
                : 0.0;
            _excitement += (targetExcite - _excitement) * Math.Min(1.0, dt * 5.0);

            if (_blinkProgress > 0.0)
            {
                _blinkProgress -= dt * 7.0;
                if (_blinkProgress < 0.0) _blinkProgress = 0.0;
            }
            else
            {
                _blinkCountdown -= dt;
                if (_blinkCountdown <= 0.0)
                {
                    _blinkProgress = 1.0;
                    _blinkCountdown = 2.1 + _rng.NextDouble() * 3.8;
                }
            }

            _earTwitchCountdown -= dt;
            if (_earTwitchCountdown <= 0.0)
            {
                if (_rng.NextDouble() < 0.5)
                    _leftEarAngle = -10.0;
                else
                    _rightEarAngle = 10.0;
                _earTwitchCountdown = 3.0 + _rng.NextDouble() * 5.0;
            }
            _leftEarAngle += (0.0 - _leftEarAngle) * Math.Min(1.0, dt * 14.0);
            _rightEarAngle += (0.0 - _rightEarAngle) * Math.Min(1.0, dt * 14.0);

            if (_leftPawHoldTimer > 0.0)
            {
                _leftPawHoldTimer -= dt;
            }
            else
            {
                _leftPawDown += (0.0 - _leftPawDown) * Math.Min(1.0, dt * 18.0);
            }
            if (_leftSparkTimer > 0.0) _leftSparkTimer = Math.Max(0.0, _leftSparkTimer - dt);

            if (_rightPawHoldTimer > 0.0)
            {
                _rightPawHoldTimer -= dt;
            }
            else
            {
                _rightPawDown += (0.0 - _rightPawDown) * Math.Min(1.0, dt * 18.0);
            }
            if (_rightSparkTimer > 0.0) _rightSparkTimer = Math.Max(0.0, _rightSparkTimer - dt);

            if (_mouseLeftHeld || _mouseRightHeld || _mouseMiddleHeld)
            {
                _mouseActivityTimer = Math.Max(_mouseActivityTimer, 0.8);
            }
            else if (_mouseActivityTimer > 0.0)
            {
                _mouseActivityTimer = Math.Max(0.0, _mouseActivityTimer - dt);
            }

            double mouseModeTarget = (_mouseActivityTimer > 0.0) ? 1.0 : 0.0;
            _mouseModeBlend += (mouseModeTarget - _mouseModeBlend) * Math.Min(1.0, dt * 12.0);

            _mouseCurrX += (_mouseTargetX - _mouseCurrX) * Math.Min(1.0, dt * 18.0);
            _mouseCurrY += (_mouseTargetY - _mouseCurrY) * Math.Min(1.0, dt * 18.0);

            double clickTarget = (_mouseLeftHeld || _mouseRightHeld || _mouseMiddleHeld) ? 1.0 : 0.0;
            _mouseClickPress += (clickTarget - _mouseClickPress) * Math.Min(1.0, dt * 16.0);

            _keyboard.Update(dt);
            if (!_mouseLeftHeld && _mouseLeftGlow > 0.0) _mouseLeftGlow = Math.Max(0.0, _mouseLeftGlow - dt * 5.5);
            if (!_mouseRightHeld && _mouseRightGlow > 0.0) _mouseRightGlow = Math.Max(0.0, _mouseRightGlow - dt * 5.5);
            if (!_mouseMiddleHeld && _mouseWheelGlow > 0.0) _mouseWheelGlow = Math.Max(0.0, _mouseWheelGlow - dt * 5.0);
            if (_mouseSideGlow > 0.0) _mouseSideGlow = Math.Max(0.0, _mouseSideGlow - dt * 5.0);
            _mouseWheelNudge += (0.0 - _mouseWheelNudge) * Math.Min(1.0, dt * 15.0);

            _bubbles.Update(dt);
            UpdateInteractions(dt);
            InvalidateVisual();
        }

        private void UpdateInteractions(double dt)
        {
            if (_heartSpawnCooldown > 0.0) _heartSpawnCooldown = Math.Max(0.0, _heartSpawnCooldown - dt);
            if (_interactBubbleCooldown > 0.0) _interactBubbleCooldown = Math.Max(0.0, _interactBubbleCooldown - dt);
            if (_interactSoundCooldown > 0.0) _interactSoundCooldown = Math.Max(0.0, _interactSoundCooldown - dt);
            if (_noseBoopTimer > 0.0) _noseBoopTimer = Math.Max(0.0, _noseBoopTimer - dt * 2.1);
            if (_highFiveLeftTimer > 0.0) _highFiveLeftTimer = Math.Max(0.0, _highFiveLeftTimer - dt * 2.8);
            if (_highFiveRightTimer > 0.0) _highFiveRightTimer = Math.Max(0.0, _highFiveRightTimer - dt * 2.8);
            if (_badgeSpinBoost > 0.0) _badgeSpinBoost = Math.Max(0.0, _badgeSpinBoost - dt * 1.6);

            // Near-cursor gaze tracking (tracks cursor smoothly across & slightly around the widget)
            bool cursorNear = _hasLocalCursor && !_isHandoverActive &&
                _localCursor.X >= -90.0 && _localCursor.X <= LogicalWidth + 90.0 &&
                _localCursor.Y >= -90.0 && _localCursor.Y <= LogicalHeight + 90.0;

            double nearTarget = cursorNear ? 1.0 : 0.0;
            _cursorNearBlend += (nearTarget - _cursorNearBlend) * Math.Min(1.0, dt * 8.0);

            if (cursorNear)
            {
                double dx = _localCursor.X - 202.0;
                double dy = _localCursor.Y - 174.0;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                double gx = Clamp(dx / 95.0, -1.0, 1.0);
                double gy = Clamp(dy / 75.0, -1.0, 1.0);
                _cursorGazeX += (gx - _cursorGazeX) * Math.Min(1.0, dt * 14.0);
                _cursorGazeY += (gy - _cursorGazeY) * Math.Min(1.0, dt * 14.0);

                double crossTarget = (_hoverZone == CatHoverZone.Nose || dist < 24.0) ? 1.0 : 0.0;
                _crossEyeBlend += (crossTarget - _crossEyeBlend) * Math.Min(1.0, dt * 12.0);
            }
            else
            {
                _crossEyeBlend += (0.0 - _crossEyeBlend) * Math.Min(1.0, dt * 10.0);
            }

            // Petting warmth decay (stays warm briefly while hand rests on head/cheeks, decays smoothly when away)
            bool isPetZone = (_hoverZone == CatHoverZone.Head || _hoverZone == CatHoverZone.LeftCheek ||
                _hoverZone == CatHoverZone.RightCheek || _hoverZone == CatHoverZone.CollarBell);
            double petDecay = isPetZone ? 0.22 : 0.72;
            _petIntensity = Math.Max(0.0, _petIntensity - dt * petDecay);
            if (!isPetZone)
            {
                _petDistanceAccum = Math.Max(0.0, _petDistanceAccum - dt * 90.0);
            }

            // Head lean into petting / cheek rub / nose boop recoil
            double targetLeanX = 0.0;
            double targetLeanY = 0.0;
            if (_noseBoopTimer > 0.0)
            {
                targetLeanY = -Math.Sin(_noseBoopTimer * Math.PI) * 6.5;
            }
            else if (_hoverZone == CatHoverZone.Head)
            {
                targetLeanX = Clamp((_localCursor.X - 202.0) * 0.10, -5.0, 5.0);
                targetLeanY = -2.2 - _petIntensity * 2.2;
            }
            else if (_hoverZone == CatHoverZone.LeftCheek)
            {
                targetLeanX = -5.5;
                targetLeanY = 1.0;
            }
            else if (_hoverZone == CatHoverZone.RightCheek)
            {
                targetLeanX = 5.5;
                targetLeanY = 1.0;
            }
            else if (_hoverZone == CatHoverZone.CollarBell)
            {
                targetLeanY = -3.8;
            }
            _headLeanX += (targetLeanX - _headLeanX) * Math.Min(1.0, dt * 11.0);
            _headLeanY += (targetLeanY - _headLeanY) * Math.Min(1.0, dt * 11.0);

            // Ear tickle, cheek squish, badge hover, and paw greeting blends
            double earLTarget = (_hoverZone == CatHoverZone.LeftEar) ? 1.0 : 0.0;
            double earRTarget = (_hoverZone == CatHoverZone.RightEar) ? 1.0 : 0.0;
            _earTickleLeft += (earLTarget - _earTickleLeft) * Math.Min(1.0, dt * (earLTarget > 0.5 ? 12.0 : 5.5));
            _earTickleRight += (earRTarget - _earTickleRight) * Math.Min(1.0, dt * (earRTarget > 0.5 ? 12.0 : 5.5));

            double cheekLTarget = (_hoverZone == CatHoverZone.LeftCheek) ? 1.0 : 0.0;
            double cheekRTarget = (_hoverZone == CatHoverZone.RightCheek) ? 1.0 : 0.0;
            _cheekSquishLeft += (cheekLTarget - _cheekSquishLeft) * Math.Min(1.0, dt * 8.0);
            _cheekSquishRight += (cheekRTarget - _cheekSquishRight) * Math.Min(1.0, dt * 8.0);

            double badgeTarget = (_hoverZone == CatHoverZone.AmbientBadge) ? 1.0 : 0.0;
            _badgeHoverBlend += (badgeTarget - _badgeHoverBlend) * Math.Min(1.0, dt * 10.0);

            double pawLTarget = (_hoverZone == CatHoverZone.LeftPaw || _highFiveLeftTimer > 0.0) ? 1.0 : 0.0;
            double pawRTarget = (_hoverZone == CatHoverZone.RightPaw || _highFiveRightTimer > 0.0) ? 1.0 : 0.0;
            _pawGreetLeft += (pawLTarget - _pawGreetLeft) * Math.Min(1.0, dt * 13.0);
            _pawGreetRight += (pawRTarget - _pawGreetRight) * Math.Min(1.0, dt * 13.0);

            // Collar bell damped pendulum physics
            double springAcc = -95.0 * _bellAngle - 6.5 * _bellVelocity;
            _bellVelocity += springAcc * dt;
            _bellAngle += _bellVelocity * dt;
            _bellAngle = Clamp(_bellAngle, -42.0, 42.0);

            // Floating interaction particles
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                FloatingParticle pt = _particles[i];
                pt.Age += dt;
                if (pt.Age >= pt.Lifetime)
                {
                    _particles.RemoveAt(i);
                    continue;
                }
                pt.X += pt.Vx * dt + Math.Sin(_elapsed * 5.0 + pt.Phase) * 9.0 * dt;
                pt.Y += pt.Vy * dt;
                pt.Vx *= Math.Pow(0.28, dt);
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double themeT = 0.0;
            CatVariant renderedCatVariant = _activeVariant;
            double catSlideX = 0.0;
            double catSlideY = 0.0;
            double catOpacity = 1.0;
            bool isWaving = false;
            double wavePhase = 0.0;

            if (_isHandoverActive)
            {
                themeT = SmoothStep(0.35, 1.35, _handoverTimer);

                if (_handoverTimer < 0.85)
                {
                    renderedCatVariant = _fromVariant;
                    isWaving = true;
                    wavePhase = _handoverTimer * 16.0;
                    double outT = SmoothStep(0.35, 0.85, _handoverTimer);
                    catSlideX = -outT * 210.0;
                    catSlideY = outT * 14.0;
                    catOpacity = 1.0 - SmoothStep(0.58, 0.85, _handoverTimer);
                }
                else
                {
                    renderedCatVariant = _toVariant;
                    double inT = SmoothStep(0.85, 1.50, _handoverTimer);
                    double bounce = Math.Sin(inT * Math.PI) * 7.0;
                    catSlideX = (1.0 - inT) * 210.0;
                    catSlideY = -bounce + (1.0 - inT) * 12.0;
                    catOpacity = SmoothStep(0.85, 1.08, _handoverTimer);
                    if (_handoverTimer >= 1.35 && _handoverTimer <= 2.10)
                    {
                        isWaving = true;
                        wavePhase = (_handoverTimer - 1.35) * 18.0;
                    }
                }
            }

            ThemePalette deskPalette = _isHandoverActive
                ? ThemePalette.Lerp(ThemePalette.ForVariant(_fromVariant), ThemePalette.ForVariant(_toVariant), themeT)
                : ThemePalette.ForVariant(_activeVariant);

            ThemePalette catPalette = ThemePalette.ForVariant(renderedCatVariant);
            bool isBlueCat = (renderedCatVariant == CatVariant.Black);

            // 1. Day Sun / Night Moon ambient badge
            DrawAmbientBadge(dc, renderedCatVariant, themeT);

            // 2. Refined Cartoon Siamese Cat / British Shorthair Blue Cat
            dc.PushOpacity(Clamp(catOpacity, 0.0, 1.0));
            dc.PushTransform(new TranslateTransform(catSlideX, catSlideY));
            DrawIllustratedCat(dc, catPalette, isBlueCat, isWaving);
            dc.Pop();
            dc.Pop();

            // 3. Cozy Tilted Desk + Full-Key 6-Row ANSI Keyboard + Mousepad & Wireless Mouse
            DrawDeskFullKeyboardAndMouse(dc, deskPalette);

            // 4. Expressive Cat Paws (Slapping exact pressed keycap or gripping mouse)
            dc.PushOpacity(Clamp(catOpacity, 0.0, 1.0));
            dc.PushTransform(new TranslateTransform(catSlideX, catSlideY));
            DrawPaws(dc, catPalette, isBlueCat, isWaving, wavePhase);
            dc.Pop();
            dc.Pop();

            // 5. Sleepy Zzz
            if (_sleepBlend > 0.15 && !_isHandoverActive)
            {
                DrawSleepZzz(dc, deskPalette, _sleepBlend);
            }

            // 6. Privacy indicator badge
            if (IsPrivacyActive)
            {
                DrawPrivacyBadge(dc, deskPalette);
            }

            // 7. Interactive floating particles (hearts, sparkles, music notes, rings)
            DrawParticles(dc);

            // 8. Comic floating speech bubbles
            DrawBubbles(dc, deskPalette);
        }

        private void DrawAmbientBadge(DrawingContext dc, CatVariant variant, double handoverBlend)
        {
            double nightAlpha;
            if (_isHandoverActive)
            {
                double fromN = (_fromVariant == CatVariant.Black) ? 1.0 : 0.0;
                double toN = (_toVariant == CatVariant.Black) ? 1.0 : 0.0;
                nightAlpha = fromN + (toN - fromN) * handoverBlend;
            }
            else
            {
                nightAlpha = (variant == CatVariant.Black) ? 1.0 : 0.0;
            }
            double dayAlpha = 1.0 - nightAlpha;

            Point center = new Point(62.0, 144.0 + Math.Sin(_elapsed * 1.4) * 2.5 - _badgeHoverBlend * 3.0);
            double badgeScale = 1.0 + _badgeHoverBlend * 0.14 + Math.Sin(_badgeSpinBoost * Math.PI) * 0.10;
            dc.PushTransform(new ScaleTransform(badgeScale, badgeScale, center.X, center.Y));

            if (dayAlpha > 0.02)
            {
                dc.PushOpacity(dayAlpha * 0.92);
                RadialGradientBrush halo = new RadialGradientBrush(
                    Color.FromArgb((byte)(115 + _badgeHoverBlend * 65), 255, 224, 130),
                    Color.FromArgb(0, 255, 224, 130));
                dc.DrawEllipse(halo, null, center, 24.0 + _badgeHoverBlend * 5.0, 24.0 + _badgeHoverBlend * 5.0);

                Pen rayPen = CreatePen(Color.FromRgb(255, 190, 86), 2.3);
                double baseAngle = _elapsed * (0.35 + _badgeHoverBlend * 1.3 + _badgeSpinBoost * 2.2);
                for (int i = 0; i < 8; i++)
                {
                    double a = baseAngle + i * (Math.PI / 4.0);
                    dc.DrawLine(rayPen,
                        new Point(center.X + Math.Cos(a) * 12.2, center.Y + Math.Sin(a) * 12.2),
                        new Point(center.X + Math.Cos(a) * 16.2, center.Y + Math.Sin(a) * 16.2));
                }

                dc.DrawEllipse(
                    new SolidColorBrush(Color.FromRgb(255, 214, 102)),
                    CreatePen(Color.FromRgb(220, 148, 42), 1.8),
                    center, 9.2, 9.2);
                dc.Pop();
            }

            if (nightAlpha > 0.02)
            {
                dc.PushOpacity(nightAlpha * 0.95);
                RadialGradientBrush halo = new RadialGradientBrush(
                    Color.FromArgb(100, 255, 224, 138),
                    Color.FromArgb(0, 255, 224, 138));
                dc.DrawEllipse(halo, null, center, 24.0, 24.0);

                EllipseGeometry full = new EllipseGeometry(center, 11.0, 11.0);
                EllipseGeometry cut = new EllipseGeometry(new Point(center.X + 5.0, center.Y - 3.0), 9.6, 9.6);
                CombinedGeometry crescent = new CombinedGeometry(GeometryCombineMode.Exclude, full, cut);
                dc.DrawGeometry(
                    new SolidColorBrush(Color.FromRgb(255, 224, 124)),
                    CreatePen(Color.FromRgb(206, 166, 68), 1.4),
                    crescent);

                DrawFourPointStar(dc, new Point(center.X + 19, center.Y - 12), 3.4 + Math.Sin(_elapsed * 3.1) * 0.7 + _badgeHoverBlend * 1.2, Color.FromRgb(255, 236, 168));
                DrawFourPointStar(dc, new Point(center.X - 17, center.Y + 13), 2.6 + Math.Cos(_elapsed * 2.4) * 0.6 + _badgeHoverBlend * 1.0, Color.FromRgb(186, 218, 255));
                dc.Pop();
            }

            dc.Pop();
        }

        private void DrawIllustratedCat(DrawingContext dc, ThemePalette p, bool isBlueCat, bool isWaving)
        {
            double breathRate = 1.9 - _sleepBlend * 0.75;
            double breath = Math.Sin(_elapsed * breathRate) * (2.0 - _sleepBlend * 0.5);
            double sleepDipY = _sleepBlend * 7.5;
            double wakePopY = -Math.Sin(_wakeBounce * Math.PI) * 7.5;
            double typingBounce = (_leftPawDown + _rightPawDown) * 1.3;

            double purrShiverX = (_petIntensity > 0.12) ? Math.Sin(_elapsed * 32.0) * _petIntensity * 0.75 : 0.0;
            double purrShiverY = (_petIntensity > 0.12) ? Math.Cos(_elapsed * 26.0) * _petIntensity * 0.45 : 0.0;

            double cx = 202.0 + _headLeanX + purrShiverX;
            double cy = 176.0 + breath + sleepDipY + wakePopY + typingBounce + _headLeanY + purrShiverY;

            double cursorTilt = _cursorNearBlend * _cursorGazeX * 3.4
                + (_cheekSquishRight - _cheekSquishLeft) * 6.5
                + Math.Sin(_elapsed * 4.5) * _petIntensity * 2.8;
            double mouseTilt = -(_mouseCurrX * _mouseModeBlend * 2.6);
            double headTilt = Math.Sin(_elapsed * 0.9) * 1.0 + _sleepBlend * 4.0 + Lerp(mouseTilt, cursorTilt, _cursorNearBlend);

            LinearGradientBrush furBrush = new LinearGradientBrush(p.FurLight, p.FurBase, 90.0);
            Brush earBrush = new SolidColorBrush(p.EarOuter);
            Brush innerEarBrush = new SolidColorBrush(p.InnerEar);
            Pen rimPen = isBlueCat ? CreatePen(p.FurRim, 5.0) : null;
            Pen outlinePen = CreatePen(p.Outline, 3.1);

            dc.PushTransform(new RotateTransform(headTilt, cx, cy + 32.0));

            // Breed-distinct ears: Siamese = sleeker taller dark pointed ears; Blue = chubbier compact ears
            double earOffsetX = isBlueCat ? 39.0 : 35.0;
            double earOffsetY = isBlueCat ? -25.0 : -28.0;
            double earHeightScale = isBlueCat ? 0.92 : 1.14;
            double leftTickleAngle = -_earTickleLeft * (22.0 + Math.Sin(_elapsed * 34.0) * 5.5) - _petIntensity * 6.0;
            double rightTickleAngle = _earTickleRight * (22.0 + Math.Sin(_elapsed * 34.0) * 5.5) + _petIntensity * 6.0;
            DrawBreedEar(dc, cx - earOffsetX, cy + earOffsetY, -19.0 + _leftEarAngle + leftTickleAngle, earHeightScale, earBrush, innerEarBrush, rimPen, outlinePen, true);
            DrawBreedEar(dc, cx + earOffsetX, cy + earOffsetY, 19.0 + _rightEarAngle + rightTickleAngle, earHeightScale, earBrush, innerEarBrush, rimPen, outlinePen, false);

            // Breed-distinct head & shoulder silhouette (Blue cat has iconic round chubby cheeks!)
            PathGeometry bodyGeo = BuildBreedSilhouette(cx, cy, isBlueCat);
            if (rimPen != null) dc.DrawGeometry(null, rimPen, bodyGeo);
            dc.DrawGeometry(furBrush, outlinePen, bodyGeo);

            // Clip inner coat details (soft shading & Siamese seal-point mask) inside silhouette
            dc.PushClip(bodyGeo);

            // Soft fur shading along lower jaw & chest side
            dc.DrawEllipse(
                new SolidColorBrush(Color.FromArgb(80, p.FurShadow.R, p.FurShadow.G, p.FurShadow.B)),
                null,
                new Point(cx + 28.0, cy + 28.0),
                42.0, 26.0);

            if (!isBlueCat)
            {
                // Iconic Siamese Seal-Point dark velvet mask (softly feathered across muzzle, nose bridge & around eyes!)
                RadialGradientBrush maskBrush = new RadialGradientBrush(p.MaskCenter, p.MaskEdge);
                maskBrush.GradientStops.Clear();
                maskBrush.GradientStops.Add(new GradientStop(Color.FromArgb(242, 66, 44, 36), 0.0));
                maskBrush.GradientStops.Add(new GradientStop(Color.FromArgb(228, 78, 54, 44), 0.50));
                maskBrush.GradientStops.Add(new GradientStop(Color.FromArgb(125, 114, 82, 66), 0.78));
                maskBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 146, 110, 88), 1.0));
                dc.DrawEllipse(maskBrush, null, new Point(cx, cy + 2.0), 42.0, 28.5);

                // Subtle Siamese darker forehead blaze connecting toward ears
                RadialGradientBrush browBrush = new RadialGradientBrush(
                    Color.FromArgb(120, 78, 54, 44),
                    Color.FromArgb(0, 118, 86, 68));
                dc.DrawEllipse(browBrush, null, new Point(cx, cy - 16.0), 22.0, 15.0);
            }
            else
            {
                // British Shorthair Blue plush round cheek highlights & soft silvery forehead sheen
                RadialGradientBrush sheen = new RadialGradientBrush(
                    Color.FromArgb(85, 206, 218, 236),
                    Color.FromArgb(0, 206, 218, 236));
                dc.DrawEllipse(sheen, null, new Point(cx, cy - 16.0), 34.0, 18.0);
                // Chubby lower jowl pillows
                Brush cheekPillow = new SolidColorBrush(Color.FromArgb(65, 186, 198, 218));
                dc.DrawEllipse(cheekPillow, null, new Point(cx - 24.0, cy + 16.0), 22.0, 15.0);
                dc.DrawEllipse(cheekPillow, null, new Point(cx + 24.0, cy + 16.0), 22.0, 15.0);
            }

            // Cute tiny chest fur tuft highlight
            PathGeometry tuft = new PathGeometry();
            PathFigure tf = new PathFigure(new Point(cx - 10, cy + 36), new PathSegment[]
            {
                new QuadraticBezierSegment(new Point(cx - 4, cy + 42), new Point(cx, cy + 38), true),
                new QuadraticBezierSegment(new Point(cx + 4, cy + 42), new Point(cx + 10, cy + 36), true)
            }, false);
            tuft.Figures.Add(tf);
            dc.DrawGeometry(null, CreatePen(Color.FromArgb(90, p.FurLight.R, p.FurLight.G, p.FurLight.B), 2.0), tuft);

            dc.Pop(); // end silhouette clip

            // Collar + swinging golden bell charm near desk line
            double collarY = cy + 44.0;
            PathGeometry collarGeo = new PathGeometry();
            PathFigure cf = new PathFigure(new Point(cx - 42.0, collarY - 3.0), new PathSegment[]
            {
                new QuadraticBezierSegment(new Point(cx, collarY + 9.0), new Point(cx + 42.0, collarY - 2.0), true)
            }, false);
            collarGeo.Figures.Add(cf);
            dc.DrawGeometry(null, CreatePen(p.Outline, 6.8), collarGeo);
            dc.DrawGeometry(null, CreatePen(p.Collar, 4.0), collarGeo);

            dc.PushTransform(new RotateTransform(_bellAngle, cx, collarY + 1.5));
            if (Math.Abs(_bellAngle) > 4.0 || _hoverZone == CatHoverZone.CollarBell)
            {
                dc.DrawEllipse(
                    new SolidColorBrush(Color.FromArgb(95, 255, 224, 110)),
                    null,
                    new Point(cx, collarY + 5.5), 8.2, 8.2);
            }
            dc.DrawEllipse(new SolidColorBrush(p.Charm), CreatePen(p.Outline, 1.7), new Point(cx, collarY + 5.5), 5.0, 5.0);
            dc.DrawLine(CreatePen(p.Outline, 1.2), new Point(cx - 2.4, collarY + 6.4), new Point(cx + 2.4, collarY + 6.4));
            dc.DrawEllipse(new SolidColorBrush(p.Outline), null, new Point(cx, collarY + 7.2), 1.1, 1.1);
            dc.Pop();

            // Rosy cheeks (warmer & bigger when petting, squishing cheeks, or excited)
            double leftBlushAlpha = Clamp((p.Blush.A / 255.0) + _excitement * 0.30 + _petIntensity * 0.34 + _cheekSquishLeft * 0.32, 0.0, 0.96);
            double rightBlushAlpha = Clamp((p.Blush.A / 255.0) + _excitement * 0.30 + _petIntensity * 0.34 + _cheekSquishRight * 0.32, 0.0, 0.96);
            Brush leftBlush = new SolidColorBrush(Color.FromArgb((byte)(leftBlushAlpha * 255), p.Blush.R, p.Blush.G, p.Blush.B));
            Brush rightBlush = new SolidColorBrush(Color.FromArgb((byte)(rightBlushAlpha * 255), p.Blush.R, p.Blush.G, p.Blush.B));
            dc.DrawEllipse(leftBlush, null, new Point(cx - 33.0, cy + 10.0), 9.5 + _petIntensity * 2.2 + _cheekSquishLeft * 2.5, 5.5 + _cheekSquishLeft * 1.4);
            dc.DrawEllipse(rightBlush, null, new Point(cx + 33.0, cy + 10.0), 9.5 + _petIntensity * 2.2 + _cheekSquishRight * 2.5, 5.5 + _cheekSquishRight * 1.4);

            // Expressive sapphire-blue (Siamese) or copper-amber (Blue Cat) illustrated eyes
            DrawBreedEyes(dc, cx, cy - 2.0, p, isBlueCat, isWaving);

            // Nose + cute 'w' cat mouth
            DrawMouth(dc, cx, cy + 11.0, p, isWaving);

            // Delicate whiskers (wiggle playfully when cheeks are rubbed or booped!)
            Pen whiskerPen = CreatePen(p.Whisker, 1.6);
            double wx = isBlueCat ? 48.0 : 44.0;
            double lwWig = Math.Sin(_elapsed * 26.0) * (_cheekSquishLeft * 3.0 + _noseBoopTimer * 2.4);
            double rwWig = Math.Sin(_elapsed * 26.0 + 1.2) * (_cheekSquishRight * 3.0 + _noseBoopTimer * 2.4);
            dc.DrawLine(whiskerPen, new Point(cx - wx, cy + 2), new Point(cx - wx - 17, cy - 2 + lwWig));
            dc.DrawLine(whiskerPen, new Point(cx - wx + 1, cy + 8), new Point(cx - wx - 18, cy + 8 - lwWig * 0.7));
            dc.DrawLine(whiskerPen, new Point(cx - wx + 2, cy + 14), new Point(cx - wx - 15, cy + 17 + lwWig));
            dc.DrawLine(whiskerPen, new Point(cx + wx, cy + 2), new Point(cx + wx + 17, cy - 2 + rwWig));
            dc.DrawLine(whiskerPen, new Point(cx + wx - 1, cy + 8), new Point(cx + wx + 18, cy + 8 - rwWig * 0.7));
            dc.DrawLine(whiskerPen, new Point(cx + wx - 2, cy + 14), new Point(cx + wx + 15, cy + 17 + rwWig));

            dc.Pop();
        }

        private void DrawBreedEar(DrawingContext dc, double pivotX, double pivotY, double angle, double heightScale,
            Brush outerBrush, Brush innerBrush, Pen rimPen, Pen outlinePen, bool isLeft)
        {
            dc.PushTransform(new RotateTransform(angle, pivotX, pivotY + 12.0));
            double dir = isLeft ? -1.0 : 1.0;

            PathGeometry outer = new PathGeometry();
            PathFigure of = new PathFigure(new Point(pivotX - 18.0 * dir, pivotY + 16.0), new PathSegment[]
            {
                new QuadraticBezierSegment(new Point(pivotX - 4.0 * dir, pivotY - 24.0 * heightScale), new Point(pivotX + 8.0 * dir, pivotY - 21.0 * heightScale), true),
                new QuadraticBezierSegment(new Point(pivotX + 20.0 * dir, pivotY - 7.0 * heightScale), new Point(pivotX + 18.0 * dir, pivotY + 18.0), true)
            }, true);
            outer.Figures.Add(of);

            if (rimPen != null) dc.DrawGeometry(null, rimPen, outer);
            dc.DrawGeometry(outerBrush, outlinePen, outer);

            PathGeometry inner = new PathGeometry();
            PathFigure inf = new PathFigure(new Point(pivotX - 8.5 * dir, pivotY + 12.0), new PathSegment[]
            {
                new QuadraticBezierSegment(new Point(pivotX - 1.0 * dir, pivotY - 12.0 * heightScale), new Point(pivotX + 6.0 * dir, pivotY - 10.0 * heightScale), true),
                new QuadraticBezierSegment(new Point(pivotX + 12.0 * dir, pivotY - 1.5 * heightScale), new Point(pivotX + 10.0 * dir, pivotY + 12.0), true)
            }, true);
            inner.Figures.Add(inf);
            dc.DrawGeometry(innerBrush, null, inner);

            dc.Pop();
        }

        private PathGeometry BuildBreedSilhouette(double cx, double cy, bool isBlueCat)
        {
            // British Shorthair Blue cat has plumper rounder cheeks ("发腮") vs Siamese sleeker face
            double cheekW = isBlueCat ? 70.0 : 61.0;
            double shoulderW = isBlueCat ? 70.0 : 63.0;
            double crownY = isBlueCat ? -36.0 : -38.0;

            PathGeometry geo = new PathGeometry();
            PathFigure fig = new PathFigure(new Point(cx - shoulderW, cy + 68.0), new PathSegment[]
            {
                new BezierSegment(
                    new Point(cx - cheekW - 4.0, cy + 28.0),
                    new Point(cx - cheekW, cy - 32.0),
                    new Point(cx, cy + crownY),
                    true),
                new BezierSegment(
                    new Point(cx + cheekW, cy - 32.0),
                    new Point(cx + cheekW + 4.0, cy + 28.0),
                    new Point(cx + shoulderW, cy + 68.0),
                    true),
                new LineSegment(new Point(cx - shoulderW, cy + 68.0), true)
            }, true);
            geo.Figures.Add(fig);
            return geo;
        }

        private void DrawBreedEyes(DrawingContext dc, double cx, double cy, ThemePalette p, bool isBlueCat, bool isWaving)
        {
            double eyeOffsetX = isBlueCat ? 21.5 : 19.5;
            double mouseLookX = -_mouseCurrX * _mouseModeBlend * 2.8;
            double mouseLookY = -_mouseCurrY * _mouseModeBlend * 1.6;
            double cursorLookX = _cursorGazeX * 3.4;
            double cursorLookY = _cursorGazeY * 2.3;
            double lookX = Lerp(mouseLookX, cursorLookX, _cursorNearBlend);
            double lookY = Lerp(mouseLookY, cursorLookY, _cursorNearBlend);

            bool boopScrunch = _noseBoopTimer > 0.22;
            bool happyArc = isWaving || _excitement > 0.65 || _petIntensity > 0.36;
            bool sleeping = _sleepBlend > 0.55;
            bool blinking = _blinkProgress > 0.28;

            Color arcCol = isBlueCat ? p.Outline : Color.FromRgb(236, 218, 200);
            Pen eyeArcPen = CreatePen(arcCol, 2.8);

            if (boopScrunch)
            {
                // Playful comic '> <' scrunched eyes on nose boop
                double lx = cx - eyeOffsetX;
                double rxEye = cx + eyeOffsetX;
                dc.DrawLine(eyeArcPen, new Point(lx - 6.0, cy - 4.5), new Point(lx + 4.5, cy + 0.5));
                dc.DrawLine(eyeArcPen, new Point(lx + 4.5, cy + 0.5), new Point(lx - 6.0, cy + 5.5));
                dc.DrawLine(eyeArcPen, new Point(rxEye + 6.0, cy - 4.5), new Point(rxEye - 4.5, cy + 0.5));
                dc.DrawLine(eyeArcPen, new Point(rxEye - 4.5, cy + 0.5), new Point(rxEye + 6.0, cy + 5.5));
                return;
            }

            if (sleeping)
            {
                DrawArcCurve(dc, eyeArcPen, cx - eyeOffsetX - 7, cy + 1, cx - eyeOffsetX, cy + 7, cx - eyeOffsetX + 7, cy + 1);
                DrawArcCurve(dc, eyeArcPen, cx + eyeOffsetX - 7, cy + 1, cx + eyeOffsetX, cy + 7, cx + eyeOffsetX + 7, cy + 1);
                return;
            }

            if (happyArc)
            {
                DrawArcCurve(dc, eyeArcPen, cx - eyeOffsetX - 7, cy + 4, cx - eyeOffsetX, cy - 5, cx - eyeOffsetX + 7, cy + 4);
                DrawArcCurve(dc, eyeArcPen, cx + eyeOffsetX - 7, cy + 4, cx + eyeOffsetX, cy - 5, cx + eyeOffsetX + 7, cy + 4);
                return;
            }

            if (blinking)
            {
                dc.DrawLine(eyeArcPen, new Point(cx - eyeOffsetX - 7, cy + 1), new Point(cx - eyeOffsetX + 7, cy + 1));
                dc.DrawLine(eyeArcPen, new Point(cx + eyeOffsetX - 7, cy + 1), new Point(cx + eyeOffsetX + 7, cy + 1));
                return;
            }

            LinearGradientBrush irisBrush = new LinearGradientBrush(p.EyeTop, p.EyeBottom, 90.0);
            Brush pupilBrush = new SolidColorBrush(p.EyePupil);
            Pen eyeRim = CreatePen(p.Outline, 1.8);

            // British Shorthair has iconic big round copper eyes; Siamese has sleek luminous almond-round sapphire eyes
            double rx = isBlueCat ? 8.2 : 7.6;
            double ry = isBlueCat ? 8.4 : 7.5;

            for (int side = -1; side <= 1; side += 2)
            {
                double ex = cx + side * eyeOffsetX + lookX * 0.65;
                double ey = cy + lookY * 0.65;

                // Adorable slight cross-eyed curiosity when cursor hovers right near nose!
                double pupilShiftX = lookX * 0.55 - side * _crossEyeBlend * 3.1;
                double pupilShiftY = lookY * 0.45 + _crossEyeBlend * 1.4;

                dc.DrawEllipse(irisBrush, eyeRim, new Point(ex, ey), rx, ry);
                dc.DrawEllipse(pupilBrush, null, new Point(ex + pupilShiftX, ey + pupilShiftY), 3.6 + _petIntensity * 0.6, 5.2 + _petIntensity * 0.5);
                dc.DrawEllipse(Brushes.White, null, new Point(ex - 2.4, ey - 2.7), 2.5, 2.5);
                dc.DrawEllipse(Brushes.White, null, new Point(ex + 2.4, ey + 2.5), 1.2, 1.2);

                double sparkleLevel = Math.Max(_excitement, _petIntensity * 0.9);
                if (sparkleLevel > 0.25)
                {
                    DrawFourPointStar(dc, new Point(ex + 2.4, ey - 3.0), 2.6 * sparkleLevel, Colors.White);
                }
            }
        }

        private void DrawMouth(DrawingContext dc, double cx, double cy, ThemePalette p, bool isWaving)
        {
            // Cute inverted-triangle cat nose (wiggles slightly on nose boop!)
            double nosePop = Math.Sin(_noseBoopTimer * Math.PI) * 1.4;
            PathGeometry nose = new PathGeometry();
            PathFigure nf = new PathFigure(new Point(cx - 3.2 - nosePop * 0.4, cy - 5.0 - nosePop), new PathSegment[]
            {
                new LineSegment(new Point(cx + 3.2 + nosePop * 0.4, cy - 5.0 - nosePop), true),
                new LineSegment(new Point(cx, cy - 1.8 - nosePop * 0.4), true)
            }, true);
            nose.Figures.Add(nf);
            dc.DrawGeometry(new SolidColorBrush(p.Nose), null, nose);

            Pen mouthPen = CreatePen(p.Mouth, 2.2);

            if (_noseBoopTimer > 0.20 || _hoverZone == CatHoverZone.Nose)
            {
                // Surprised / curious tiny 'o' mouth when hovering or booping the nose
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 138, 162)), mouthPen, new Point(cx, cy + 4.2), 3.6, 4.2);
            }
            else if ((_excitement > 0.6 || isWaving || _petIntensity > 0.42) && _sleepBlend < 0.3)
            {
                PathGeometry openMouth = new PathGeometry();
                PathFigure mf = new PathFigure(new Point(cx - 5.8, cy + 0.5), new PathSegment[]
                {
                    new QuadraticBezierSegment(new Point(cx, cy + 11.5), new Point(cx + 5.8, cy + 0.5), true)
                }, true);
                openMouth.Figures.Add(mf);
                dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(255, 138, 162)), mouthPen, openMouth);
            }
            else
            {
                DrawArcCurve(dc, mouthPen, cx - 8.0, cy + 0.5, cx - 4.0, cy + 5.8, cx, cy + 0.5);
                DrawArcCurve(dc, mouthPen, cx, cy + 0.5, cx + 4.0, cy + 5.8, cx + 8.0, cy + 0.5);
            }
        }

        private void DrawDeskFullKeyboardAndMouse(DrawingContext dc, ThemePalette p)
        {
            // Soft floating shadow beneath desk
            RadialGradientBrush deskShadow = new RadialGradientBrush(
                Color.FromArgb(68, 16, 16, 26),
                Color.FromArgb(0, 16, 16, 26));
            dc.DrawEllipse(deskShadow, null, new Point(204.0, 332.0), 184.0, 14.0);

            // Cozy gently tilted desk surface (matching classic Bongo Cat angle: mouse on left, keyboard on right)
            PathGeometry deskTop = new PathGeometry();
            PathFigure dtf = new PathFigure(new Point(18.0, 238.0), new PathSegment[]
            {
                new LineSegment(new Point(394.0, 224.0), true),
                new QuadraticBezierSegment(new Point(400.0, 224.0), new Point(400.0, 234.0), true),
                new LineSegment(new Point(396.0, 304.0), true),
                new QuadraticBezierSegment(new Point(396.0, 314.0), new Point(386.0, 315.0), true),
                new LineSegment(new Point(28.0, 329.0), true),
                new QuadraticBezierSegment(new Point(18.0, 329.0), new Point(16.0, 320.0), true),
                new LineSegment(new Point(10.0, 249.0), true),
                new QuadraticBezierSegment(new Point(8.0, 239.0), new Point(18.0, 238.0), true)
            }, true);
            deskTop.Figures.Add(dtf);

            // Front desk bevel
            PathGeometry deskBevel = new PathGeometry();
            PathFigure dbf = new PathFigure(new Point(16.0, 320.0), new PathSegment[]
            {
                new LineSegment(new Point(396.0, 306.0), true),
                new LineSegment(new Point(396.0, 314.0), true),
                new QuadraticBezierSegment(new Point(394.0, 321.0), new Point(386.0, 322.0), true),
                new LineSegment(new Point(30.0, 336.0), true),
                new QuadraticBezierSegment(new Point(20.0, 337.0), new Point(18.0, 331.0), true)
            }, true);
            deskBevel.Figures.Add(dbf);

            Pen deskPen = CreatePen(p.DeskOutline, 2.6);
            dc.DrawGeometry(new SolidColorBrush(p.DeskFront), deskPen, deskBevel);
            dc.DrawGeometry(new LinearGradientBrush(p.DeskTopLight, p.DeskTopDark, 90.0), deskPen, deskTop);

            // Tilted coordinate group matching the desk (~-2.3 degrees)
            dc.PushTransform(new RotateTransform(-2.3, 205.0, 276.0));

            // --- Mousepad & Wireless Mouse (viewer's LEFT = cat's RIGHT hand!) ---
            Rect padRect = new Rect(26.0, 236.0, 86.0, 78.0);
            dc.DrawRoundedRectangle(
                new SolidColorBrush(p.MousePad),
                CreatePen(Color.FromArgb(145, p.DeskOutline.R, p.DeskOutline.G, p.DeskOutline.B), 1.6),
                padRect, 12.0, 12.0);

            // Cat POV: moving real mouse right moves to cat's right (viewer's left); moving up moves forward (viewer's down)
            double mx = 69.0 - _mouseCurrX * 15.0;
            double my = 275.0 - _mouseCurrY * 13.0 + _mouseClickPress * 1.8;
            DrawMouse(dc, mx, my, p);

            // --- Complete 6-Row Full-Key ANSI Mechanical Keyboard (viewer's RIGHT, 180-deg cat POV!) ---
            Rect kbRect = new Rect(KbX, KbY, KbW, KbH);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(35, 0, 0, 0)), null,
                new Rect(KbX + 1.5, KbY + 2.5, KbW, KbH), 7.5, 7.5);
            dc.DrawRoundedRectangle(new SolidColorBrush(p.KeyboardBody), CreatePen(p.DeskOutline, 2.0), kbRect, 7.5, 7.5);

            // Recessed key plate
            Rect trayRect = new Rect(KbX + 4.5, KbY + 4.5, KbW - 9.0, KbH - 9.0);
            dc.DrawRoundedRectangle(new SolidColorBrush(p.KeyboardTray), null, trayRect, 4.0, 4.0);

            double innerW = KbW - KbPadX * 2.0;
            double innerH = KbH - KbPadY * 2.0;
            double unitW = innerW / FullKeyboardModel.TotalUnitsX;
            double rowH = innerH / FullKeyboardModel.RowCount;
            double gapX = 1.6;
            double gapY = 1.8;

            Pen capBorder = CreatePen(Color.FromArgb(120, p.DeskOutline.R, p.DeskOutline.G, p.DeskOutline.B), 0.85);
            IList<KeyCapSpec> keys = _keyboard.Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                KeyCapSpec k = keys[i];
                // 180-degree cat perspective: Spacebar closest to cat (top), Esc/F-row at front edge (bottom), WASD/Ctrl on viewer's right (cat's left hand)
                double mirroredUnitX = FullKeyboardModel.TotalUnitsX - (k.X + k.Width);
                double mirroredRow = (FullKeyboardModel.RowCount - 1) - k.Y;

                double kw = Math.Max(4.0, k.Width * unitW - gapX);
                double kh = Math.Max(4.0, rowH - gapY);
                double kx = KbX + KbPadX + mirroredUnitX * unitW + gapX * 0.5;
                double ky = KbY + KbPadY + mirroredRow * rowH + gapY * 0.5 + k.Glow * 1.1;

                bool isModifierStyle = (k.Y == 0 || (k.Width >= 1.2 && k.VkCode != 0x20));
                Color baseCap = isModifierStyle ? p.KeyCapMod : p.KeyCap;
                Color fillCol = ThemePalette.LerpColor(baseCap, p.KeyCapLit, k.Glow);
                Rect kr = new Rect(kx, ky, kw, kh);

                if (k.Glow > 0.05)
                {
                    Rect halo = new Rect(kx - 1.2, ky - 1.0, kw + 2.4, kh + 2.2);
                    dc.DrawRoundedRectangle(
                        new SolidColorBrush(Color.FromArgb((byte)(k.Glow * 145), p.KeyCapLit.R, p.KeyCapLit.G, p.KeyCapLit.B)),
                        null, halo, 3.0, 3.0);
                }

                dc.DrawRoundedRectangle(new SolidColorBrush(fillCol), capBorder, kr, 2.2, 2.2);

                if (!string.IsNullOrEmpty(k.Label) && (!UseCompactLegends || k.Glow > 0.25))
                {
                    double fs = (k.Label.Length == 1) ? 6.4 : (k.Label.Length == 2 ? 5.4 : 4.7);
                    if (UseCompactLegends) fs = Math.Min(8.0, fs + 1.2);
                    Color txtCol = ThemePalette.LerpColor(p.KeyCapLegend, p.KeyCapLitText, k.Glow);
                    FormattedText ft = CreateFormattedText(k.Label, LegendTypeface, fs, txtCol);
                    dc.DrawText(ft, new Point(kx + (kw - ft.Width) * 0.5, ky + (kh - ft.Height) * 0.5 - 0.3));
                }
            }

            dc.Pop();
        }

        private void DrawMouse(DrawingContext dc, double mx, double my, ThemePalette p)
        {
            Pen outline = CreatePen(p.DeskOutline, 2.0);
            Rect body = new Rect(mx - 15.0, my - 20.0, 30.0, 40.0);

            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), null,
                new Rect(body.X + 1.5, body.Y + 2.5, body.Width, body.Height), 14.0, 14.0);
            dc.DrawRoundedRectangle(new SolidColorBrush(p.MouseBody), outline, body, 14.0, 14.0);

            // Cat POV: mouse buttons face DOWN (forward away from cat)!
            // Cat's right-hand index finger (Left Click) = inner/right half of mouse; middle finger (Right Click) = outer/left half of mouse
            if (_mouseLeftGlow > 0.02)
            {
                dc.PushOpacity(_mouseLeftGlow * 0.88);
                dc.DrawRoundedRectangle(new SolidColorBrush(p.MouseLit), null, new Rect(mx + 0.5, my + 1.5, 13.0, 17.0), 8.0, 8.0);
                dc.Pop();
            }
            if (_mouseRightGlow > 0.02)
            {
                dc.PushOpacity(_mouseRightGlow * 0.88);
                dc.DrawRoundedRectangle(new SolidColorBrush(p.MouseLit), null, new Rect(mx - 13.5, my + 1.5, 13.0, 17.0), 8.0, 8.0);
                dc.Pop();
            }
            if (_mouseSideGlow > 0.02)
            {
                dc.PushOpacity(_mouseSideGlow);
                // Thumb side buttons are on the inner (right) edge facing keyboard
                dc.DrawRoundedRectangle(new SolidColorBrush(p.MouseLit), null, new Rect(mx + 13.0, my - 5.0, 3.5, 11.0), 1.5, 1.5);
                dc.Pop();
            }

            Pen divPen = CreatePen(Color.FromArgb(140, p.DeskOutline.R, p.DeskOutline.G, p.DeskOutline.B), 1.3);
            dc.DrawLine(divPen, new Point(mx - 14.0, my + 1.5), new Point(mx + 14.0, my + 1.5));
            dc.DrawLine(divPen, new Point(mx, my + 1.5), new Point(mx, my + 19.0));

            // Scroll wheel on lower (front) half between left & right buttons
            Color wheelCol = ThemePalette.LerpColor(p.DeskOutline, p.MouseWheel, _mouseWheelGlow);
            dc.DrawRoundedRectangle(
                new SolidColorBrush(wheelCol),
                null,
                new Rect(mx - 2.3, my + 5.5 - _mouseWheelNudge, 4.6, 8.5),
                2.2, 2.2);
        }

        private void DrawPaws(DrawingContext dc, ThemePalette p, bool isBlueCat, bool isWaving, double wavePhase)
        {
            double breath = Math.Sin(_elapsed * 1.9) * 1.5;

            // Compute exact pixel coordinate on 180-deg cat-POV keyboard:
            // Cat's LEFT hand (left-half keys like WASD/Ctrl) -> viewer's RIGHT side of keyboard!
            // Cat's RIGHT hand (right-half keys like Enter/JKL + Mouse) -> viewer's LEFT side!
            double catLeftKeyX = KbX + KbPadX + (1.0 - _leftTargetNormX) * (KbW - KbPadX * 2.0);
            double catLeftKeyY = KbY + KbPadY + (1.0 - _leftTargetNormY) * (KbH - KbPadY * 2.0) - 4.0;

            double catRightKeyX = KbX + KbPadX + (1.0 - _rightTargetNormX) * (KbW - KbPadX * 2.0);
            double catRightKeyY = KbY + KbPadY + (1.0 - _rightTargetNormY) * (KbH - KbPadY * 2.0);

            // --- Cat's RIGHT Paw (viewer's LEFT side: Mouse + right-half keys) ---
            double rightHighFivePop = Math.Sin(_highFiveRightTimer * Math.PI) * 14.0;
            double rightRaisedX = 136.0 - _pawGreetRight * 8.0;
            double rightRaisedY = 210.0 + breath - _pawGreetRight * 13.0 - rightHighFivePop;

            if (isWaving)
            {
                double waveX = rightRaisedX - 16.0 + Math.Sin(wavePhase) * 10.0;
                double waveY = rightRaisedY - 22.0;
                DrawSinglePaw(dc, waveX, waveY, -28.0 + Math.Sin(wavePhase) * 20.0, p, isBlueCat, true);
            }
            else
            {
                double kbX = Lerp(rightRaisedX, catRightKeyX, _rightPawDown);
                double kbY = Lerp(rightRaisedY, catRightKeyY, _rightPawDown);
                double kbRot = Lerp(-18.0 - _pawGreetRight * 14.0 + Math.Sin(_elapsed * 12.0) * _pawGreetRight * 6.0, 6.0, _rightPawDown);

                double mouseWorldX = 68.0 - _mouseCurrX * 15.0;
                double mouseWorldY = 278.0 - _mouseCurrY * 13.0 + _mouseClickPress * 4.5;
                double mouseRot = 8.0 - _mouseCurrX * 7.0;

                double rx = Lerp(kbX, mouseWorldX, _mouseModeBlend);
                double ry = Lerp(kbY, mouseWorldY, _mouseModeBlend);
                double rRot = Lerp(kbRot, mouseRot, _mouseModeBlend);
                bool showRightBeans = (_mouseModeBlend < 0.35 && _rightPawDown < 0.45) || _pawGreetRight > 0.35;

                DrawSinglePaw(dc, rx, ry, rRot, p, isBlueCat, showRightBeans);

                if (_rightSparkTimer > 0.0)
                {
                    double sx = Lerp(catRightKeyX, mouseWorldX, _mouseModeBlend);
                    double sy = Lerp(catRightKeyY + 10.0, mouseWorldY - 12.0, _mouseModeBlend);
                    if (_highFiveRightTimer > 0.2)
                    {
                        sx = rightRaisedX;
                        sy = rightRaisedY - 4.0;
                    }
                    DrawTapSpark(dc, sx, sy, _rightSparkTimer / 0.14, p.AccentSpark);
                }
            }

            // --- Cat's LEFT Paw (viewer's RIGHT side: WASD / Ctrl / left-half keys) ---
            double leftHighFivePop = Math.Sin(_highFiveLeftTimer * Math.PI) * 14.0;
            double leftRaisedX = 266.0 + _pawGreetLeft * 8.0;
            double leftRaisedY = 208.0 + breath - _pawGreetLeft * 13.0 - leftHighFivePop;

            double lx = Lerp(leftRaisedX, catLeftKeyX, _leftPawDown);
            double ly = Lerp(leftRaisedY, catLeftKeyY, _leftPawDown);
            double lRot = Lerp(18.0 + _pawGreetLeft * 14.0 - Math.Sin(_elapsed * 12.0) * _pawGreetLeft * 6.0, -6.0, _leftPawDown);
            DrawSinglePaw(dc, lx, ly, lRot, p, isBlueCat, _leftPawDown < 0.45 || _pawGreetLeft > 0.35);

            if (_leftSparkTimer > 0.0)
            {
                double sx = (_highFiveLeftTimer > 0.2) ? leftRaisedX : catLeftKeyX;
                double sy = (_highFiveLeftTimer > 0.2) ? (leftRaisedY - 4.0) : (catLeftKeyY + 10.0);
                DrawTapSpark(dc, sx, sy, _leftSparkTimer / 0.14, p.AccentSpark);
            }
        }

        private void DrawSinglePaw(DrawingContext dc, double cx, double cy, double angle, ThemePalette p, bool isBlueCat, bool showBeans)
        {
            dc.PushTransform(new RotateTransform(angle, cx, cy));

            // Siamese seal-point paw has chocolate tip fading toward cream wrist; Blue cat has plush blue-grey gradient
            LinearGradientBrush pawBrush = new LinearGradientBrush(p.PawTip, p.PawWrist, showBeans ? 90.0 : 270.0);
            Pen outline = CreatePen(p.Outline, 2.8);

            if (isBlueCat)
            {
                dc.DrawEllipse(null, CreatePen(p.FurRim, 4.4), new Point(cx, cy), 15.8, 13.2);
            }

            dc.DrawEllipse(pawBrush, outline, new Point(cx, cy), 15.8, 13.2);

            if (showBeans)
            {
                Brush pad = new SolidColorBrush(p.PawPad);
                dc.DrawEllipse(pad, null, new Point(cx, cy + 2.4), 5.6, 4.2);
                dc.DrawEllipse(pad, null, new Point(cx - 6.2, cy - 3.2), 2.5, 2.9);
                dc.DrawEllipse(pad, null, new Point(cx, cy - 5.4), 2.5, 3.0);
                dc.DrawEllipse(pad, null, new Point(cx + 6.2, cy - 3.2), 2.5, 2.9);
            }
            else
            {
                Pen dimple = CreatePen(isBlueCat ? p.DeskOutline : p.Outline, 1.9);
                dc.DrawLine(dimple, new Point(cx - 4.8, cy + 6.5), new Point(cx - 4.8, cy + 11.2));
                dc.DrawLine(dimple, new Point(cx + 4.8, cy + 6.5), new Point(cx + 4.8, cy + 11.2));
            }

            dc.Pop();
        }

        private void DrawTapSpark(DrawingContext dc, double cx, double cy, double intensity, Color color)
        {
            dc.PushOpacity(Clamp(intensity, 0.0, 1.0));
            Pen sparkPen = CreatePen(color, 2.0);
            double r1 = 9.5 + (1.0 - intensity) * 7.5;
            double r2 = r1 + 5.5;
            double[] angles = new double[] { -2.4, -1.6, -0.8, 0.2 };
            for (int i = 0; i < angles.Length; i++)
            {
                double a = angles[i];
                dc.DrawLine(
                    sparkPen,
                    new Point(cx + Math.Cos(a) * r1, cy + Math.Sin(a) * r1),
                    new Point(cx + Math.Cos(a) * r2, cy + Math.Sin(a) * r2));
            }
            dc.Pop();
        }

        private void DrawSleepZzz(DrawingContext dc, ThemePalette p, double alpha)
        {
            for (int i = 0; i < 3; i++)
            {
                double phase = (_elapsed * 0.45 + i * 0.33) % 1.0;
                double zx = 274.0 + phase * 22.0 + Math.Sin(phase * 5.0) * 4.0;
                double zy = 162.0 - phase * 42.0;
                double zAlpha = Math.Sin(phase * Math.PI) * alpha;
                double fontSize = 11.0 + i * 3.0;

                dc.PushOpacity(Clamp(zAlpha, 0.0, 1.0));
                FormattedText ft = CreateFormattedText(i == 2 ? "Z" : "z", SleepTypeface, fontSize, p.BubbleBorder);
                dc.DrawText(ft, new Point(zx, zy));
                dc.Pop();
            }
        }

        private void DrawPrivacyBadge(DrawingContext dc, ThemePalette p)
        {
            Rect badge = new Rect(314.0, 128.0, 68.0, 22.0);
            dc.DrawRoundedRectangle(
                new SolidColorBrush(p.BubblePrivacyBg),
                CreatePen(p.BubblePrivacyBorder, 1.6),
                badge, 11.0, 11.0);

            FormattedText ft = CreateFormattedText("隐私中", BubbleTypeface, 10.5, p.BubbleText);
            dc.DrawText(ft, new Point(badge.X + (badge.Width - ft.Width) / 2.0, badge.Y + (badge.Height - ft.Height) / 2.0));
        }

        private void DrawBubbles(DrawingContext dc, ThemePalette p)
        {
            IList<BubbleItem> items = _bubbles.Items;
            for (int i = 0; i < items.Count; i++)
            {
                BubbleItem b = items[i];
                double progress = b.Age / b.Lifetime;

                double opacity = 1.0;
                if (b.Age < 0.08)
                    opacity = b.Age / 0.08;
                else if (progress > 0.68)
                    opacity = 1.0 - (progress - 0.68) / 0.32;
                opacity = Clamp(opacity, 0.0, 1.0);

                double scale = 1.0;
                if (b.PopTimer > 0.0)
                {
                    double pt = b.PopTimer / 0.20;
                    scale = 1.0 + Math.Sin(pt * Math.PI) * 0.14;
                }

                Color bg = p.BubbleBg;
                Color border = p.BubbleBorder;
                if (b.Kind == BubbleKind.Mouse)
                {
                    bg = p.BubbleMouseBg;
                    border = p.BubbleMouseBorder;
                }
                else if (b.Kind == BubbleKind.Shift)
                {
                    bg = p.BubbleShiftBg;
                    border = p.BubbleShiftBorder;
                }
                else if (b.Kind == BubbleKind.Privacy || b.Kind == BubbleKind.MaskedInput)
                {
                    bg = p.BubblePrivacyBg;
                    border = p.BubblePrivacyBorder;
                }
                else if (b.Kind == BubbleKind.Interact)
                {
                    bg = p.BubbleInteractBg;
                    border = p.BubbleInteractBorder;
                }

                string text = b.DisplayText;
                double fontSize = (b.Kind == BubbleKind.Shift) ? 13.0 : 12.5;
                FormattedText ft = CreateFormattedText(text, BubbleTypeface, fontSize, p.BubbleText);

                double iconSpace = (b.Kind == BubbleKind.Mouse || b.Kind == BubbleKind.Interact) ? 16.0 : 0.0;
                double padX = 12.0;
                double padY = 5.5;
                double bw = Math.Max(38.0, ft.Width + padX * 2.0 + iconSpace);
                double bh = ft.Height + padY * 2.0;

                double cx = 202.0 + b.AnchorOffsetX;
                if (cx - bw / 2.0 < 10.0) cx = 10.0 + bw / 2.0;
                if (cx + bw / 2.0 > LogicalWidth - 10.0) cx = LogicalWidth - 10.0 - bw / 2.0;
                double cy = b.CurrentY;

                dc.PushOpacity(opacity);
                dc.PushTransform(new ScaleTransform(scale, scale, cx, cy));

                Rect rect = new Rect(cx - bw / 2.0, cy - bh / 2.0, bw, bh);

                Rect shadowRect = new Rect(rect.X + 1.5, rect.Y + 2.5, rect.Width, rect.Height);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(42, 0, 0, 0)), null, shadowRect, 13.0, 13.0);

                dc.DrawRoundedRectangle(new SolidColorBrush(bg), CreatePen(border, 2.0), rect, 13.0, 13.0);

                if (i == items.Count - 1)
                {
                    PathGeometry tail = new PathGeometry();
                    double tx = Clamp(202.0, rect.X + 14.0, rect.Right - 14.0);
                    PathFigure tf = new PathFigure(new Point(tx - 5.0, rect.Bottom - 1.2), new PathSegment[]
                    {
                        new LineSegment(new Point(tx, rect.Bottom + 6.5), true),
                        new LineSegment(new Point(tx + 5.0, rect.Bottom - 1.2), true)
                    }, false);
                    tail.Figures.Add(tf);
                    dc.DrawGeometry(new SolidColorBrush(bg), CreatePen(border, 2.0), tail);
                    dc.DrawLine(CreatePen(bg, 2.4), new Point(tx - 3.6, rect.Bottom - 1.0), new Point(tx + 3.6, rect.Bottom - 1.0));
                }

                double contentWidth = ft.Width + iconSpace;
                double contentStartX = rect.X + (bw - contentWidth) / 2.0;
                double textX = contentStartX;
                if (b.Kind == BubbleKind.Mouse)
                {
                    DrawMiniMouseIcon(dc, contentStartX + 5.0, cy, border);
                    textX += iconSpace;
                }
                else if (b.Kind == BubbleKind.Interact)
                {
                    DrawHeartShape(dc, contentStartX + 5.5, cy + 0.5, 5.2, border);
                    textX += iconSpace;
                }

                dc.DrawText(ft, new Point(textX, rect.Y + (bh - ft.Height) / 2.0 - 0.5));

                dc.Pop();
                dc.Pop();
            }
        }

        private void DrawParticles(DrawingContext dc)
        {
            for (int i = 0; i < _particles.Count; i++)
            {
                FloatingParticle pt = _particles[i];
                double t = pt.Age / pt.Lifetime;
                double alpha = (t < 0.16) ? (t / 0.16) : (1.0 - (t - 0.16) / 0.84);
                alpha = Clamp(alpha, 0.0, 1.0);
                double scale = (t < 0.20) ? (0.55 + (t / 0.20) * 0.55) : (1.10 - (t - 0.20) * 0.22);

                dc.PushOpacity(alpha);
                if (pt.Kind == ParticleKind.Heart)
                {
                    DrawHeartShape(dc, pt.X, pt.Y, pt.Size * scale, pt.Color);
                }
                else if (pt.Kind == ParticleKind.Sparkle)
                {
                    DrawFourPointStar(dc, new Point(pt.X, pt.Y), pt.Size * scale, pt.Color);
                }
                else if (pt.Kind == ParticleKind.Note)
                {
                    FormattedText ft = CreateFormattedText("♪", BubbleTypeface, pt.Size * scale, pt.Color);
                    dc.DrawText(ft, new Point(pt.X - ft.Width * 0.5, pt.Y - ft.Height * 0.5));
                }
                else if (pt.Kind == ParticleKind.Ring)
                {
                    double r = 4.0 + t * pt.Size;
                    dc.DrawEllipse(null, CreatePen(pt.Color, Math.Max(0.8, 2.6 * (1.0 - t))), new Point(pt.X, pt.Y), r, r);
                }
                dc.Pop();
            }
        }

        private void DrawHeartShape(DrawingContext dc, double cx, double cy, double r, Color color)
        {
            if (r <= 0.5) return;
            PathGeometry geo = new PathGeometry();
            PathFigure fig = new PathFigure(new Point(cx, cy + r * 0.85), new PathSegment[]
            {
                new BezierSegment(
                    new Point(cx - r * 1.25, cy + r * 0.10),
                    new Point(cx - r * 1.05, cy - r * 0.92),
                    new Point(cx, cy - r * 0.26),
                    true),
                new BezierSegment(
                    new Point(cx + r * 1.05, cy - r * 0.92),
                    new Point(cx + r * 1.25, cy + r * 0.10),
                    new Point(cx, cy + r * 0.85),
                    true)
            }, true);
            geo.Figures.Add(fig);
            dc.DrawGeometry(new SolidColorBrush(color), CreatePen(Color.FromArgb(140, 255, 255, 255), 0.7), geo);
        }

        private void DrawMiniMouseIcon(DrawingContext dc, double cx, double cy, Color stroke)
        {
            Pen pen = CreatePen(stroke, 1.4);
            dc.DrawRoundedRectangle(null, pen, new Rect(cx - 4.5, cy - 6.0, 9.0, 12.0), 4.2, 4.2);
            dc.DrawLine(pen, new Point(cx, cy - 5.5), new Point(cx, cy - 1.0));
        }

        private void DrawFourPointStar(DrawingContext dc, Point c, double r, Color color)
        {
            if (r <= 0.4) return;
            double inner = r * 0.32;
            PathGeometry star = new PathGeometry();
            PathFigure sf = new PathFigure(new Point(c.X, c.Y - r), new PathSegment[]
            {
                new LineSegment(new Point(c.X + inner, c.Y - inner), true),
                new LineSegment(new Point(c.X + r, c.Y), true),
                new LineSegment(new Point(c.X + inner, c.Y + inner), true),
                new LineSegment(new Point(c.X, c.Y + r), true),
                new LineSegment(new Point(c.X - inner, c.Y + inner), true),
                new LineSegment(new Point(c.X - r, c.Y), true),
                new LineSegment(new Point(c.X - inner, c.Y - inner), true)
            }, true);
            star.Figures.Add(sf);
            dc.DrawGeometry(new SolidColorBrush(color), null, star);
        }

        private static void DrawArcCurve(DrawingContext dc, Pen pen, double x1, double y1, double cx, double cy, double x2, double y2)
        {
            PathGeometry geo = new PathGeometry();
            PathFigure fig = new PathFigure(new Point(x1, y1), new PathSegment[]
            {
                new QuadraticBezierSegment(new Point(cx, cy), new Point(x2, y2), true)
            }, false);
            geo.Figures.Add(fig);
            dc.DrawGeometry(null, pen, geo);
        }

        private static Pen CreatePen(Color color, double thickness)
        {
            Pen pen = new Pen(new SolidColorBrush(color), thickness);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.LineJoin = PenLineJoin.Round;
            return pen;
        }

        private FormattedText CreateFormattedText(string text, Typeface typeface, double fontSize, Color color)
        {
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if (pixelsPerDip <= 0.0) pixelsPerDip = 1.0;
            return new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                new SolidColorBrush(color),
                pixelsPerDip);
        }

        private static double Lerp(double a, double b, double t)
        {
            return a + (b - a) * t;
        }

        private static double Clamp(double v, double min, double max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static double SmoothStep(double edge0, double edge1, double x)
        {
            double t = Clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }
    }
}
