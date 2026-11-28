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

    public enum WidgetToolbarAction
    {
        None = 0,
        NextCat = 1,
        ToggleSound = 2,
        TogglePrivacy = 3,
        ToggleLock = 4,
        OpenSettings = 5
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
        public const double PeekLogicalWidth = 76.0;
        public const double PeekLogicalHeight = 132.0;

        // Hover Mini-Toolbar geometry (tucked cleanly along bottom desk bevel)
        private const double TbX = 123.0;
        private const double TbY = 315.0;
        private const double TbW = 164.0;
        private const double TbH = 26.0;
        private const double TbBtnStep = 31.0;
        private const double TbBtnStartX = 143.0;

        private readonly BubbleManager _bubbles = new BubbleManager();
        private readonly FullKeyboardModel _keyboard = new FullKeyboardModel();
        private readonly Random _rng = new Random();
        private readonly Dictionary<uint, SolidColorBrush> _brushCache = new Dictionary<uint, SolidColorBrush>(128);
        private readonly Dictionary<ulong, Pen> _penCache = new Dictionary<ulong, Pen>(128);

        private DrawingGroup _cachedStaticDeskKb;
        private CatVariant _cachedKbVariant;
        private KeyboardThemeKind _cachedKbTheme;
        private bool _cachedCompactLegends;
        private double _cachedKbDpi;

        private static readonly PathGeometry DeskTopGeometry = CreateDeskTopGeometry();
        private static readonly PathGeometry DeskBevelGeometry = CreateDeskBevelGeometry();

        private CatVariant _activeVariant = CatVariant.White;
        private CatVariant _fromVariant = CatVariant.White;
        private CatVariant _toVariant = CatVariant.White;
        private bool _isHandoverActive;
        private double _handoverTimer;
        private bool _handoverBubbleShown;
        private const double HandoverDuration = 2.2;

        // Time & idle micro-animations
        private double _elapsed;
        private double _breathPhase;
        private double _idleSeconds;
        private bool _isSleeping;
        public bool IsSleeping { get { return _isSleeping; } }
        private double _sleepBlend;
        private double _wakeBounce;
        private double _wakeStrength;

        // Blinking & ear twitch (spring-driven)
        private double _blinkCountdown = 2.6;
        private double _blinkProgress;
        private double _earTwitchCountdown = 4.0;
        private double _leftEarAngle;
        private double _leftEarVel;
        private double _rightEarAngle;
        private double _rightEarVel;

        // Typing excitement & rhythm
        private readonly Queue<double> _recentPressTimes = new Queue<double>();
        private double _excitement;
        private double _focusBlend;
        private double _typingSway;
        private double _deskJolt;

        // Second-order body & head springs
        private double _headBounceY;
        private double _headBounceVel;
        private double _headTiltSpring;
        private double _headTiltVel;
        private double _bodySquash;
        private double _bodySquashVel;

        // Tail, drowsy/yawn transition, and idle curiosity micro-actions
        private double _tailPhase;
        private double _drowsyBlend;
        private double _yawnTimer;
        private const double YawnDuration = 1.9;
        private bool _hasYawnedThisIdle;
        private double _idleActionCooldown = 5.0;
        private double _idleLookTimer;
        private double _idleLookDir;
        private double _blepTimer;
        private double _staggerEarTimer;
        private int _staggerEarSide;

        // Paw states with smooth 2D pursuit & arc strike on full keyboard
        private double _leftPawDown;
        private double _leftPawHoldTimer;
        private double _leftTargetNormX = 0.24;
        private double _leftTargetNormY = 0.50;
        private double _leftCurrNormX = 0.24;
        private double _leftCurrNormY = 0.50;
        private double _leftImpact;
        private bool _leftHeavyTap;
        private double _leftSparkTimer;

        private double _rightPawDown;
        private double _rightPawHoldTimer;
        private double _rightTargetNormX = 0.72;
        private double _rightTargetNormY = 0.50;
        private double _rightCurrNormX = 0.72;
        private double _rightCurrNormY = 0.50;
        private double _rightImpact;
        private bool _rightHeavyTap;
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
        private readonly List<FloatingParticle> _particles = new List<FloatingParticle>(24);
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

        // HUD & Hover Toolbar state
        private double _widgetHoverBlend;
        private double _toolbarBlend;
        private double _statsPillBlend;
        private WidgetToolbarAction _hoveredToolbarAction = WidgetToolbarAction.None;

        // Edge-docked peeking state
        private EdgeDockSide _dockSide = EdgeDockSide.None;
        private double _peekHoverBlend;
        private bool _isPeekHovered;
        private double _peekPullOffset;
        private double _popOutBounce;

        public event Action<CatSoundEffect> SoundRequested;
        public event Action<CatVariant> MeowRequested;
        public event Action PetInteractionOccurred;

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
        public KeyboardThemeKind KeyboardTheme { get; set; }
        public Func<CatVariant, CatOutfit> OutfitForVariant { get; set; }
        public bool IsDayAmbient { get; set; }
        public StatsOverlayMode StatsOverlayMode { get; set; }
        public int TodayKeystrokes { get; set; }
        public int CurrentWpm { get; set; }
        public bool IsSoundEnabled { get; set; }
        public bool IsLockedClickThrough { get; set; }
        public bool IsAltTempUnlockActive { get; set; }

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
            _leftHeavyTap = false;
            _leftPawDown = Math.Max(_leftPawDown, 0.35);
            _leftPawHoldTimer = 0.10;
            _leftImpact = Math.Max(_leftImpact, 0.55);
            _headBounceVel += 20.0;
            _bodySquashVel += 0.20;
        }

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

        private static readonly Typeface HudTypeface = new Typeface(
            new FontFamily("Segoe UI, Microsoft YaHei UI"),
            FontStyles.Normal,
            FontWeights.SemiBold,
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
            IsDayAmbient = true;
            IsSoundEnabled = true;
        }

        public CatVariant CurrentVariant
        {
            get { return _isHandoverActive ? _toVariant : _activeVariant; }
        }

        public bool CanThrottleFrameRate
        {
            get
            {
                if (_dockSide != EdgeDockSide.None)
                {
                    return !_isPeekHovered &&
                        _peekHoverBlend < 0.01 &&
                        _peekPullOffset < 0.1 &&
                        _blinkProgress <= 0.0 &&
                        Math.Abs(_leftEarAngle) < 0.5 &&
                        Math.Abs(_rightEarAngle) < 0.5;
                }

                return _isSleeping &&
                    _sleepBlend > 0.985 &&
                    !_isHandoverActive &&
                    _particles.Count == 0 &&
                    _bubbles.Items.Count == 0 &&
                    _leftPawDown < 0.01 &&
                    _rightPawDown < 0.01 &&
                    _mouseModeBlend < 0.01 &&
                    (_toolbarBlend < 0.01 || _toolbarBlend > 0.99) &&
                    _wakeBounce <= 0.0 &&
                    _petIntensity < 0.01 &&
                    !_keyboard.HasActiveGlow &&
                    _mouseLeftGlow < 0.01 &&
                    _mouseRightGlow < 0.01 &&
                    _mouseWheelGlow < 0.01 &&
                    _mouseSideGlow < 0.01 &&
                    _bellAngle > -0.5 && _bellAngle < 0.5 &&
                    _bellVelocity > -1.0 && _bellVelocity < 1.0 &&
                    _noseBoopTimer <= 0.0 &&
                    _highFiveLeftTimer <= 0.0 &&
                    _highFiveRightTimer <= 0.0 &&
                    _yawnTimer <= 0.0 &&
                    _deskJolt < 0.01 &&
                    _drowsyBlend < 0.01 &&
                    _blepTimer <= 0.0 &&
                    _idleLookTimer <= 0.0 &&
                    Math.Abs(_headBounceY) < 0.15 &&
                    Math.Abs(_headBounceVel) < 0.8 &&
                    Math.Abs(_bodySquash) < 0.005 &&
                    Math.Abs(_bodySquashVel) < 0.05 &&
                    Math.Abs(_leftEarAngle) < 0.6 &&
                    Math.Abs(_leftEarVel) < 1.5 &&
                    Math.Abs(_rightEarAngle) < 0.6 &&
                    Math.Abs(_rightEarVel) < 1.5 &&
                    _leftImpact < 0.01 &&
                    _rightImpact < 0.01;
            }
        }

        public EdgeDockSide DockSide
        {
            get { return _dockSide; }
            set
            {
                if (_dockSide == value) return;
                _dockSide = value;
                _peekHoverBlend = 0.0;
                _isPeekHovered = false;
                _peekPullOffset = 0.0;
                if (value == EdgeDockSide.None)
                {
                    Width = LogicalWidth;
                    Height = LogicalHeight;
                }
                else
                {
                    Width = PeekLogicalWidth;
                    Height = PeekLogicalHeight;
                    _isSleeping = false;
                    _sleepBlend = 0.0;
                    _idleSeconds = 0.0;
                    _heldKeys.Clear();
                    foreach (KeyCapSpec key in _keyboard.Keys)
                    {
                        key.IsHeld = false;
                        key.Glow = 0;
                    }
                    _bubbles.ClearInputBubbles();
                }
                InvalidateVisual();
            }
        }

        public double PeekPullOffset
        {
            get { return _peekPullOffset; }
            set { _peekPullOffset = Clamp(value, 0.0, 14.0); }
        }

        public void UpdatePeekHover(Point localPt, bool insidePeek)
        {
            _isPeekHovered = insidePeek;
            if (insidePeek)
            {
                double anchorX = 12.0 + _peekHoverBlend * 11.0 + Clamp(_peekPullOffset, 0.0, 14.0);
                double anchorY = 66.0;
                double dx = localPt.X - anchorX;
                double dy = localPt.Y - anchorY;
                // Map screen cursor into head-local coordinates (head is rotated ~86 deg clockwise on left edge)
                double headDx = dy;
                double headDy = (_dockSide == EdgeDockSide.Right) ? -(PeekLogicalWidth - localPt.X - anchorX) : -dx;
                _cursorGazeX = Clamp(headDx / 40.0, -1.0, 1.0);
                _cursorGazeY = Clamp(headDy / 40.0, -1.0, 1.0);
                _cursorNearBlend = 1.0;
            }
        }

        public void TriggerPopOutBounce()
        {
            WakeUp();
            _popOutBounce = 1.0;
            _wakeStrength = 0.85;
            _wakeBounce = 1.0;
            _headBounceVel = -70.0;
            _bodySquashVel = -0.85;
            _leftEarVel = -110.0;
            _rightEarVel = 110.0;
            SpawnParticle(ParticleKind.Heart, 184.0, 134.0, -18.0, -34.0, 1.05, 7.2, Color.FromRgb(255, 118, 158));
            SpawnParticle(ParticleKind.Sparkle, 224.0, 130.0, 18.0, -34.0, 0.95, 5.6, Color.FromRgb(255, 214, 102));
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

        public void TriggerRestReminder(int minutes)
        {
            WakeUp();
            _wakeStrength = 0.75;
            _wakeBounce = 1.0;
            string text = string.Format("☕ 已连续活跃 {0} 分钟，伸个懒腰休息一下吧~", minutes);
            _bubbles.Push(text, BubbleKind.Reminder, false);
            SpawnParticle(ParticleKind.Heart, 184.0, 134.0, -18.0, -34.0, 1.3, 7.2, Color.FromRgb(204, 120, 92));
            SpawnParticle(ParticleKind.Sparkle, 222.0, 130.0, 16.0, -36.0, 1.2, 6.0, Color.FromRgb(232, 165, 90));
            RaiseSound(CatSoundEffect.RestChime);
        }

        public void ClearInputBubbles()
        {
            _bubbles.ClearInputBubbles();
        }

        public WidgetToolbarAction HitTestToolbar(Point localPt)
        {
            if (_toolbarBlend < 0.25) return WidgetToolbarAction.None;
            if (localPt.X < TbX || localPt.X > TbX + TbW || localPt.Y < TbY - 2.0 || localPt.Y > TbY + TbH + 2.0)
            {
                return WidgetToolbarAction.None;
            }

            for (int i = 0; i < 5; i++)
            {
                double cx = TbBtnStartX + i * TbBtnStep;
                if (Math.Abs(localPt.X - cx) <= 14.0)
                {
                    return (WidgetToolbarAction)(i + 1);
                }
            }
            return WidgetToolbarAction.None;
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

            bool isHeavy = (vk == 0x0D || vk == 0x20);
            if (side == PawSide.Left)
            {
                _leftTargetNormX = Clamp(keyNormX, 0.04, 0.52);
                _leftTargetNormY = Clamp(keyNormY, 0.08, 0.94);
                _leftHeavyTap = isHeavy;
                _leftPawDown = Math.Max(_leftPawDown, 0.35);
                _leftPawHoldTimer = isHeavy ? 0.13 : 0.10;
                if (!isRepeat)
                {
                    _leftImpact = isHeavy ? 1.0 : 0.65;
                    _leftSparkTimer = 0.14;
                }
            }
            else
            {
                _mouseActivityTimer = 0.0;
                _rightTargetNormX = Clamp(keyNormX, 0.48, 0.96);
                _rightTargetNormY = Clamp(keyNormY, 0.08, 0.94);
                _rightHeavyTap = isHeavy;
                _rightPawDown = Math.Max(_rightPawDown, 0.35);
                _rightPawHoldTimer = isHeavy ? 0.13 : 0.10;
                if (!isRepeat)
                {
                    _rightImpact = isHeavy ? 1.0 : 0.65;
                    _rightSparkTimer = 0.14;
                }
            }

            if (!isRepeat)
            {
                _headBounceVel += isHeavy ? 52.0 : 24.0;
                _bodySquashVel += isHeavy ? 0.62 : 0.24;
                _typingSway = (side == PawSide.Left) ? -1.0 : 1.0;
                if (isHeavy)
                {
                    _deskJolt = Math.Max(_deskJolt, (vk == 0x0D) ? 1.0 : 0.65);
                    _leftEarVel -= 42.0;
                    _rightEarVel += 42.0;
                }
            }
        }

        public void OnKeyUp(int vk)
        {
            _heldKeys.Remove(vk);
            _keyboard.OnKeyUp(vk);
        }

        public void OnMouseMove(double normX, double normY)
        {
            double tx = Clamp((normX - 0.5) * 2.0, -1.0, 1.0);
            double ty = Clamp((normY - 0.5) * 2.0, -1.0, 1.0);
            double threshold = _isSleeping ? 0.045 : 0.015;
            if (Math.Abs(tx - _mouseTargetX) > threshold || Math.Abs(ty - _mouseTargetY) > threshold)
            {
                _mouseTargetX = tx;
                _mouseTargetY = ty;
                WakeUp();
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
            _headBounceVel += 16.0;
            _bodySquashVel += 0.16;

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
                if (_sleepBlend > 0.15)
                {
                    _wakeStrength = Clamp(_sleepBlend, 0.25, 1.0);
                    _wakeBounce = 1.0;
                    _headBounceVel = -52.0 * _wakeStrength;
                    _bodySquashVel = -0.68 * _wakeStrength;
                    _leftEarVel = -90.0 * _wakeStrength;
                    _rightEarVel = 90.0 * _wakeStrength;
                    _blinkProgress = 0.0;
                    if (_blinkCountdown < 1.2) _blinkCountdown = 1.2;
                }
            }
            _idleSeconds = 0.0;
            _drowsyBlend = 0.0;
            _yawnTimer = 0.0;
            _hasYawnedThisIdle = false;
            _idleLookTimer = 0.0;
            _blepTimer = 0.0;
        }

        public bool IsPointOnCatInteractiveArea(Point localPt)
        {
            return HitTestCatZone(localPt) != CatHoverZone.None || HitTestToolbar(localPt) != WidgetToolbarAction.None;
        }

        public void UpdateCursorPosition(Point localPt, bool allowInteractBubbles)
        {
            _allowInteractBubbles = allowInteractBubbles;
            _prevLocalCursor = _hasLocalCursor ? _localCursor : localPt;
            _hasPrevLocalCursor = _hasLocalCursor;
            _localCursor = localPt;
            _hasLocalCursor = true;

            _hoveredToolbarAction = HitTestToolbar(localPt);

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

            CatHoverZone zone = (_hoveredToolbarAction != WidgetToolbarAction.None)
                ? CatHoverZone.None
                : HitTestCatZone(localPt);
            if (_isSleeping && moveDist < 1.2)
            {
                _hoverZone = CatHoverZone.None;
                return;
            }
            bool zoneChanged = (zone != _hoverZone);
            _hoverZone = zone;

            if (zone != CatHoverZone.None)
            {
                if (zoneChanged || moveDist > 1.2) WakeUp();
                if (zone != CatHoverZone.AmbientBadge)
                {
                    _mouseActivityTimer = Math.Min(_mouseActivityTimer, 0.08);
                }
            }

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
                            RaisePetInteraction();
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
                            RaisePetInteraction();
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
                            RaisePetInteraction();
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
            RaisePetInteraction();

            switch (zone)
            {
                case CatHoverZone.Nose:
                    _noseBoopTimer = 1.0;
                    _blepTimer = 0.75;
                    _wakeBounce = 0.85;
                    _headBounceVel = -45.0;
                    _bodySquashVel = 0.55;
                    _leftEarVel = -160.0;
                    _rightEarVel = 160.0;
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
                    EmitInteractBubble(IsDayAmbient ? "☀ 阳光暖洋洋~" : "☾ 月色真美~");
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

            double bdx = x - 62.0;
            double bdy = y - 144.0;
            if (bdx * bdx + bdy * bdy <= 24.0 * 24.0)
            {
                return CatHoverZone.AmbientBadge;
            }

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

            double ndx = x - 202.0;
            double ndy = y - 183.0;
            if (ndx * ndx + ndy * ndy <= 14.5 * 14.5)
            {
                return CatHoverZone.Nose;
            }

            if (x >= 178.0 && x <= 226.0 && y >= 206.0 && y <= 236.0)
            {
                return CatHoverZone.CollarBell;
            }

            if (x >= 168.0 && x <= 236.0 && y >= 126.0 && y <= 172.0)
            {
                return CatHoverZone.Head;
            }

            if (x >= 132.0 && x <= 172.0 && y >= 106.0 && y <= 156.0)
            {
                return CatHoverZone.LeftEar;
            }
            if (x >= 232.0 && x <= 272.0 && y >= 106.0 && y <= 156.0)
            {
                return CatHoverZone.RightEar;
            }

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
            if (handler != null) handler(effect);
        }

        private void RaiseMeowSound()
        {
            Action<CatVariant> handler = MeowRequested;
            if (handler != null)
            {
                handler(_activeVariant);
            }
            else
            {
                RaiseSound(CatCatalog.IsDarkMood(_activeVariant) ? CatSoundEffect.MeowBlue : CatSoundEffect.MeowSiamese);
            }
        }

        private void RaisePetInteraction()
        {
            Action handler = PetInteractionOccurred;
            if (handler != null) handler();
        }

        private void SpawnParticle(ParticleKind kind, double x, double y, double vx, double vy, double lifetime, double size, Color color)
        {
            if (_particles.Count >= 22)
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
            string[] lines;
            switch (_activeVariant)
            {
                case CatVariant.Black:
                    lines = new string[] { "咕噜咕噜~", "蓝胖贴贴~", "摸头好舒服~", "呼噜噜~" };
                    break;
                case CatVariant.Orange:
                    lines = new string[] { "大橘开心~", "摸头换小鱼干!", "咕噜咕噜~", "暖呼呼的~" };
                    break;
                case CatVariant.Tuxedo:
                    lines = new string[] { "本喵很满意!", "呼噜噜~", "绅士贴贴~", "再摸两下~" };
                    break;
                case CatVariant.Calico:
                    lines = new string[] { "三花撒娇~", "好温柔喵~", "贴贴贴贴~", "呼噜呼噜~" };
                    break;
                default:
                    lines = new string[] { "呼噜呼噜~", "好舒服喵~", "再摸摸头~", "挖煤工开心~" };
                    break;
            }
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
            string[] lines;
            if (_activeVariant == CatVariant.Black || _activeVariant == CatVariant.Orange)
                lines = new string[] { "别捏我发腮啦~", "脸蛋软软的~", "贴贴~" };
            else
                lines = new string[] { "脸颊暖暖的~", "蹭蹭你的手~", "喵呜~" };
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

            if (_popOutBounce > 0.0)
            {
                _popOutBounce = Math.Max(0.0, _popOutBounce - dt * 2.4);
            }

            if (_dockSide != EdgeDockSide.None)
            {
                _idleSeconds = 0.0;
                _isSleeping = false;
                _sleepBlend = 0.0;
                _drowsyBlend = 0.0;
                _yawnTimer = 0.0;
                _blepTimer = 0.0;
                _idleLookTimer = 0.0;
                _breathPhase += dt * 1.9;
                if (_breathPhase > Math.PI * 2000.0) _breathPhase -= Math.PI * 2000.0;

                double hoverTarget = _isPeekHovered ? 1.0 : 0.0;
                _peekHoverBlend = Damp(_peekHoverBlend, hoverTarget, 12.0, dt);
                if (!_isPeekHovered)
                {
                    _cursorNearBlend = Damp(_cursorNearBlend, 0.35, 6.0, dt);
                    _cursorGazeX = Damp(_cursorGazeX, 0.0, 6.0, dt);
                    _cursorGazeY = Damp(_cursorGazeY, -0.35, 6.0, dt);
                }

                if (_blinkProgress > 0.0)
                {
                    _blinkProgress -= dt * 4.5;
                    if (_blinkProgress < 0.0) _blinkProgress = 0.0;
                }
                else
                {
                    _blinkCountdown -= dt;
                    if (_blinkCountdown <= 0.0)
                    {
                        _blinkProgress = 1.0;
                        _blinkCountdown = 2.4 + _rng.NextDouble() * 4.0;
                    }
                }

                _earTwitchCountdown -= dt;
                if (_earTwitchCountdown <= 0.0)
                {
                    if (_rng.NextDouble() < 0.5) _leftEarVel -= 140.0;
                    else _rightEarVel += 140.0;
                    _earTwitchCountdown = 2.8 + _rng.NextDouble() * 4.8;
                }
                StepSpring(ref _leftEarAngle, ref _leftEarVel, 0.0, 180.0, 14.0, dt);
                StepSpring(ref _rightEarAngle, ref _rightEarVel, 0.0, 180.0, 14.0, dt);

                InvalidateVisual();
                return;
            }

            _idleSeconds += dt;

            if (_idleSeconds > 25.0 && !_isHandoverActive)
            {
                _isSleeping = true;
            }
            double sleepTarget = _isSleeping ? 1.0 : 0.0;
            double sleepRate = _isSleeping ? 1.8 : 3.2;
            _sleepBlend = Damp(_sleepBlend, sleepTarget, sleepRate, dt);

            if (!_isSleeping && !_isHandoverActive && _idleSeconds > 17.0)
            {
                _drowsyBlend = SmoothStep(17.0, 24.5, _idleSeconds);
                if (_idleSeconds >= 19.5 && !_hasYawnedThisIdle)
                {
                    _hasYawnedThisIdle = true;
                    _yawnTimer = YawnDuration;
                    _bodySquashVel -= 0.45;
                    _headBounceVel -= 26.0;
                }
            }
            else if (_isSleeping)
            {
                _drowsyBlend = Damp(_drowsyBlend, 0.0, 6.0, dt);
            }
            else
            {
                _drowsyBlend = Damp(_drowsyBlend, 0.0, 10.0, dt);
            }
            if (_yawnTimer > 0.0) _yawnTimer = Math.Max(0.0, _yawnTimer - dt);

            double breathRate = 1.9 - _drowsyBlend * 0.35 - _sleepBlend * 0.75 + _excitement * 0.45;
            _breathPhase += dt * breathRate;
            if (_breathPhase > Math.PI * 2000.0)
            {
                _breathPhase -= Math.PI * 2000.0;
            }

            if (_wakeBounce > 0.0)
            {
                _wakeBounce = Math.Max(0.0, _wakeBounce - dt * 1.8);
                if (_wakeBounce <= 0.0)
                {
                    _wakeStrength = 0.0;
                }
            }

            if (_isHandoverActive)
            {
                _handoverTimer += dt;
                if (_handoverTimer >= 1.45 && !_handoverBubbleShown)
                {
                    _handoverBubbleShown = true;
                    string icon = CatCatalog.IsDarkMood(_toVariant) ? "☾ " : "☀ ";
                    string msg = icon + CatCatalog.GetShortName(_toVariant) + "接班啦!";
                    _bubbles.Push(msg, BubbleKind.Shift, false);
                    RaiseSound(CatCatalog.IsDarkMood(_toVariant) ? CatSoundEffect.ShiftNight : CatSoundEffect.ShiftDay);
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
            _excitement = Damp(_excitement, targetExcite, 5.0, dt);

            double focusTarget = _recentPressTimes.Count >= 4
                ? Clamp((_recentPressTimes.Count - 3.0) / 5.0, 0.0, 1.0)
                : 0.0;
            _focusBlend = Damp(_focusBlend, focusTarget, 4.5, dt);

            // Idle curiosity micro-actions (look around, staggered ear twitch, brief blep)
            if (!_isSleeping && !_isHandoverActive && _idleSeconds > 3.0 && _idleSeconds < 16.5 &&
                _mouseActivityTimer <= 0.0 && _hoverZone == CatHoverZone.None)
            {
                _idleActionCooldown -= dt;
                if (_idleActionCooldown <= 0.0)
                {
                    double roll = _rng.NextDouble();
                    if (roll < 0.48)
                    {
                        _idleLookTimer = 1.8;
                        _idleLookDir = (_rng.NextDouble() < 0.5) ? -1.0 : 1.0;
                        if (_idleLookDir < 0.0) _leftEarVel -= 95.0;
                        else _rightEarVel += 95.0;
                    }
                    else if (roll < 0.78)
                    {
                        _leftEarVel -= 140.0;
                        _staggerEarTimer = 0.14;
                        _staggerEarSide = 1;
                    }
                    else
                    {
                        _blepTimer = 1.6;
                        _idleLookTimer = 1.4;
                        _idleLookDir = (_rng.NextDouble() < 0.5) ? -0.6 : 0.6;
                    }
                    _idleActionCooldown = 4.2 + _rng.NextDouble() * 4.5;
                }
            }
            if (_idleLookTimer > 0.0) _idleLookTimer = Math.Max(0.0, _idleLookTimer - dt);
            if (_blepTimer > 0.0) _blepTimer = Math.Max(0.0, _blepTimer - dt);
            if (_staggerEarTimer > 0.0)
            {
                _staggerEarTimer -= dt;
                if (_staggerEarTimer <= 0.0)
                {
                    if (_staggerEarSide > 0) _rightEarVel += 140.0;
                    else _leftEarVel -= 140.0;
                }
            }

            if (_blinkProgress > 0.0)
            {
                _blinkProgress -= dt * (_idleSeconds > 8.0 ? 2.4 : 5.0);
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

            if (!_isSleeping)
            {
                _earTwitchCountdown -= dt;
                if (_earTwitchCountdown <= 0.0)
                {
                    if (_rng.NextDouble() < 0.5) _leftEarVel -= 145.0;
                    else _rightEarVel += 145.0;
                    _earTwitchCountdown = 3.0 + _rng.NextDouble() * 5.0;
                }
            }
            StepSpring(ref _leftEarAngle, ref _leftEarVel, 0.0, 180.0, 13.0, dt);
            StepSpring(ref _rightEarAngle, ref _rightEarVel, 0.0, 180.0, 13.0, dt);

            double tailSpeed = 1.7 + _excitement * 4.2 + _petIntensity * 2.4 - _drowsyBlend * 0.7 - _sleepBlend * 1.1;
            _tailPhase += dt * Math.Max(0.5, tailSpeed);
            if (_tailPhase > Math.PI * 2000.0) _tailPhase -= Math.PI * 2000.0;

            _typingSway = Damp(_typingSway, 0.0, 11.0, dt);
            _deskJolt = Math.Max(0.0, _deskJolt - dt * 11.0);
            _leftImpact = Math.Max(0.0, _leftImpact - dt * 8.5);
            _rightImpact = Math.Max(0.0, _rightImpact - dt * 8.5);

            StepSpring(ref _headBounceY, ref _headBounceVel, 0.0, 220.0, 18.0, dt);
            _headBounceY = Clamp(_headBounceY, -9.0, 8.0);
            StepSpring(ref _bodySquash, ref _bodySquashVel, 0.0, 260.0, 20.0, dt);
            _bodySquash = Clamp(_bodySquash, -0.075, 0.085);

            _leftCurrNormX = Damp(_leftCurrNormX, _leftTargetNormX, 28.0, dt);
            _leftCurrNormY = Damp(_leftCurrNormY, _leftTargetNormY, 28.0, dt);
            _rightCurrNormX = Damp(_rightCurrNormX, _rightTargetNormX, 28.0, dt);
            _rightCurrNormY = Damp(_rightCurrNormY, _rightTargetNormY, 28.0, dt);

            if (_leftPawHoldTimer > 0.0)
            {
                _leftPawHoldTimer -= dt;
                _leftPawDown = Damp(_leftPawDown, 1.0, 38.0, dt);
            }
            else
            {
                _leftPawDown = Damp(_leftPawDown, 0.0, 14.5, dt);
            }
            if (_leftSparkTimer > 0.0) _leftSparkTimer = Math.Max(0.0, _leftSparkTimer - dt);

            if (_rightPawHoldTimer > 0.0)
            {
                _rightPawHoldTimer -= dt;
                _rightPawDown = Damp(_rightPawDown, 1.0, 38.0, dt);
            }
            else
            {
                _rightPawDown = Damp(_rightPawDown, 0.0, 14.5, dt);
            }
            if (_rightSparkTimer > 0.0) _rightSparkTimer = Math.Max(0.0, _rightSparkTimer - dt);

            if (_mouseLeftHeld || _mouseRightHeld || _mouseMiddleHeld)
                _mouseActivityTimer = Math.Max(_mouseActivityTimer, 0.8);
            else if (_mouseActivityTimer > 0.0)
                _mouseActivityTimer = Math.Max(0.0, _mouseActivityTimer - dt);

            double mouseModeTarget = (!_isSleeping && _mouseActivityTimer > 0.0) ? 1.0 : 0.0;
            _mouseModeBlend = Damp(_mouseModeBlend, mouseModeTarget, 12.0, dt);

            _mouseCurrX = Damp(_mouseCurrX, _mouseTargetX, 18.0, dt);
            _mouseCurrY = Damp(_mouseCurrY, _mouseTargetY, 18.0, dt);

            double clickTarget = (_mouseLeftHeld || _mouseRightHeld || _mouseMiddleHeld) ? 1.0 : 0.0;
            _mouseClickPress = Damp(_mouseClickPress, clickTarget, 16.0, dt);

            _keyboard.Update(dt);
            if (!_mouseLeftHeld && _mouseLeftGlow > 0.0) _mouseLeftGlow = Math.Max(0.0, _mouseLeftGlow - dt * 5.5);
            if (!_mouseRightHeld && _mouseRightGlow > 0.0) _mouseRightGlow = Math.Max(0.0, _mouseRightGlow - dt * 5.5);
            if (!_mouseMiddleHeld && _mouseWheelGlow > 0.0) _mouseWheelGlow = Math.Max(0.0, _mouseWheelGlow - dt * 5.0);
            if (_mouseSideGlow > 0.0) _mouseSideGlow = Math.Max(0.0, _mouseSideGlow - dt * 5.0);
            _mouseWheelNudge = Damp(_mouseWheelNudge, 0.0, 15.0, dt);

            _bubbles.Update(dt);
            UpdateInteractions(dt);

            double idleLookBlend = (_idleLookTimer > 0.0) ? Math.Sin(Clamp(_idleLookTimer / 1.8, 0.0, 1.0) * Math.PI) : 0.0;
            double yawnProgress = (_yawnTimer > 0.0) ? (1.0 - _yawnTimer / YawnDuration) : 0.0;
            double yawnFactor = (_yawnTimer > 0.0) ? Clamp(Math.Sin(yawnProgress * Math.PI) * 1.35, 0.0, 1.0) : 0.0;
            double cursorTilt = _cursorNearBlend * _cursorGazeX * 3.4
                + (_cheekSquishRight - _cheekSquishLeft) * 6.5
                + Math.Sin(_elapsed * 4.5) * _petIntensity * 2.8;
            double mouseTilt = -(_mouseCurrX * _mouseModeBlend * 2.6);
            double targetTilt = Math.Sin(_elapsed * 0.9) * (1.0 - _sleepBlend * 0.8)
                + _sleepBlend * 9.0
                + Lerp(mouseTilt, cursorTilt, _cursorNearBlend)
                + _typingSway * 2.4
                + _idleLookDir * 6.5 * idleLookBlend
                - 5.0 * yawnFactor;
            StepSpring(ref _headTiltSpring, ref _headTiltVel, targetTilt, 115.0, 13.0, dt);

            UpdateHudBlends(dt);
            InvalidateVisual();
        }

        private void UpdateHudBlends(double dt)
        {
            bool insideWidget = _hasLocalCursor &&
                _localCursor.X >= 8.0 && _localCursor.X <= LogicalWidth - 8.0 &&
                _localCursor.Y >= 96.0 && _localCursor.Y <= LogicalHeight + 4.0;

            bool nearDeskEdge = _hasLocalCursor &&
                _localCursor.X >= 36.0 && _localCursor.X <= LogicalWidth - 36.0 &&
                _localCursor.Y >= 256.0 && _localCursor.Y <= LogicalHeight + 6.0;

            double hoverTarget = insideWidget ? 1.0 : 0.0;
            _widgetHoverBlend += (hoverTarget - _widgetHoverBlend) * Math.Min(1.0, dt * 9.0);

            bool showToolbar = (nearDeskEdge || _hoveredToolbarAction != WidgetToolbarAction.None || IsAltTempUnlockActive)
                && (!IsLockedClickThrough || IsAltTempUnlockActive)
                && !_isHandoverActive;
            double tbTarget = showToolbar ? 1.0 : 0.0;
            _toolbarBlend += (tbTarget - _toolbarBlend) * Math.Min(1.0, dt * 11.0);

            double statsTarget = 0.0;
            if (StatsOverlayMode == StatsOverlayMode.Always)
            {
                statsTarget = 1.0;
            }
            else if (StatsOverlayMode == StatsOverlayMode.SmartHover)
            {
                bool typingNow = _recentPressTimes.Count > 0 || CurrentWpm > 0;
                if (insideWidget || typingNow) statsTarget = 1.0;
            }
            if (IsPrivacyActive) statsTarget = 0.0;
            _statsPillBlend += (statsTarget - _statsPillBlend) * Math.Min(1.0, dt * 7.5);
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

            bool isPetZone = (_hoverZone == CatHoverZone.Head || _hoverZone == CatHoverZone.LeftCheek ||
                _hoverZone == CatHoverZone.RightCheek || _hoverZone == CatHoverZone.CollarBell);
            double petDecay = isPetZone ? 0.22 : 0.72;
            _petIntensity = Math.Max(0.0, _petIntensity - dt * petDecay);
            if (!isPetZone) _petDistanceAccum = Math.Max(0.0, _petDistanceAccum - dt * 90.0);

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
            else if (_hoverZone == CatHoverZone.LeftCheek) { targetLeanX = -5.5; targetLeanY = 1.0; }
            else if (_hoverZone == CatHoverZone.RightCheek) { targetLeanX = 5.5; targetLeanY = 1.0; }
            else if (_hoverZone == CatHoverZone.CollarBell) { targetLeanY = -3.8; }

            _headLeanX += (targetLeanX - _headLeanX) * Math.Min(1.0, dt * 11.0);
            _headLeanY += (targetLeanY - _headLeanY) * Math.Min(1.0, dt * 11.0);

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

            double springAcc = -95.0 * _bellAngle - 6.5 * _bellVelocity;
            _bellVelocity += springAcc * dt;
            _bellAngle += _bellVelocity * dt;
            _bellAngle = Clamp(_bellAngle, -42.0, 42.0);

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

            if (_dockSide != EdgeDockSide.None)
            {
                DrawEdgePeekingCat(dc);
                return;
            }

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
                ? ThemePalette.Lerp(
                    ThemePalette.ForVariantAndKeyboard(_fromVariant, KeyboardTheme),
                    ThemePalette.ForVariantAndKeyboard(_toVariant, KeyboardTheme),
                    themeT)
                : ThemePalette.ForVariantAndKeyboard(_activeVariant, KeyboardTheme);

            ThemePalette catPalette = ThemePalette.ForVariant(renderedCatVariant);

            // 1. Day Sun / Night Moon ambient badge
            DrawAmbientBadge(dc, renderedCatVariant, themeT);

            // 2. Illustrated Cat (5 distinct breeds + accessories)
            dc.PushOpacity(Clamp(catOpacity, 0.0, 1.0));
            dc.PushTransform(new TranslateTransform(catSlideX, catSlideY));
            CatOutfit outfit = OutfitForVariant != null ? OutfitForVariant(renderedCatVariant) : new CatOutfit();
            DrawIllustratedCat(dc, catPalette, renderedCatVariant, isWaving, outfit);
            dc.Pop();
            dc.Pop();

            // 3. Cozy Tilted Desk + Full-Key 6-Row ANSI Keyboard + Mousepad & Wireless Mouse
            if (_deskJolt > 0.01) dc.PushTransform(new TranslateTransform(0.0, _deskJolt * 1.4));
            DrawDeskFullKeyboardAndMouse(dc, deskPalette, _isHandoverActive);
            if (_deskJolt > 0.01) dc.Pop();

            // 4. Expressive Cat Paws
            dc.PushOpacity(Clamp(catOpacity, 0.0, 1.0));
            dc.PushTransform(new TranslateTransform(catSlideX, catSlideY));
            DrawPaws(dc, catPalette, renderedCatVariant, isWaving, wavePhase);
            dc.Pop();
            dc.Pop();

            // 5. Sleepy Zzz
            if (_sleepBlend > 0.15 && !_isHandoverActive)
            {
                DrawSleepZzz(dc, deskPalette, _sleepBlend);
            }

            // 6. Privacy indicator badge OR Live Stats Pill HUD (symmetrical top-right)
            if (IsPrivacyActive)
            {
                DrawPrivacyBadge(dc, deskPalette);
            }
            else if (_statsPillBlend > 0.02)
            {
                DrawStatsPill(dc, deskPalette, _statsPillBlend);
            }

            // 7. Interactive floating particles
            DrawParticles(dc);

            // 8. Hover mini-toolbar tucked along desk bottom edge
            if (_toolbarBlend > 0.02)
            {
                DrawHoverToolbar(dc, deskPalette, _toolbarBlend);
            }

            // 9. Comic floating speech bubbles
            DrawBubbles(dc, deskPalette);
        }

        private void DrawEdgePeekingCat(DrawingContext dc)
        {
            ThemePalette catPalette = ThemePalette.ForVariant(_activeVariant);
            CatOutfit outfit = OutfitForVariant != null ? OutfitForVariant(_activeVariant) : new CatOutfit();
            bool isDarkCoat = CatCatalog.IsDarkMood(_activeVariant);

            if (_dockSide == EdgeDockSide.Right)
            {
                dc.PushTransform(new MatrixTransform(-1.0, 0.0, 0.0, 1.0, PeekLogicalWidth, 0.0));
            }

            dc.PushClip(new RectangleGeometry(new Rect(0.0, 0.0, PeekLogicalWidth, PeekLogicalHeight)));

            double breath = Math.Sin(_breathPhase) * 1.4;
            double pull = Clamp(_peekPullOffset, 0.0, 14.0);
            double anchorX = 12.0 + _peekHoverBlend * 11.0 + pull;
            double anchorY = 66.0 + breath * 0.7;

            // Soft edge shadow
            dc.DrawEllipse(
                GetFrozenBrush(Color.FromArgb(46, 0, 0, 0)),
                null,
                new Point(anchorX * 0.55, 66.0),
                18.0, 48.0);

            // Side-peeking head (rotated so crown + ears + eyes peek cleanly into the screen)
            double savedLeanX = _headLeanX;
            double savedLeanY = _headLeanY;
            double savedBounceY = _headBounceY;
            double savedSquash = _bodySquash;
            double savedTilt = _headTiltSpring;
            double savedDrowsy = _drowsyBlend;
            double savedYawn = _yawnTimer;
            double savedBlep = _blepTimer;
            double savedIdleLook = _idleLookTimer;
            double savedFocus = _focusBlend;
            double savedMouseMode = _mouseModeBlend;
            double savedExcite = _excitement;
            double savedPet = _petIntensity;
            double savedCross = _crossEyeBlend;
            double savedBell = _bellAngle;
            _headLeanX = 0.0;
            _headLeanY = 0.0;
            _headBounceY = 0.0;
            _bodySquash = 0.0;
            _headTiltSpring = 0.0;
            _drowsyBlend = 0.0;
            _yawnTimer = 0.0;
            _blepTimer = 0.0;
            _idleLookTimer = 0.0;
            _focusBlend = 0.0;
            _mouseModeBlend = 0.0;
            _excitement = 0.0;
            _petIntensity = _isPeekHovered ? 0.20 : 0.0;
            _crossEyeBlend = 0.0;
            _bellAngle = 0.0;

            double rotDeg = 86.0 - _peekHoverBlend * 7.0 + Math.Sin(_breathPhase * 0.9) * 1.4;
            dc.PushTransform(new TranslateTransform(anchorX, anchorY));
            dc.PushTransform(new RotateTransform(rotDeg));
            dc.PushTransform(new ScaleTransform(0.56, 0.56));
            dc.PushTransform(new TranslateTransform(-202.0, -176.0));
            DrawIllustratedCat(dc, catPalette, _activeVariant, false, outfit, false);
            dc.Pop();
            dc.Pop();
            dc.Pop();
            dc.Pop();

            _headLeanX = savedLeanX;
            _headLeanY = savedLeanY;
            _headBounceY = savedBounceY;
            _bodySquash = savedSquash;
            _headTiltSpring = savedTilt;
            _drowsyBlend = savedDrowsy;
            _yawnTimer = savedYawn;
            _blepTimer = savedBlep;
            _idleLookTimer = savedIdleLook;
            _focusBlend = savedFocus;
            _mouseModeBlend = savedMouseMode;
            _excitement = savedExcite;
            _petIntensity = savedPet;
            _crossEyeBlend = savedCross;
            _bellAngle = savedBell;

            // Two little paws gripping the screen edge
            double pawX = 7.0 + _peekHoverBlend * 2.5 + pull * 0.45;
            DrawEdgeGripPaw(dc, pawX, 23.0 + breath * 0.3, 76.0 - _peekHoverBlend * 6.0, catPalette, isDarkCoat);
            DrawEdgeGripPaw(dc, pawX, 109.0 - breath * 0.3, 104.0 + _peekHoverBlend * 6.0, catPalette, isDarkCoat);

            // Subtle hover sparkle hint
            if (_peekHoverBlend > 0.15)
            {
                dc.PushOpacity(Clamp(_peekHoverBlend, 0.0, 1.0));
                DrawFourPointStar(dc, new Point(anchorX + 34.0, 32.0), 3.6 + Math.Sin(_elapsed * 6.0) * 0.6, Color.FromRgb(255, 214, 102));
                DrawFourPointStar(dc, new Point(anchorX + 38.0, 98.0), 2.8 + Math.Cos(_elapsed * 5.0) * 0.5, Color.FromRgb(255, 168, 196));
                dc.Pop();
            }

            dc.Pop(); // clip
            if (_dockSide == EdgeDockSide.Right)
            {
                dc.Pop(); // mirror
            }
        }

        private void DrawEdgeGripPaw(DrawingContext dc, double cx, double cy, double angleDeg, ThemePalette p, bool isDarkCoat)
        {
            dc.PushTransform(new TranslateTransform(cx, cy));
            dc.PushTransform(new ScaleTransform(0.62, 0.62));
            dc.PushTransform(new RotateTransform(angleDeg));
            DrawSinglePaw(dc, 0.0, 0.0, 0.0, p, isDarkCoat, false, 0.0);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        private void DrawAmbientBadge(DrawingContext dc, CatVariant variant, double handoverBlend)
        {
            double nightAlpha = IsDayAmbient ? 0.0 : 1.0;
            if (_isHandoverActive)
            {
                double fromN = CatCatalog.IsDarkMood(_fromVariant) ? 1.0 : 0.0;
                double toN = CatCatalog.IsDarkMood(_toVariant) ? 1.0 : 0.0;
                nightAlpha = fromN + (toN - fromN) * handoverBlend;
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
                    GetFrozenBrush(Color.FromRgb(255, 214, 102)),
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
                    GetFrozenBrush(Color.FromRgb(255, 224, 124)),
                    CreatePen(Color.FromRgb(206, 166, 68), 1.4),
                    crescent);

                DrawFourPointStar(dc, new Point(center.X + 19, center.Y - 12), 3.4 + Math.Sin(_elapsed * 3.1) * 0.7 + _badgeHoverBlend * 1.2, Color.FromRgb(255, 236, 168));
                DrawFourPointStar(dc, new Point(center.X - 17, center.Y + 13), 2.6 + Math.Cos(_elapsed * 2.4) * 0.6 + _badgeHoverBlend * 1.0, Color.FromRgb(186, 218, 255));
                dc.Pop();
            }

            dc.Pop();
        }

        public DrawingImage CreateWardrobePortrait(CatVariant variant, CatOutfit outfit)
        {
            ThemePalette palette = ThemePalette.ForVariant(variant);
            DrawingGroup drawing = new DrawingGroup();
            using (DrawingContext dc = drawing.Open())
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(113, 91, 176, 151));
                DrawIllustratedCat(dc, palette, variant, false, outfit);
                DrawPaws(dc, palette, variant, false, 0);
            }
            DrawingImage image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }

        private void DrawIllustratedCat(DrawingContext dc, ThemePalette p, CatVariant variant, bool isWaving, CatOutfit outfit, bool showAwakeTail = true)
        {
            bool isDarkCoat = CatCatalog.IsDarkMood(variant);
            bool isChubby = (variant == CatVariant.Black || variant == CatVariant.Orange);

            double yawnProgress = (_yawnTimer > 0.0) ? (1.0 - _yawnTimer / YawnDuration) : 0.0;
            double yawnWave = (_yawnTimer > 0.0) ? Clamp(Math.Sin(yawnProgress * Math.PI) * 1.35, 0.0, 1.0) : 0.0;
            double drowsyNod = Math.Sin(_breathPhase * 0.7) * 2.2 * _drowsyBlend;

            double breath = Math.Sin(_breathPhase) * (2.0 - _sleepBlend * 0.5);
            double sleepDipY = _sleepBlend * 11.0;
            double wakeT = 1.0 - _wakeBounce;
            double wakeWave = (_wakeBounce > 0.0) ? Math.Sin(wakeT * Math.PI) : 0.0;
            double wakePopY = -(wakeWave * wakeWave) * 3.2 * _wakeStrength;
            double focusDipY = _focusBlend * 2.4;
            double yawnLiftY = -yawnWave * 4.5;

            double purrShiverX = (_petIntensity > 0.12) ? Math.Sin(_elapsed * 32.0) * _petIntensity * 0.75 : 0.0;
            double purrShiverY = (_petIntensity > 0.12) ? Math.Cos(_elapsed * 26.0) * _petIntensity * 0.45 : 0.0;

            double cx = 202.0 - _sleepBlend * 5.0 + _headLeanX + purrShiverX;
            double cy = 176.0 + breath + sleepDipY + wakePopY + _headBounceY + drowsyNod + focusDipY + yawnLiftY + _headLeanY + purrShiverY;

            double headTilt = _headTiltSpring;
            double squash = Clamp(_bodySquash - yawnWave * 0.035, -0.09, 0.09);

            LinearGradientBrush furBrush = new LinearGradientBrush(p.FurLight, p.FurBase, 90.0);
            Brush leftEarBrush = GetFrozenBrush(p.EarOuter);
            Brush rightEarBrush = GetFrozenBrush(p.EarOuterRight);
            Brush innerEarBrush = GetFrozenBrush(p.InnerEar);
            Pen rimPen = isDarkCoat ? CreatePen(p.FurRim, 5.0) : null;
            Pen outlinePen = CreatePen(p.Outline, 3.1);

            double tailAlpha = 1.0 - SmoothStep(0.08, 0.58, _sleepBlend);
            if (showAwakeTail && tailAlpha > 0.02)
            {
                DrawAwakeTail(dc, cx, cy, p, variant, tailAlpha);
            }

            dc.PushTransform(new RotateTransform(headTilt, cx, cy + 32.0));
            dc.PushTransform(new ScaleTransform(1.0 + squash, 1.0 - squash, cx, cy + 54.0));

            double earOffsetX = isChubby ? 39.0 : 35.0;
            double earOffsetY = isChubby ? -25.0 : -28.0;
            double earHeightScale = (variant == CatVariant.White) ? 1.14 : (isChubby ? 0.92 : 1.02);
            double leftTickleAngle = -_earTickleLeft * (22.0 + Math.Sin(_elapsed * 34.0) * 5.5) - _petIntensity * 6.0;
            double rightTickleAngle = _earTickleRight * (22.0 + Math.Sin(_elapsed * 34.0) * 5.5) + _petIntensity * 6.0;
            double baseEarSpread = 6.0 * _focusBlend + 12.0 * yawnWave + 8.0 * _sleepBlend;
            DrawBreedEar(dc, cx - earOffsetX, cy + earOffsetY, -19.0 - baseEarSpread + _leftEarAngle + leftTickleAngle, earHeightScale, leftEarBrush, innerEarBrush, p.FurLight, rimPen, outlinePen, true);
            DrawBreedEar(dc, cx + earOffsetX, cy + earOffsetY, 19.0 + baseEarSpread + _rightEarAngle + rightTickleAngle, earHeightScale, rightEarBrush, innerEarBrush, p.FurLight, rimPen, outlinePen, false);

            PathGeometry bodyGeo = BuildBreedSilhouette(cx, cy, isChubby);
            if (rimPen != null) dc.DrawGeometry(null, rimPen, bodyGeo);
            dc.DrawGeometry(furBrush, outlinePen, bodyGeo);

            dc.PushClip(bodyGeo);

            // Soft volumetric shading on crown & bottom-right cheek/shoulder
            RadialGradientBrush crownGlow = new RadialGradientBrush(
                Color.FromArgb(isDarkCoat ? (byte)42 : (byte)86, p.FurLight.R, p.FurLight.G, p.FurLight.B),
                Color.FromArgb(0, p.FurLight.R, p.FurLight.G, p.FurLight.B));
            dc.DrawEllipse(crownGlow, null, new Point(cx - 10.0, cy - 20.0), 40.0, 22.0);
            dc.DrawEllipse(
                GetFrozenBrush(Color.FromArgb(80, p.FurShadow.R, p.FurShadow.G, p.FurShadow.B)),
                null,
                new Point(cx + 28.0, cy + 28.0),
                42.0, 26.0);

            // Breed-specific coat markings
            if (variant == CatVariant.White)
            {
                RadialGradientBrush maskBrush = new RadialGradientBrush(p.MaskCenter, p.MaskEdge);
                maskBrush.GradientStops.Clear();
                maskBrush.GradientStops.Add(new GradientStop(Color.FromArgb(245, 66, 44, 36), 0.0));
                maskBrush.GradientStops.Add(new GradientStop(Color.FromArgb(232, 78, 54, 44), 0.48));
                maskBrush.GradientStops.Add(new GradientStop(Color.FromArgb(138, 114, 82, 66), 0.76));
                maskBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 146, 110, 88), 1.0));
                dc.DrawEllipse(maskBrush, null, new Point(cx, cy + 2.0), 43.0, 29.5);

                RadialGradientBrush browBrush = new RadialGradientBrush(
                    Color.FromArgb(128, 78, 54, 44),
                    Color.FromArgb(0, 118, 86, 68));
                dc.DrawEllipse(browBrush, null, new Point(cx, cy - 16.0), 23.0, 15.0);
                dc.DrawEllipse(GetFrozenBrush(Color.FromArgb(75, 255, 250, 240)), null, new Point(cx, cy + 48.0), 28.0, 18.0);
            }
            else if (variant == CatVariant.Black)
            {
                RadialGradientBrush sheen = new RadialGradientBrush(
                    Color.FromArgb(95, 210, 222, 240),
                    Color.FromArgb(0, 210, 222, 240));
                dc.DrawEllipse(sheen, null, new Point(cx - 4.0, cy - 17.0), 36.0, 19.0);
                Brush cheekPillow = GetFrozenBrush(Color.FromArgb(72, 190, 204, 224));
                dc.DrawEllipse(cheekPillow, null, new Point(cx - 25.0, cy + 16.0), 23.0, 15.5);
                dc.DrawEllipse(cheekPillow, null, new Point(cx + 25.0, cy + 16.0), 23.0, 15.5);
            }
            else if (variant == CatVariant.Orange)
            {
                // Cream muzzle & chest bib
                Brush creamBib = GetFrozenBrush(Color.FromRgb(255, 243, 220));
                dc.DrawEllipse(creamBib, null, new Point(cx, cy + 16.5), 27.0, 16.5);
                dc.DrawEllipse(creamBib, null, new Point(cx, cy + 49.0), 33.0, 24.0);

                // Curved M-tabby forehead stripes + cheek tabby flicks
                Pen stripePen = CreatePen(Color.FromArgb(205, 184, 92, 30), 3.6);
                DrawArcCurve(dc, stripePen, cx, cy - 35.0, cx, cy - 26.0, cx, cy - 18.0);
                DrawArcCurve(dc, stripePen, cx - 12.0, cy - 32.0, cx - 9.0, cy - 24.0, cx - 7.5, cy - 17.5);
                DrawArcCurve(dc, stripePen, cx + 12.0, cy - 32.0, cx + 9.0, cy - 24.0, cx + 7.5, cy - 17.5);

                Pen cheekStripe = CreatePen(Color.FromArgb(175, 184, 92, 30), 2.8);
                DrawArcCurve(dc, cheekStripe, cx - 64.0, cy + 6.0, cx - 53.0, cy + 8.0, cx - 44.0, cy + 12.0);
                DrawArcCurve(dc, cheekStripe, cx - 62.0, cy + 15.0, cx - 52.0, cy + 16.0, cx - 43.0, cy + 19.0);
                DrawArcCurve(dc, cheekStripe, cx + 64.0, cy + 6.0, cx + 53.0, cy + 8.0, cx + 44.0, cy + 12.0);
                DrawArcCurve(dc, cheekStripe, cx + 62.0, cy + 15.0, cx + 52.0, cy + 16.0, cx + 43.0, cy + 19.0);
            }
            else if (variant == CatVariant.Tuxedo)
            {
                // Crisp snow-white inverted-V tuxedo muzzle + dapper chest bib
                Brush snow = GetFrozenBrush(Color.FromRgb(249, 250, 254));
                PathGeometry tuxFace = new PathGeometry();
                PathFigure tfx = new PathFigure(new Point(cx, cy - 2.0), new PathSegment[]
                {
                    new QuadraticBezierSegment(new Point(cx - 12.0, cy + 8.0), new Point(cx - 34.0, cy + 16.0), true),
                    new QuadraticBezierSegment(new Point(cx - 34.0, cy + 44.0), new Point(cx - 30.0, cy + 68.0), true),
                    new LineSegment(new Point(cx + 30.0, cy + 68.0), true),
                    new QuadraticBezierSegment(new Point(cx + 34.0, cy + 44.0), new Point(cx + 34.0, cy + 16.0), true),
                    new QuadraticBezierSegment(new Point(cx + 12.0, cy + 8.0), new Point(cx, cy - 2.0), true)
                }, true);
                tuxFace.Figures.Add(tfx);
                dc.DrawGeometry(snow, null, tuxFace);

                RadialGradientBrush gloss = new RadialGradientBrush(
                    Color.FromArgb(62, 188, 204, 236),
                    Color.FromArgb(0, 188, 204, 236));
                dc.DrawEllipse(gloss, null, new Point(cx - 4.0, cy - 22.0), 28.0, 13.0);
            }
            else if (variant == CatVariant.Calico)
            {
                // Organic multi-curve cloud patches framing brow, ears, and shoulders (keeping eye zone bright cream)
                Brush gingerPatch = GetFrozenBrush(Color.FromRgb(234, 146, 72));
                Brush cocoaPatch = GetFrozenBrush(Color.FromRgb(82, 56, 46));
                PathGeometry gingerCloud = new PathGeometry();
                gingerCloud.Figures.Add(new PathFigure(new Point(cx - 68.0, cy - 2.0), new PathSegment[]
                {
                    new BezierSegment(new Point(cx - 64.0, cy - 42.0), new Point(cx - 26.0, cy - 46.0), new Point(cx - 12.0, cy - 30.0), true),
                    new BezierSegment(new Point(cx - 14.0, cy - 16.0), new Point(cx - 34.0, cy - 14.0), new Point(cx - 42.0, cy - 4.0), true),
                    new QuadraticBezierSegment(new Point(cx - 56.0, cy + 6.0), new Point(cx - 68.0, cy - 2.0), true)
                }, true));
                dc.DrawGeometry(gingerPatch, null, gingerCloud);

                PathGeometry cocoaCloud = new PathGeometry();
                cocoaCloud.Figures.Add(new PathFigure(new Point(cx + 68.0, cy + 2.0), new PathSegment[]
                {
                    new BezierSegment(new Point(cx + 62.0, cy - 38.0), new Point(cx + 28.0, cy - 44.0), new Point(cx + 14.0, cy - 26.0), true),
                    new BezierSegment(new Point(cx + 16.0, cy - 14.0), new Point(cx + 36.0, cy - 12.0), new Point(cx + 44.0, cy + 0.0), true),
                    new QuadraticBezierSegment(new Point(cx + 58.0, cy + 10.0), new Point(cx + 68.0, cy + 2.0), true)
                }, true));
                dc.DrawGeometry(cocoaPatch, null, cocoaCloud);

                dc.DrawEllipse(gingerPatch, null, new Point(cx + 50.0, cy + 32.0), 18.0, 15.0);
                dc.DrawEllipse(cocoaPatch, null, new Point(cx - 50.0, cy + 36.0), 17.0, 14.0);
            }

            // Cute tiny crown fluff tuft (skipped when wearing MiniCrown so it sits cleanly)
            if (outfit.Head != HeadwearKind.MiniCrown)
            {
                Pen crownTuftPen = CreatePen(p.Outline, 1.8);
                DrawArcCurve(dc, crownTuftPen, cx - 5.5, cy - 35.0, cx - 2.0, cy - 41.0, cx + 0.5, cy - 35.5);
                DrawArcCurve(dc, crownTuftPen, cx + 0.5, cy - 35.5, cx + 4.0, cy - 40.5, cx + 6.5, cy - 35.0);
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

            // Collar + swinging golden bell charm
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
                    GetFrozenBrush(Color.FromArgb(95, 255, 224, 110)),
                    null,
                    new Point(cx, collarY + 5.5), 8.2, 8.2);
            }
            dc.DrawEllipse(GetFrozenBrush(p.Charm), CreatePen(p.Outline, 1.7), new Point(cx, collarY + 5.5), 5.0, 5.0);
            dc.DrawLine(CreatePen(p.Outline, 1.2), new Point(cx - 2.4, collarY + 6.4), new Point(cx + 2.4, collarY + 6.4));
            dc.DrawEllipse(GetFrozenBrush(p.Outline), null, new Point(cx, collarY + 7.2), 1.1, 1.1);
            dc.Pop();

            // Rosy cheeks
            double leftBlushAlpha = Clamp((p.Blush.A / 255.0) + _excitement * 0.30 + _petIntensity * 0.34 + _cheekSquishLeft * 0.32, 0.0, 0.96);
            double rightBlushAlpha = Clamp((p.Blush.A / 255.0) + _excitement * 0.30 + _petIntensity * 0.34 + _cheekSquishRight * 0.32, 0.0, 0.96);
            Brush leftBlush = GetFrozenBrush(Color.FromArgb((byte)(leftBlushAlpha * 255), p.Blush.R, p.Blush.G, p.Blush.B));
            Brush rightBlush = GetFrozenBrush(Color.FromArgb((byte)(rightBlushAlpha * 255), p.Blush.R, p.Blush.G, p.Blush.B));
            dc.DrawEllipse(leftBlush, null, new Point(cx - 33.0, cy + 10.0), 9.5 + _petIntensity * 2.2 + _cheekSquishLeft * 2.5, 5.5 + _cheekSquishLeft * 1.4);
            dc.DrawEllipse(rightBlush, null, new Point(cx + 33.0, cy + 10.0), 9.5 + _petIntensity * 2.2 + _cheekSquishRight * 2.5, 5.5 + _cheekSquishRight * 1.4);

            // Eyes
            DrawBreedEyes(dc, cx, cy - 2.0, p, variant, isChubby, isWaving, yawnWave);

            // Nose + cute 'w' cat mouth / yawn / blep
            DrawMouth(dc, cx, cy + 11.0, p, isWaving, yawnWave);

            // Whiskers
            Pen whiskerPen = CreatePen(p.Whisker, 1.6);
            double wx = isChubby ? 48.0 : 44.0;
            double lwWig = Math.Sin(_elapsed * 26.0) * (_cheekSquishLeft * 3.0 + _noseBoopTimer * 2.4);
            double rwWig = Math.Sin(_elapsed * 26.0 + 1.2) * (_cheekSquishRight * 3.0 + _noseBoopTimer * 2.4);
            dc.DrawLine(whiskerPen, new Point(cx - wx, cy + 2), new Point(cx - wx - 17, cy - 2 + lwWig));
            dc.DrawLine(whiskerPen, new Point(cx - wx + 1, cy + 8), new Point(cx - wx - 18, cy + 8 - lwWig * 0.7));
            dc.DrawLine(whiskerPen, new Point(cx - wx + 2, cy + 14), new Point(cx - wx - 15, cy + 17 + lwWig));
            dc.DrawLine(whiskerPen, new Point(cx + wx, cy + 2), new Point(cx + wx + 17, cy - 2 + rwWig));
            dc.DrawLine(whiskerPen, new Point(cx + wx - 1, cy + 8), new Point(cx + wx + 18, cy + 8 - rwWig * 0.7));
            dc.DrawLine(whiskerPen, new Point(cx + wx - 2, cy + 14), new Point(cx + wx + 15, cy + 17 + rwWig));

            if (_sleepBlend > 0.10) DrawCurledTail(dc, cx, cy, p);

            if (outfit.Bow) DrawAccessory(dc, cx, cy, p, isChubby, CatAccessoryKind.BowTie);
            if (outfit.Glasses) DrawAccessory(dc, cx, cy, p, isChubby, CatAccessoryKind.RoundGlasses);
            if (outfit.Head == HeadwearKind.Headphones) DrawAccessory(dc, cx, cy, p, isChubby, CatAccessoryKind.Headphones);
            if (outfit.Head == HeadwearKind.MiniCrown) DrawAccessory(dc, cx, cy, p, isChubby, CatAccessoryKind.MiniCrown);

            dc.Pop(); // scale
            dc.Pop(); // rotate
        }

        private void DrawAwakeTail(DrawingContext dc, double cx, double cy, ThemePalette p, CatVariant variant, double alpha)
        {
            double amp = 1.0 + _excitement * 0.55 + _petIntensity * 0.35 - _drowsyBlend * 0.45;
            double sway1 = Math.Sin(_tailPhase) * 5.8 * amp;
            double sway2 = Math.Sin(_tailPhase - 0.85) * 9.5 * amp;

            Point start = new Point(cx + 45.0, cy + 45.0);
            Point c1 = new Point(cx + 68.0 + sway1 * 0.5, cy + 36.0);
            Point c2 = new Point(cx + 71.0 + sway1, cy + 14.0);
            Point tip = new Point(cx + 63.0 + sway2, cy - 7.0);

            PathGeometry tailGeo = new PathGeometry();
            tailGeo.Figures.Add(new PathFigure(start, new PathSegment[]
            {
                new BezierSegment(c1, c2, tip, true)
            }, false));

            dc.PushOpacity(Clamp(alpha, 0.0, 1.0));
            dc.DrawGeometry(null, CreatePen(p.Outline, 15.0), tailGeo);
            Color tailBody = (variant == CatVariant.Calico) ? Color.FromRgb(234, 146, 72) : p.FurBase;
            dc.DrawGeometry(null, CreatePen(tailBody, 10.2), tailGeo);

            if (variant == CatVariant.Orange)
            {
                Pen ringPen = CreatePen(Color.FromArgb(185, 184, 92, 30), 2.8);
                dc.DrawLine(ringPen, new Point(cx + 63.0 + sway1 * 0.45, cy + 25.0), new Point(cx + 69.5 + sway1 * 0.55, cy + 22.0));
                dc.DrawLine(ringPen, new Point(cx + 63.5 + sway1 * 0.75, cy + 12.0), new Point(cx + 70.0 + sway1 * 0.85, cy + 10.0));
            }

            Point tipStart = new Point(cx + 66.5 + (sway1 + sway2) * 0.48, cy + 2.0);
            Point tipCtrl = new Point(cx + 65.5 + sway2 * 0.85, cy - 3.5);
            DrawArcCurve(dc, CreatePen(p.PawTip, 9.2), tipStart.X, tipStart.Y, tipCtrl.X, tipCtrl.Y, tip.X, tip.Y);
            dc.Pop();
        }

        private void DrawCurledTail(DrawingContext dc, double cx, double cy, ThemePalette p)
        {
            double curl = SmoothStep(0.10, 0.90, _sleepBlend);
            double tipY = cy + 37 - 22 * curl;
            PathFigure curve = new PathFigure(new Point(cx + 50, cy + 39), new PathSegment[] {
                new BezierSegment(new Point(cx + 55, cy + 61), new Point(cx - 37, cy + 65), new Point(cx - 30, cy + 40), true),
                new QuadraticBezierSegment(new Point(cx - 27, tipY + 1), new Point(cx - 7, tipY), true)
            }, false);
            PathGeometry tail = new PathGeometry(new PathFigure[] { curve });
            dc.PushOpacity(curl);
            dc.DrawGeometry(null, CreatePen(p.Outline, 16), tail);
            dc.DrawGeometry(null, CreatePen(p.FurShadow, 11), tail);
            DrawArcCurve(dc, CreatePen(p.PawTip, 10), cx - 17, tipY + 2.4, cx - 11, tipY, cx - 7, tipY);
            dc.Pop();
        }

        private void DrawAccessory(DrawingContext dc, double cx, double cy, ThemePalette p, bool isChubby, CatAccessoryKind kind)
        {
            if (kind == CatAccessoryKind.RoundGlasses)
            {
                double ex = isChubby ? 21.5 : 19.5;
                double ey = cy - 2.0;
                Pen framePen = CreatePen(Color.FromRgb(214, 166, 76), 2.1);
                Brush lensBrush = GetFrozenBrush(Color.FromArgb(46, 218, 240, 255));
                dc.DrawEllipse(lensBrush, framePen, new Point(cx - ex, ey), 13.0, 12.2);
                dc.DrawEllipse(lensBrush, framePen, new Point(cx + ex, ey), 13.0, 12.2);
                DrawArcCurve(dc, framePen, cx - ex + 12.5, ey - 1.0, cx, ey - 4.0, cx + ex - 12.5, ey - 1.0);
                // Subtle diagonal specular lens reflection
                Pen glintPen = CreatePen(Color.FromArgb(130, 255, 255, 255), 1.5);
                dc.DrawLine(glintPen, new Point(cx - ex - 7.5, ey - 4.0), new Point(cx - ex - 2.5, ey - 8.5));
                dc.DrawLine(glintPen, new Point(cx + ex - 7.5, ey - 4.0), new Point(cx + ex - 2.5, ey - 8.5));
            }
            else if (kind == CatAccessoryKind.BowTie)
            {
                double by = cy + 45.5;
                Brush bowBrush = GetFrozenBrush(Color.FromRgb(212, 92, 82));
                Pen bowPen = CreatePen(p.Outline, 1.8);
                PathGeometry leftWing = new PathGeometry();
                leftWing.Figures.Add(new PathFigure(new Point(cx - 2.0, by), new PathSegment[]
                {
                    new LineSegment(new Point(cx - 15.5, by - 7.0), true),
                    new QuadraticBezierSegment(new Point(cx - 18.0, by), new Point(cx - 15.5, by + 7.5), true)
                }, true));
                PathGeometry rightWing = new PathGeometry();
                rightWing.Figures.Add(new PathFigure(new Point(cx + 2.0, by), new PathSegment[]
                {
                    new LineSegment(new Point(cx + 15.5, by - 7.0), true),
                    new QuadraticBezierSegment(new Point(cx + 18.0, by), new Point(cx + 15.5, by + 7.5), true)
                }, true));
                dc.DrawGeometry(bowBrush, bowPen, leftWing);
                dc.DrawGeometry(bowBrush, bowPen, rightWing);
                dc.DrawEllipse(GetFrozenBrush(Color.FromRgb(236, 118, 102)), bowPen, new Point(cx, by), 4.5, 4.2);
            }
            else if (kind == CatAccessoryKind.Headphones)
            {
                double rx = isChubby ? 64.0 : 58.0;
                PathGeometry band = new PathGeometry();
                band.Figures.Add(new PathFigure(new Point(cx - rx + 2.0, cy - 2.0), new PathSegment[]
                {
                    new BezierSegment(
                        new Point(cx - rx - 2.0, cy - 58.0),
                        new Point(cx + rx + 2.0, cy - 58.0),
                        new Point(cx + rx - 2.0, cy - 2.0),
                        true)
                }, false));
                dc.DrawGeometry(null, CreatePen(p.Outline, 8.6), band);
                dc.DrawGeometry(null, CreatePen(Color.FromRgb(56, 54, 62), 5.2), band);
                dc.DrawGeometry(null, CreatePen(Color.FromRgb(204, 120, 92), 2.0), band);

                Brush cupOuter = GetFrozenBrush(Color.FromRgb(56, 54, 62));
                Brush cupAccent = GetFrozenBrush(Color.FromRgb(204, 120, 92));
                Pen cupPen = CreatePen(p.Outline, 2.0);
                dc.DrawRoundedRectangle(cupOuter, cupPen, new Rect(cx - rx - 8.0, cy - 12.0, 14.0, 26.0), 6.5, 6.5);
                dc.DrawRoundedRectangle(cupOuter, cupPen, new Rect(cx + rx - 6.0, cy - 12.0, 14.0, 26.0), 6.5, 6.5);
                dc.DrawRoundedRectangle(cupAccent, null, new Rect(cx - rx - 5.0, cy - 5.0, 4.0, 12.0), 2.0, 2.0);
                dc.DrawRoundedRectangle(cupAccent, null, new Rect(cx + rx + 1.0, cy - 5.0, 4.0, 12.0), 2.0, 2.0);
            }
            else if (kind == CatAccessoryKind.MiniCrown)
            {
                double kx = cx + 4.0;
                double ky = cy - 41.0;
                dc.PushTransform(new RotateTransform(9.0, kx, ky));
                PathGeometry crown = new PathGeometry();
                crown.Figures.Add(new PathFigure(new Point(kx - 14.0, ky + 6.0), new PathSegment[]
                {
                    new LineSegment(new Point(kx - 16.0, ky - 9.0), true),
                    new LineSegment(new Point(kx - 6.0, ky - 2.0), true),
                    new LineSegment(new Point(kx, ky - 14.0), true),
                    new LineSegment(new Point(kx + 6.0, ky - 2.0), true),
                    new LineSegment(new Point(kx + 16.0, ky - 9.0), true),
                    new LineSegment(new Point(kx + 14.0, ky + 6.0), true)
                }, true));
                LinearGradientBrush gold = new LinearGradientBrush(
                    Color.FromRgb(255, 232, 126),
                    Color.FromRgb(234, 174, 52),
                    90.0);
                dc.DrawGeometry(gold, CreatePen(p.Outline, 2.0), crown);
                dc.DrawEllipse(GetFrozenBrush(Color.FromRgb(218, 78, 92)), null, new Point(kx, ky + 1.0), 2.4, 2.4);
                dc.DrawEllipse(GetFrozenBrush(Color.FromRgb(94, 184, 246)), null, new Point(kx - 8.0, ky + 1.5), 1.8, 1.8);
                dc.DrawEllipse(GetFrozenBrush(Color.FromRgb(94, 184, 246)), null, new Point(kx + 8.0, ky + 1.5), 1.8, 1.8);
                dc.Pop();
            }
        }

        private void DrawBreedEar(DrawingContext dc, double pivotX, double pivotY, double angle, double heightScale,
            Brush outerBrush, Brush innerBrush, Color fluffColor, Pen rimPen, Pen outlinePen, bool isLeft)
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

            Pen fluffPen = CreatePen(Color.FromArgb(200, fluffColor.R, fluffColor.G, fluffColor.B), 1.6);
            DrawArcCurve(dc, fluffPen, pivotX - 4.5 * dir, pivotY + 10.0, pivotX + 1.0 * dir, pivotY + 5.5, pivotX + 5.0 * dir, pivotY + 7.5);
            DrawArcCurve(dc, fluffPen, pivotX - 3.0 * dir, pivotY + 6.0, pivotX + 1.5 * dir, pivotY + 2.0, pivotX + 4.5 * dir, pivotY + 3.8);

            dc.Pop();
        }

        private PathGeometry BuildBreedSilhouette(double cx, double cy, bool isChubby)
        {
            double cheekW = isChubby ? 71.0 : 62.0;
            double shoulderW = isChubby ? 68.0 : 62.0;
            double templeW = isChubby ? 58.0 : 52.0;
            double crownY = isChubby ? -36.0 : -38.0;

            PathGeometry geo = new PathGeometry();
            PathFigure fig = new PathFigure(new Point(cx - shoulderW, cy + 68.0), new PathSegment[]
            {
                new BezierSegment(
                    new Point(cx - shoulderW - 4.0, cy + 44.0),
                    new Point(cx - cheekW - 4.0, cy + 28.0),
                    new Point(cx - cheekW, cy + 10.0),
                    true),
                new BezierSegment(
                    new Point(cx - cheekW + 2.0, cy - 8.0),
                    new Point(cx - templeW * 0.68, cy + crownY + 2.0),
                    new Point(cx, cy + crownY),
                    true),
                new BezierSegment(
                    new Point(cx + templeW * 0.68, cy + crownY + 2.0),
                    new Point(cx + cheekW - 2.0, cy - 8.0),
                    new Point(cx + cheekW, cy + 10.0),
                    true),
                new BezierSegment(
                    new Point(cx + cheekW + 4.0, cy + 28.0),
                    new Point(cx + shoulderW + 4.0, cy + 44.0),
                    new Point(cx + shoulderW, cy + 68.0),
                    true),
                new LineSegment(new Point(cx - shoulderW, cy + 68.0), true)
            }, true);
            geo.Figures.Add(fig);
            return geo;
        }

        private void DrawBreedEyes(DrawingContext dc, double cx, double cy, ThemePalette p, CatVariant variant, bool isChubby, bool isWaving, double yawnWave)
        {
            double eyeOffsetX = isChubby ? 21.5 : 19.5;
            double mouseLookX = -_mouseCurrX * _mouseModeBlend * 2.8;
            double mouseLookY = -_mouseCurrY * _mouseModeBlend * 1.6;
            double idleLookBlend = (_idleLookTimer > 0.0) ? Math.Sin(Clamp(_idleLookTimer / 1.8, 0.0, 1.0) * Math.PI) : 0.0;
            double cursorLookX = _cursorGazeX * 3.4;
            double cursorLookY = _cursorGazeY * 2.3;
            double lookX = Lerp(mouseLookX, cursorLookX, _cursorNearBlend) + _idleLookDir * idleLookBlend * 3.2 * (1.0 - _cursorNearBlend);
            double lookY = Lerp(mouseLookY, cursorLookY, _cursorNearBlend);

            bool boopScrunch = _noseBoopTimer > 0.22;
            bool happyArc = isWaving || _excitement > 0.65 || _petIntensity > 0.36;
            bool sleeping = _sleepBlend > 0.85;
            double closure = Math.Max(Math.Sin(Math.PI * _blinkProgress), SmoothStep(0.05, 0.85, _sleepBlend));

            Color arcCol = (variant == CatVariant.White || variant == CatVariant.Tuxedo)
                ? Color.FromRgb(236, 218, 200)
                : p.Outline;
            Pen eyeArcPen = CreatePen(arcCol, 2.8);

            if (boopScrunch)
            {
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

            if (yawnWave > 0.25)
            {
                DrawArcCurve(dc, eyeArcPen, cx - eyeOffsetX - 6.8, cy + 2.5, cx - eyeOffsetX, cy - 3.5, cx - eyeOffsetX + 6.8, cy + 2.5);
                DrawArcCurve(dc, eyeArcPen, cx + eyeOffsetX - 6.8, cy + 2.5, cx + eyeOffsetX, cy - 3.5, cx + eyeOffsetX + 6.8, cy + 2.5);
                return;
            }

            if (happyArc)
            {
                DrawArcCurve(dc, eyeArcPen, cx - eyeOffsetX - 7, cy + 4, cx - eyeOffsetX, cy - 5, cx - eyeOffsetX + 7, cy + 4);
                DrawArcCurve(dc, eyeArcPen, cx + eyeOffsetX - 7, cy + 4, cx + eyeOffsetX, cy - 5, cx + eyeOffsetX + 7, cy + 4);
                return;
            }

            if (closure > 0.96)
            {
                dc.DrawLine(eyeArcPen, new Point(cx - eyeOffsetX - 7, cy + 1), new Point(cx - eyeOffsetX + 7, cy + 1));
                dc.DrawLine(eyeArcPen, new Point(cx + eyeOffsetX - 7, cy + 1), new Point(cx + eyeOffsetX + 7, cy + 1));
                return;
            }

            LinearGradientBrush irisBrush = new LinearGradientBrush();
            irisBrush.StartPoint = new Point(0.5, 0.0);
            irisBrush.EndPoint = new Point(0.5, 1.0);
            irisBrush.GradientStops.Add(new GradientStop(p.EyeTop, 0.0));
            irisBrush.GradientStops.Add(new GradientStop(ThemePalette.LerpColor(p.EyeTop, p.EyeBottom, 0.55), 0.55));
            irisBrush.GradientStops.Add(new GradientStop(p.EyeBottom, 1.0));
            Brush pupilBrush = GetFrozenBrush(p.EyePupil);
            Pen eyeRim = CreatePen(p.Outline, 1.8);
            Pen lashPen = CreatePen(p.Outline, 2.2);
            Brush lowerGlow = GetFrozenBrush(Color.FromArgb(95, p.EyeBottom.R, p.EyeBottom.G, p.EyeBottom.B));

            Color lidFill = p.FurBase;
            if (variant == CatVariant.White) lidFill = Color.FromRgb(74, 52, 44);
            else if (variant == CatVariant.Tuxedo) lidFill = Color.FromRgb(44, 48, 60);
            double drowsyCover = Clamp(_drowsyBlend * 0.54, 0.0, 0.58);

            double rx = isChubby ? 8.3 : 7.7;
            double ry = isChubby ? 8.5 : 7.6;

            dc.PushTransform(new ScaleTransform(1.0, 1.0 - closure * 0.92, cx, cy + 1));
            for (int side = -1; side <= 1; side += 2)
            {
                double ex = cx + side * eyeOffsetX + lookX * 0.65;
                double ey = cy + lookY * 0.65;

                double pupilShiftX = lookX * 0.55 - side * _crossEyeBlend * 3.1;
                double pupilShiftY = lookY * 0.45 + _crossEyeBlend * 1.4;
                double pupilRx = 3.6 + _petIntensity * 0.55 + _focusBlend * 0.35;
                double pupilRy = 5.2 + _petIntensity * 0.45 + _focusBlend * 0.35;

                dc.DrawEllipse(irisBrush, eyeRim, new Point(ex, ey), rx, ry);
                dc.DrawEllipse(lowerGlow, null, new Point(ex, ey + ry * 0.36), rx * 0.68, ry * 0.32);
                dc.DrawEllipse(pupilBrush, null, new Point(ex + pupilShiftX, ey + pupilShiftY), pupilRx, pupilRy);
                dc.DrawEllipse(Brushes.White, null, new Point(ex - 2.4, ey - 2.7), 2.6, 2.6);
                dc.DrawEllipse(Brushes.White, null, new Point(ex + 2.4, ey + 2.5), 1.3, 1.3);

                double sparkleLevel = Math.Max(_excitement, Math.Max(_petIntensity * 0.9, _focusBlend * 0.75));
                if (sparkleLevel > 0.25)
                {
                    DrawFourPointStar(dc, new Point(ex + 2.4, ey - 3.0), 2.6 * sparkleLevel, Colors.White);
                }

                // Soft upper eyelid arc + tiny outer flick
                DrawArcCurve(dc, lashPen,
                    ex - rx - 0.5, ey - 1.5,
                    ex, ey - ry - 1.4,
                    ex + rx + (side > 0 ? 1.8 : 0.5), ey - 1.5);

                // Drowsy descending eyelid
                if (drowsyCover > 0.04)
                {
                    double lidBottomY = (ey - ry) + (ry * 2.0) * drowsyCover;
                    dc.PushClip(new EllipseGeometry(new Point(ex, ey), rx + 0.5, ry + 0.5));
                    dc.DrawRectangle(GetFrozenBrush(lidFill), null,
                        new Rect(ex - rx - 2.0, ey - ry - 2.0, (rx + 2.0) * 2.0, lidBottomY - (ey - ry - 2.0)));
                    dc.DrawLine(CreatePen(p.Outline, 2.0), new Point(ex - rx - 1.0, lidBottomY), new Point(ex + rx + 1.0, lidBottomY));
                    dc.Pop();
                }
            }
            dc.Pop();
        }

        private void DrawMouth(DrawingContext dc, double cx, double cy, ThemePalette p, bool isWaving, double yawnWave)
        {
            double nosePop = Math.Sin(_noseBoopTimer * Math.PI) * 1.4;
            PathGeometry nose = new PathGeometry();
            PathFigure nf = new PathFigure(new Point(cx - 3.2 - nosePop * 0.4, cy - 5.0 - nosePop), new PathSegment[]
            {
                new QuadraticBezierSegment(new Point(cx, cy - 5.6 - nosePop), new Point(cx + 3.2 + nosePop * 0.4, cy - 5.0 - nosePop), true),
                new LineSegment(new Point(cx, cy - 1.6 - nosePop * 0.4), true)
            }, true);
            nose.Figures.Add(nf);
            dc.DrawGeometry(GetFrozenBrush(p.Nose), null, nose);
            dc.DrawEllipse(GetFrozenBrush(Color.FromArgb(170, 255, 255, 255)), null, new Point(cx - 1.2, cy - 4.3 - nosePop), 0.9, 0.65);

            Pen mouthPen = CreatePen(p.Mouth, 2.2);

            if (yawnWave > 0.12)
            {
                double yr = 4.0 + yawnWave * 4.4;
                double xr = 3.2 + yawnWave * 2.4;
                dc.DrawEllipse(GetFrozenBrush(Color.FromRgb(228, 108, 134)), mouthPen, new Point(cx, cy + 4.5), xr, yr);
                dc.DrawEllipse(GetFrozenBrush(Color.FromRgb(255, 162, 182)), null, new Point(cx, cy + 5.6 + yawnWave * 1.2), xr * 0.65, yr * 0.42);
            }
            else if (_noseBoopTimer > 0.20 || _hoverZone == CatHoverZone.Nose)
            {
                dc.DrawEllipse(GetFrozenBrush(Color.FromRgb(255, 138, 162)), mouthPen, new Point(cx, cy + 4.2), 3.6, 4.2);
            }
            else if ((_excitement > 0.6 || isWaving || _petIntensity > 0.42) && _sleepBlend < 0.3)
            {
                PathGeometry openMouth = new PathGeometry();
                PathFigure mf = new PathFigure(new Point(cx - 5.8, cy + 0.5), new PathSegment[]
                {
                    new QuadraticBezierSegment(new Point(cx, cy + 11.5), new Point(cx + 5.8, cy + 0.5), true)
                }, true);
                openMouth.Figures.Add(mf);
                dc.DrawGeometry(GetFrozenBrush(Color.FromRgb(255, 138, 162)), mouthPen, openMouth);
            }
            else
            {
                DrawArcCurve(dc, mouthPen, cx - 8.0, cy + 0.5, cx - 4.0, cy + 5.8, cx, cy + 0.5);
                DrawArcCurve(dc, mouthPen, cx, cy + 0.5, cx + 4.0, cy + 5.8, cx + 8.0, cy + 0.5);

                if (_blepTimer > 0.05 && _sleepBlend < 0.25)
                {
                    double blepT = Math.Sin(Clamp(_blepTimer / 1.6, 0.0, 1.0) * Math.PI);
                    double blepScale = Clamp(blepT * 1.6, 0.0, 1.0);
                    double tongueH = 4.6 * blepScale;
                    if (tongueH > 0.4)
                    {
                        PathGeometry blep = new PathGeometry();
                        blep.Figures.Add(new PathFigure(new Point(cx - 2.6, cy + 2.8), new PathSegment[]
                        {
                            new QuadraticBezierSegment(new Point(cx, cy + 2.8 + tongueH * 1.6), new Point(cx + 2.6, cy + 2.8), true)
                        }, true));
                        dc.DrawGeometry(GetFrozenBrush(Color.FromRgb(255, 146, 174)), CreatePen(p.Mouth, 1.3), blep);
                    }
                }
            }
        }

        private static PathGeometry CreateDeskTopGeometry()
        {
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
            deskTop.Freeze();
            return deskTop;
        }

        private static PathGeometry CreateDeskBevelGeometry()
        {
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
            deskBevel.Freeze();
            return deskBevel;
        }

        private void EnsureStaticDeskKbCache(ThemePalette p)
        {
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if (dpi <= 0.0) dpi = 1.0;

            if (_cachedStaticDeskKb != null &&
                _cachedKbVariant == _activeVariant &&
                _cachedKbTheme == KeyboardTheme &&
                _cachedCompactLegends == UseCompactLegends &&
                Math.Abs(_cachedKbDpi - dpi) < 0.001)
            {
                return;
            }

            DrawingGroup group = new DrawingGroup();
            using (DrawingContext sdc = group.Open())
            {
                DrawDeskStaticBase(sdc, p, dpi);
            }
            group.Freeze();

            _cachedStaticDeskKb = group;
            _cachedKbVariant = _activeVariant;
            _cachedKbTheme = KeyboardTheme;
            _cachedCompactLegends = UseCompactLegends;
            _cachedKbDpi = dpi;
        }

        private void DrawDeskStaticBase(DrawingContext dc, ThemePalette p, double pixelsPerDip)
        {
            RadialGradientBrush deskShadow = new RadialGradientBrush(
                Color.FromArgb(68, 16, 16, 26),
                Color.FromArgb(0, 16, 16, 26));
            deskShadow.Freeze();
            dc.DrawEllipse(deskShadow, null, new Point(204.0, 332.0), 184.0, 14.0);

            Pen deskPen = CreatePen(p.DeskOutline, 2.6);
            LinearGradientBrush deskTopBrush = new LinearGradientBrush(p.DeskTopLight, p.DeskTopDark, 90.0);
            deskTopBrush.Freeze();
            dc.DrawGeometry(GetFrozenBrush(p.DeskFront), deskPen, DeskBevelGeometry);
            dc.DrawGeometry(deskTopBrush, deskPen, DeskTopGeometry);

            RotateTransform deskRot = new RotateTransform(-2.3, 205.0, 276.0);
            deskRot.Freeze();
            dc.PushTransform(deskRot);

            Rect padRect = new Rect(26.0, 236.0, 86.0, 78.0);
            dc.DrawRoundedRectangle(
                GetFrozenBrush(p.MousePad),
                CreatePen(Color.FromArgb(145, p.DeskOutline.R, p.DeskOutline.G, p.DeskOutline.B), 1.6),
                padRect, 12.0, 12.0);

            Rect kbRect = new Rect(KbX, KbY, KbW, KbH);
            dc.DrawRoundedRectangle(GetFrozenBrush(Color.FromArgb(35, 0, 0, 0)), null,
                new Rect(KbX + 1.5, KbY + 2.5, KbW, KbH), 7.5, 7.5);
            dc.DrawRoundedRectangle(GetFrozenBrush(p.KeyboardBody), CreatePen(p.DeskOutline, 2.0), kbRect, 7.5, 7.5);

            Rect trayRect = new Rect(KbX + 4.5, KbY + 4.5, KbW - 9.0, KbH - 9.0);
            dc.DrawRoundedRectangle(GetFrozenBrush(p.KeyboardTray), null, trayRect, 4.0, 4.0);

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
                double mirroredUnitX = FullKeyboardModel.TotalUnitsX - (k.X + k.Width);
                double mirroredRow = (FullKeyboardModel.RowCount - 1) - k.Y;

                double kw = Math.Max(4.0, k.Width * unitW - gapX);
                double kh = Math.Max(4.0, rowH - gapY);
                double kx = KbX + KbPadX + mirroredUnitX * unitW + gapX * 0.5;
                double ky = KbY + KbPadY + mirroredRow * rowH + gapY * 0.5;

                bool isModifierStyle = (k.Y == 0 || (k.Width >= 1.2 && k.VkCode != 0x20));
                Color baseCap = isModifierStyle ? p.KeyCapMod : p.KeyCap;
                dc.DrawRoundedRectangle(GetFrozenBrush(baseCap), capBorder, new Rect(kx, ky, kw, kh), 2.2, 2.2);

                if (!string.IsNullOrEmpty(k.Label) && !UseCompactLegends)
                {
                    double fs = (k.Label.Length == 1) ? 6.4 : (k.Label.Length == 2 ? 5.4 : 4.7);
                    FormattedText ft = CreateFormattedTextWithDpi(k.Label, LegendTypeface, fs, p.KeyCapLegend, pixelsPerDip);
                    dc.DrawText(ft, new Point(kx + (kw - ft.Width) * 0.5, ky + (kh - ft.Height) * 0.5 - 0.3));
                }
            }

            dc.Pop();
        }

        private void DrawDeskFullKeyboardAndMouse(DrawingContext dc, ThemePalette p, bool isHandover)
        {
            if (!isHandover)
            {
                EnsureStaticDeskKbCache(p);
                dc.DrawDrawing(_cachedStaticDeskKb);

                dc.PushTransform(new RotateTransform(-2.3, 205.0, 276.0));
                double mx = 69.0 - _mouseCurrX * 15.0;
                double my = 275.0 - _mouseCurrY * 13.0 + _mouseClickPress * 1.8;
                DrawMouse(dc, mx, my, p);

                if (_keyboard.HasActiveGlow)
                {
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
                        if (k.Glow <= 0.005) continue;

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
                                GetFrozenBrush(Color.FromArgb((byte)(k.Glow * 145), p.KeyCapLit.R, p.KeyCapLit.G, p.KeyCapLit.B)),
                                null, halo, 3.0, 3.0);
                        }

                        dc.DrawRoundedRectangle(GetFrozenBrush(fillCol), capBorder, kr, 2.2, 2.2);

                        if (!string.IsNullOrEmpty(k.Label) && (!UseCompactLegends || k.Glow > 0.25))
                        {
                            double fs = (k.Label.Length == 1) ? 6.4 : (k.Label.Length == 2 ? 5.4 : 4.7);
                            if (UseCompactLegends) fs = Math.Min(8.0, fs + 1.2);
                            Color txtCol = ThemePalette.LerpColor(p.KeyCapLegend, p.KeyCapLitText, k.Glow);
                            FormattedText ft = CreateFormattedText(k.Label, LegendTypeface, fs, txtCol);
                            dc.DrawText(ft, new Point(kx + (kw - ft.Width) * 0.5, ky + (kh - ft.Height) * 0.5 - 0.3));
                        }
                    }
                }

                dc.Pop();
                return;
            }

            RadialGradientBrush deskShadow = new RadialGradientBrush(
                Color.FromArgb(68, 16, 16, 26),
                Color.FromArgb(0, 16, 16, 26));
            dc.DrawEllipse(deskShadow, null, new Point(204.0, 332.0), 184.0, 14.0);

            Pen deskPen = CreatePen(p.DeskOutline, 2.6);
            dc.DrawGeometry(GetFrozenBrush(p.DeskFront), deskPen, DeskBevelGeometry);
            dc.DrawGeometry(new LinearGradientBrush(p.DeskTopLight, p.DeskTopDark, 90.0), deskPen, DeskTopGeometry);

            dc.PushTransform(new RotateTransform(-2.3, 205.0, 276.0));

            Rect padRect = new Rect(26.0, 236.0, 86.0, 78.0);
            dc.DrawRoundedRectangle(
                GetFrozenBrush(p.MousePad),
                CreatePen(Color.FromArgb(145, p.DeskOutline.R, p.DeskOutline.G, p.DeskOutline.B), 1.6),
                padRect, 12.0, 12.0);

            double hmx = 69.0 - _mouseCurrX * 15.0;
            double hmy = 275.0 - _mouseCurrY * 13.0 + _mouseClickPress * 1.8;
            DrawMouse(dc, hmx, hmy, p);

            Rect kbRect = new Rect(KbX, KbY, KbW, KbH);
            dc.DrawRoundedRectangle(GetFrozenBrush(Color.FromArgb(35, 0, 0, 0)), null,
                new Rect(KbX + 1.5, KbY + 2.5, KbW, KbH), 7.5, 7.5);
            dc.DrawRoundedRectangle(GetFrozenBrush(p.KeyboardBody), CreatePen(p.DeskOutline, 2.0), kbRect, 7.5, 7.5);

            Rect trayRect = new Rect(KbX + 4.5, KbY + 4.5, KbW - 9.0, KbH - 9.0);
            dc.DrawRoundedRectangle(GetFrozenBrush(p.KeyboardTray), null, trayRect, 4.0, 4.0);

            double hInnerW = KbW - KbPadX * 2.0;
            double hInnerH = KbH - KbPadY * 2.0;
            double hUnitW = hInnerW / FullKeyboardModel.TotalUnitsX;
            double hRowH = hInnerH / FullKeyboardModel.RowCount;
            double hGapX = 1.6;
            double hGapY = 1.8;

            Pen hCapBorder = CreatePen(Color.FromArgb(120, p.DeskOutline.R, p.DeskOutline.G, p.DeskOutline.B), 0.85);
            IList<KeyCapSpec> hKeys = _keyboard.Keys;
            for (int i = 0; i < hKeys.Count; i++)
            {
                KeyCapSpec k = hKeys[i];
                double mirroredUnitX = FullKeyboardModel.TotalUnitsX - (k.X + k.Width);
                double mirroredRow = (FullKeyboardModel.RowCount - 1) - k.Y;

                double kw = Math.Max(4.0, k.Width * hUnitW - hGapX);
                double kh = Math.Max(4.0, hRowH - hGapY);
                double kx = KbX + KbPadX + mirroredUnitX * hUnitW + hGapX * 0.5;
                double ky = KbY + KbPadY + mirroredRow * hRowH + hGapY * 0.5 + k.Glow * 1.1;

                bool isModifierStyle = (k.Y == 0 || (k.Width >= 1.2 && k.VkCode != 0x20));
                Color baseCap = isModifierStyle ? p.KeyCapMod : p.KeyCap;
                Color fillCol = ThemePalette.LerpColor(baseCap, p.KeyCapLit, k.Glow);
                Rect kr = new Rect(kx, ky, kw, kh);

                if (k.Glow > 0.05)
                {
                    Rect halo = new Rect(kx - 1.2, ky - 1.0, kw + 2.4, kh + 2.2);
                    dc.DrawRoundedRectangle(
                        GetFrozenBrush(Color.FromArgb((byte)(k.Glow * 145), p.KeyCapLit.R, p.KeyCapLit.G, p.KeyCapLit.B)),
                        null, halo, 3.0, 3.0);
                }

                dc.DrawRoundedRectangle(GetFrozenBrush(fillCol), hCapBorder, kr, 2.2, 2.2);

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

            dc.DrawRoundedRectangle(GetFrozenBrush(Color.FromArgb(40, 0, 0, 0)), null,
                new Rect(body.X + 1.5, body.Y + 2.5, body.Width, body.Height), 14.0, 14.0);
            dc.DrawRoundedRectangle(GetFrozenBrush(p.MouseBody), outline, body, 14.0, 14.0);

            if (_mouseLeftGlow > 0.02)
            {
                dc.PushOpacity(_mouseLeftGlow * 0.88);
                dc.DrawRoundedRectangle(GetFrozenBrush(p.MouseLit), null, new Rect(mx + 0.5, my + 1.5, 13.0, 17.0), 8.0, 8.0);
                dc.Pop();
            }
            if (_mouseRightGlow > 0.02)
            {
                dc.PushOpacity(_mouseRightGlow * 0.88);
                dc.DrawRoundedRectangle(GetFrozenBrush(p.MouseLit), null, new Rect(mx - 13.5, my + 1.5, 13.0, 17.0), 8.0, 8.0);
                dc.Pop();
            }
            if (_mouseSideGlow > 0.02)
            {
                dc.PushOpacity(_mouseSideGlow);
                dc.DrawRoundedRectangle(GetFrozenBrush(p.MouseLit), null, new Rect(mx + 13.0, my - 5.0, 3.5, 11.0), 1.5, 1.5);
                dc.Pop();
            }

            Pen divPen = CreatePen(Color.FromArgb(140, p.DeskOutline.R, p.DeskOutline.G, p.DeskOutline.B), 1.3);
            dc.DrawLine(divPen, new Point(mx - 14.0, my + 1.5), new Point(mx + 14.0, my + 1.5));
            dc.DrawLine(divPen, new Point(mx, my + 1.5), new Point(mx, my + 19.0));

            Color wheelCol = ThemePalette.LerpColor(p.DeskOutline, p.MouseWheel, _mouseWheelGlow);
            dc.DrawRoundedRectangle(
                GetFrozenBrush(wheelCol),
                null,
                new Rect(mx - 2.3, my + 5.5 - _mouseWheelNudge, 4.6, 8.5),
                2.2, 2.2);
        }

        private void DrawPaws(DrawingContext dc, ThemePalette p, CatVariant variant, bool isWaving, double wavePhase)
        {
            bool isDarkCoat = CatCatalog.IsDarkMood(variant);
            double breath = Math.Sin(_breathPhase) * (1.5 - _sleepBlend * 0.45);

            double catLeftKeyX = KbX + KbPadX + (1.0 - _leftCurrNormX) * (KbW - KbPadX * 2.0);
            double catLeftKeyY = KbY + KbPadY + (1.0 - _leftCurrNormY) * (KbH - KbPadY * 2.0) - 4.0;

            double catRightKeyX = KbX + KbPadX + (1.0 - _rightCurrNormX) * (KbW - KbPadX * 2.0);
            double catRightKeyY = KbY + KbPadY + (1.0 - _rightCurrNormY) * (KbH - KbPadY * 2.0);

            double rightHighFivePop = Math.Sin(_highFiveRightTimer * Math.PI) * 14.0;
            double rightRaisedX = 136.0 + _sleepBlend * 38.0 - _pawGreetRight * 8.0;
            double rightRaisedY = 210.0 + _sleepBlend * 10.0 + breath - _pawGreetRight * 13.0 - rightHighFivePop;

            if (isWaving)
            {
                double waveX = rightRaisedX - 16.0 + Math.Sin(wavePhase) * 10.0;
                double waveY = rightRaisedY - 22.0;
                DrawSinglePaw(dc, waveX, waveY, -28.0 + Math.Sin(wavePhase) * 20.0, p, isDarkCoat, true);
            }
            else
            {
                double rightArc = Math.Sin(Clamp(_rightPawDown, 0.0, 1.0) * Math.PI) * (_rightHeavyTap ? 15.0 : 9.5);
                double kbX = Lerp(rightRaisedX, catRightKeyX, _rightPawDown);
                double kbY = Lerp(rightRaisedY, catRightKeyY, _rightPawDown) - rightArc * (1.0 - _mouseModeBlend);
                double kbRot = Lerp(-18.0 - _pawGreetRight * 14.0 + Math.Sin(_elapsed * 12.0) * _pawGreetRight * 6.0, 6.0, _rightPawDown);

                double mouseWorldX = 68.0 - _mouseCurrX * 15.0;
                double mouseWorldY = 278.0 - _mouseCurrY * 13.0 + _mouseClickPress * 4.5;
                double mouseRot = 8.0 - _mouseCurrX * 7.0;

                double rx = Lerp(kbX, mouseWorldX, _mouseModeBlend);
                double ry = Lerp(kbY, mouseWorldY, _mouseModeBlend);
                double rRot = Lerp(kbRot, mouseRot, _mouseModeBlend);
                bool showRightBeans = (_mouseModeBlend < 0.35 && _rightPawDown < 0.45) || _pawGreetRight > 0.35;

                DrawSinglePaw(dc, rx, ry, rRot, p, isDarkCoat, showRightBeans && _sleepBlend < 0.55,
                    Lerp(_rightPawDown + _rightImpact * 0.35, _mouseClickPress, _mouseModeBlend));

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

            double leftHighFivePop = Math.Sin(_highFiveLeftTimer * Math.PI) * 14.0;
            double leftRaisedX = 266.0 - _sleepBlend * 43.0 + _pawGreetLeft * 8.0;
            double leftRaisedY = 208.0 + _sleepBlend * 11.0 + breath - _pawGreetLeft * 13.0 - leftHighFivePop;

            double leftArc = Math.Sin(Clamp(_leftPawDown, 0.0, 1.0) * Math.PI) * (_leftHeavyTap ? 15.0 : 9.5);
            double lx = Lerp(leftRaisedX, catLeftKeyX, _leftPawDown);
            double ly = Lerp(leftRaisedY, catLeftKeyY, _leftPawDown) - leftArc;
            double lRot = Lerp(18.0 + _pawGreetLeft * 14.0 - Math.Sin(_elapsed * 12.0) * _pawGreetLeft * 6.0, -6.0, _leftPawDown);
            DrawSinglePaw(dc, lx, ly, lRot, p, isDarkCoat, (_leftPawDown < 0.45 || _pawGreetLeft > 0.35) && _sleepBlend < 0.55, _leftPawDown + _leftImpact * 0.35);

            if (_leftSparkTimer > 0.0)
            {
                double sx = (_highFiveLeftTimer > 0.2) ? leftRaisedX : catLeftKeyX;
                double sy = (_highFiveLeftTimer > 0.2) ? (leftRaisedY - 4.0) : (catLeftKeyY + 10.0);
                DrawTapSpark(dc, sx, sy, _leftSparkTimer / 0.14, p.AccentSpark);
            }
        }

        private void DrawSinglePaw(DrawingContext dc, double cx, double cy, double angle, ThemePalette p, bool isDarkCoat, bool showBeans, double press = 0)
        {
            double squash = Clamp(press, 0.0, 1.35);
            dc.PushTransform(new RotateTransform(angle, cx, cy));
            dc.PushTransform(new ScaleTransform(1.0 + 0.09 * squash, 1.0 - 0.16 * squash, cx, cy + 10));

            LinearGradientBrush pawBrush = new LinearGradientBrush(p.PawTip, p.PawWrist, showBeans ? 90.0 : 270.0);
            Pen outline = CreatePen(p.Outline, 2.8);

            if (isDarkCoat)
            {
                dc.DrawEllipse(null, CreatePen(p.FurRim, 4.4), new Point(cx, cy), 15.8, 13.4);
            }

            dc.DrawEllipse(pawBrush, outline, new Point(cx, cy), 15.8, 13.4);

            if (showBeans)
            {
                Brush pad = GetFrozenBrush(p.PawPad);
                dc.DrawEllipse(pad, null, new Point(cx, cy + 2.4), 5.6, 4.2);
                dc.DrawEllipse(pad, null, new Point(cx - 6.2, cy - 3.2), 2.5, 2.9);
                dc.DrawEllipse(pad, null, new Point(cx, cy - 5.4), 2.5, 3.0);
                dc.DrawEllipse(pad, null, new Point(cx + 6.2, cy - 3.2), 2.5, 2.9);
            }
            else
            {
                dc.DrawEllipse(GetFrozenBrush(Color.FromArgb(72, p.FurLight.R, p.FurLight.G, p.FurLight.B)), null,
                    new Point(cx - 3.0, cy - 4.0), 6.5, 3.6);
                Pen dimple = CreatePen(isDarkCoat ? p.DeskOutline : p.Outline, 1.9);
                dc.DrawLine(dimple, new Point(cx - 4.8, cy + 6.5), new Point(cx - 4.8, cy + 11.4));
                dc.DrawLine(dimple, new Point(cx + 4.8, cy + 6.5), new Point(cx + 4.8, cy + 11.4));
            }

            dc.Pop();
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
                GetFrozenBrush(p.BubblePrivacyBg),
                CreatePen(p.BubblePrivacyBorder, 1.6),
                badge, 11.0, 11.0);

            FormattedText ft = CreateFormattedText("隐私中", BubbleTypeface, 10.5, p.BubbleText);
            dc.DrawText(ft, new Point(badge.X + (badge.Width - ft.Width) / 2.0, badge.Y + (badge.Height - ft.Height) / 2.0));
        }

        private void DrawStatsPill(DrawingContext dc, ThemePalette p, double alpha)
        {
            bool isDark = CatCatalog.IsDarkMood(_activeVariant);
            Color pillBg = isDark
                ? Color.FromArgb(220, 28, 27, 24)
                : Color.FromArgb(228, 250, 249, 245);
            Color pillBorder = isDark
                ? Color.FromArgb(180, 74, 70, 62)
                : Color.FromArgb(200, 214, 206, 196);
            Color txtCol = isDark
                ? Color.FromRgb(245, 243, 238)
                : Color.FromRgb(42, 40, 36);
            Color accentCol = Color.FromRgb(204, 120, 92);

            string text = (CurrentWpm > 0)
                ? string.Format("{0:N0} · {1} WPM", TodayKeystrokes, CurrentWpm)
                : string.Format("{0:N0}", TodayKeystrokes);

            FormattedText ft = CreateFormattedText(text, HudTypeface, 10.2, txtCol);
            double pw = Math.Max(46.0, ft.Width + 24.0);
            double ph = 20.0;
            double px = 394.0 - pw;
            double py = 128.0;

            dc.PushOpacity(Clamp(alpha * 0.92, 0.0, 1.0));
            Rect r = new Rect(px, py, pw, ph);
            dc.DrawRoundedRectangle(GetFrozenBrush(pillBg), CreatePen(pillBorder, 1.2), r, 10.0, 10.0);
            dc.DrawEllipse(GetFrozenBrush(accentCol), null, new Point(px + 9.5, py + ph * 0.5), 3.0, 3.0);
            dc.DrawText(ft, new Point(px + 16.5, py + (ph - ft.Height) * 0.5 - 0.3));
            dc.Pop();
        }

        private void DrawHoverToolbar(DrawingContext dc, ThemePalette p, double alpha)
        {
            bool isDark = CatCatalog.IsDarkMood(_activeVariant);
            Color barBg = isDark
                ? Color.FromArgb(236, 26, 25, 22)
                : Color.FromArgb(242, 250, 249, 245);
            Color barBorder = isDark
                ? Color.FromRgb(70, 66, 60)
                : Color.FromRgb(220, 212, 202);
            Color iconNormal = isDark
                ? Color.FromRgb(234, 230, 222)
                : Color.FromRgb(56, 52, 48);
            Color accent = Color.FromRgb(204, 120, 92);
            Color hoverCircle = isDark
                ? Color.FromArgb(46, 255, 255, 255)
                : Color.FromArgb(28, 20, 20, 19);

            dc.PushOpacity(Clamp(alpha, 0.0, 1.0));

            double slideY = (1.0 - alpha) * 4.0;
            dc.PushTransform(new TranslateTransform(0.0, slideY));

            Rect barRect = new Rect(TbX, TbY, TbW, TbH);
            dc.DrawRoundedRectangle(GetFrozenBrush(Color.FromArgb(46, 0, 0, 0)), null,
                new Rect(TbX, TbY + 2.0, TbW, TbH), 13.0, 13.0);
            dc.DrawRoundedRectangle(GetFrozenBrush(barBg), CreatePen(barBorder, 1.3), barRect, 13.0, 13.0);

            WidgetToolbarAction[] actions = new WidgetToolbarAction[]
            {
                WidgetToolbarAction.NextCat,
                WidgetToolbarAction.ToggleSound,
                WidgetToolbarAction.TogglePrivacy,
                WidgetToolbarAction.ToggleLock,
                WidgetToolbarAction.OpenSettings
            };

            double cy = TbY + TbH * 0.5;
            for (int i = 0; i < actions.Length; i++)
            {
                WidgetToolbarAction act = actions[i];
                double cx = TbBtnStartX + i * TbBtnStep;
                bool isHover = (_hoveredToolbarAction == act);
                bool isActive =
                    (act == WidgetToolbarAction.ToggleSound && !IsSoundEnabled) ||
                    (act == WidgetToolbarAction.TogglePrivacy && IsPrivacyActive) ||
                    (act == WidgetToolbarAction.ToggleLock && IsLockedClickThrough);

                if (isHover)
                {
                    dc.DrawEllipse(GetFrozenBrush(hoverCircle), null, new Point(cx, cy), 10.5, 10.5);
                }

                Color strokeCol = isActive ? accent : iconNormal;
                DrawToolbarGlyph(dc, act, cx, cy, strokeCol, isActive);
            }

            // Crisp micro-tooltip above hovered button or Alt-drag banner
            string tip = null;
            double tipCenterX = 205.0;
            if (IsAltTempUnlockActive && _hoveredToolbarAction == WidgetToolbarAction.None)
            {
                tip = "松开 Alt 恢复锁定";
            }
            else if (_hoveredToolbarAction != WidgetToolbarAction.None)
            {
                int idx = (int)_hoveredToolbarAction - 1;
                tipCenterX = TbBtnStartX + idx * TbBtnStep;
                switch (_hoveredToolbarAction)
                {
                    case WidgetToolbarAction.NextCat: tip = "切换猫猫"; break;
                    case WidgetToolbarAction.ToggleSound: tip = IsSoundEnabled ? "静音" : "开启音效"; break;
                    case WidgetToolbarAction.TogglePrivacy: tip = IsPrivacyActive ? "关闭隐私" : "隐私模式"; break;
                    case WidgetToolbarAction.ToggleLock: tip = IsLockedClickThrough ? "解锁位置" : "锁定穿透"; break;
                    case WidgetToolbarAction.OpenSettings: tip = "设置"; break;
                }
            }

            if (!string.IsNullOrEmpty(tip))
            {
                FormattedText ft = CreateFormattedText(tip, HudTypeface, 9.6,
                    isDark ? Color.FromRgb(250, 249, 245) : Color.FromRgb(250, 249, 245));
                double tw = ft.Width + 14.0;
                double th = 18.0;
                double tx = Clamp(tipCenterX - tw * 0.5, 16.0, LogicalWidth - tw - 16.0);
                double ty = TbY - th - 5.0;
                dc.DrawRoundedRectangle(GetFrozenBrush(Color.FromArgb(228, 24, 23, 21)), null,
                    new Rect(tx, ty, tw, th), 9.0, 9.0);
                dc.DrawText(ft, new Point(tx + 7.0, ty + (th - ft.Height) * 0.5 - 0.2));
            }

            dc.Pop();
            dc.Pop();
        }

        private void DrawToolbarGlyph(DrawingContext dc, WidgetToolbarAction action, double cx, double cy, Color col, bool active)
        {
            Pen pen = CreatePen(col, 1.5);
            Brush brush = GetFrozenBrush(col);

            switch (action)
            {
                case WidgetToolbarAction.NextCat:
                    // Minimal cat head silhouette glyph
                    PathGeometry cat = new PathGeometry();
                    cat.Figures.Add(new PathFigure(new Point(cx - 5.0, cy - 1.5), new PathSegment[]
                    {
                        new LineSegment(new Point(cx - 5.5, cy - 5.5), true),
                        new LineSegment(new Point(cx - 2.0, cy - 3.5), true),
                        new LineSegment(new Point(cx + 2.0, cy - 3.5), true),
                        new LineSegment(new Point(cx + 5.5, cy - 5.5), true),
                        new LineSegment(new Point(cx + 5.0, cy - 1.5), true),
                        new QuadraticBezierSegment(new Point(cx + 6.0, cy + 5.0), new Point(cx, cy + 5.2), true),
                        new QuadraticBezierSegment(new Point(cx - 6.0, cy + 5.0), new Point(cx - 5.0, cy - 1.5), true)
                    }, true));
                    dc.DrawGeometry(null, pen, cat);
                    dc.DrawEllipse(brush, null, new Point(cx - 2.0, cy + 0.5), 0.9, 0.9);
                    dc.DrawEllipse(brush, null, new Point(cx + 2.0, cy + 0.5), 0.9, 0.9);
                    break;

                case WidgetToolbarAction.ToggleSound:
                    // Speaker + waves or mute slash
                    PathGeometry spk = new PathGeometry();
                    spk.Figures.Add(new PathFigure(new Point(cx - 5.5, cy - 2.0), new PathSegment[]
                    {
                        new LineSegment(new Point(cx - 2.5, cy - 2.0), true),
                        new LineSegment(new Point(cx + 1.0, cy - 5.0), true),
                        new LineSegment(new Point(cx + 1.0, cy + 5.0), true),
                        new LineSegment(new Point(cx - 2.5, cy + 2.0), true),
                        new LineSegment(new Point(cx - 5.5, cy + 2.0), true)
                    }, true));
                    dc.DrawGeometry(null, pen, spk);
                    if (active)
                    {
                        dc.DrawLine(pen, new Point(cx + 3.0, cy - 2.5), new Point(cx + 6.5, cy + 2.5));
                        dc.DrawLine(pen, new Point(cx + 6.5, cy - 2.5), new Point(cx + 3.0, cy + 2.5));
                    }
                    else
                    {
                        DrawArcCurve(dc, pen, cx + 3.2, cy - 2.5, cx + 5.2, cy, cx + 3.2, cy + 2.5);
                        DrawArcCurve(dc, pen, cx + 5.0, cy - 4.4, cx + 7.6, cy, cx + 5.0, cy + 4.4);
                    }
                    break;

                case WidgetToolbarAction.TogglePrivacy:
                    // Eye icon (+ slash when privacy active)
                    DrawArcCurve(dc, pen, cx - 6.2, cy, cx, cy - 5.8, cx + 6.2, cy);
                    DrawArcCurve(dc, pen, cx - 6.2, cy, cx, cy + 5.8, cx + 6.2, cy);
                    dc.DrawEllipse(brush, null, new Point(cx, cy), 1.8, 1.8);
                    if (active)
                    {
                        dc.DrawLine(pen, new Point(cx - 5.5, cy + 4.8), new Point(cx + 5.5, cy - 4.8));
                    }
                    break;

                case WidgetToolbarAction.ToggleLock:
                    // Padlock icon
                    dc.DrawRoundedRectangle(null, pen, new Rect(cx - 4.5, cy - 0.5, 9.0, 6.2), 1.6, 1.6);
                    if (active)
                    {
                        DrawArcCurve(dc, pen, cx - 2.8, cy - 0.5, cx, cy - 6.8, cx + 2.8, cy - 0.5);
                    }
                    else
                    {
                        DrawArcCurve(dc, pen, cx - 2.8, cy - 0.5, cx - 0.5, cy - 6.8, cx + 2.8, cy - 3.6);
                    }
                    break;

                case WidgetToolbarAction.OpenSettings:
                    // Crisp 6-spoke gear icon
                    dc.DrawEllipse(null, pen, new Point(cx, cy), 3.0, 3.0);
                    for (int k = 0; k < 6; k++)
                    {
                        double a = k * (Math.PI / 3.0);
                        dc.DrawLine(pen,
                            new Point(cx + Math.Cos(a) * 3.6, cy + Math.Sin(a) * 3.6),
                            new Point(cx + Math.Cos(a) * 5.6, cy + Math.Sin(a) * 5.6));
                    }
                    break;
            }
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
                else if (progress > 0.72)
                    opacity = 1.0 - (progress - 0.72) / 0.28;
                opacity = Clamp(opacity, 0.0, 1.0);

                double scale = 1.0;
                if (b.PopTimer > 0.0)
                {
                    double pt = b.PopTimer / 0.20;
                    scale = 1.0 + Math.Sin(pt * Math.PI) * 0.14;
                }

                Color bg = p.BubbleBg;
                Color border = p.BubbleBorder;
                if (b.Kind == BubbleKind.Mouse) { bg = p.BubbleMouseBg; border = p.BubbleMouseBorder; }
                else if (b.Kind == BubbleKind.Shift) { bg = p.BubbleShiftBg; border = p.BubbleShiftBorder; }
                else if (b.Kind == BubbleKind.Privacy || b.Kind == BubbleKind.MaskedInput) { bg = p.BubblePrivacyBg; border = p.BubblePrivacyBorder; }
                else if (b.Kind == BubbleKind.Interact) { bg = p.BubbleInteractBg; border = p.BubbleInteractBorder; }
                else if (b.Kind == BubbleKind.Reminder) { bg = p.BubbleReminderBg; border = p.BubbleReminderBorder; }

                string text = b.DisplayText;
                double fontSize = (b.Kind == BubbleKind.Shift) ? 13.0 : (b.Kind == BubbleKind.Reminder ? 11.8 : 12.5);
                FormattedText ft = CreateFormattedText(text, BubbleTypeface, fontSize, p.BubbleText);

                double iconSpace = (b.Kind == BubbleKind.Mouse || b.Kind == BubbleKind.Interact) ? 16.0 : 0.0;
                double padX = 12.0;
                double padY = 5.5;
                double bw = Math.Max(38.0, ft.Width + padX * 2.0 + iconSpace);
                double bh = ft.Height + padY * 2.0;

                double cx = 202.0 + b.AnchorOffsetX;
                if (cx - bw / 2.0 < 8.0) cx = 8.0 + bw / 2.0;
                if (cx + bw / 2.0 > LogicalWidth - 8.0) cx = LogicalWidth - 8.0 - bw / 2.0;
                double cy = b.CurrentY;

                dc.PushOpacity(opacity);
                dc.PushTransform(new ScaleTransform(scale, scale, cx, cy));

                Rect rect = new Rect(cx - bw / 2.0, cy - bh / 2.0, bw, bh);

                Rect shadowRect = new Rect(rect.X + 1.5, rect.Y + 2.5, rect.Width, rect.Height);
                dc.DrawRoundedRectangle(GetFrozenBrush(Color.FromArgb(42, 0, 0, 0)), null, shadowRect, 13.0, 13.0);

                dc.DrawRoundedRectangle(GetFrozenBrush(bg), CreatePen(border, 2.0), rect, 13.0, 13.0);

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
                    dc.DrawGeometry(GetFrozenBrush(bg), CreatePen(border, 2.0), tail);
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
                    DrawHeartShape(dc, pt.X, pt.Y, pt.Size * scale, pt.Color);
                else if (pt.Kind == ParticleKind.Sparkle)
                    DrawFourPointStar(dc, new Point(pt.X, pt.Y), pt.Size * scale, pt.Color);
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
            dc.DrawGeometry(GetFrozenBrush(color), CreatePen(Color.FromArgb(140, 255, 255, 255), 0.7), geo);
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
            dc.DrawGeometry(GetFrozenBrush(color), null, star);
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

        private SolidColorBrush GetFrozenBrush(Color color)
        {
            uint key = ((uint)color.A << 24) | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
            SolidColorBrush brush;
            if (_brushCache.TryGetValue(key, out brush))
            {
                return brush;
            }
            if (_brushCache.Count >= 512)
            {
                _brushCache.Clear();
            }
            brush = new SolidColorBrush(color);
            brush.Freeze();
            _brushCache[key] = brush;
            return brush;
        }

        private Pen CreatePen(Color color, double thickness)
        {
            int tenths = (int)Math.Round(thickness * 10.0);
            if (tenths < 1) tenths = 1;
            uint argb = ((uint)color.A << 24) | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
            ulong key = ((ulong)argb << 32) | (uint)tenths;
            Pen pen;
            if (_penCache.TryGetValue(key, out pen))
            {
                return pen;
            }
            if (_penCache.Count >= 512)
            {
                _penCache.Clear();
            }
            pen = new Pen(GetFrozenBrush(color), thickness);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.LineJoin = PenLineJoin.Round;
            pen.Freeze();
            _penCache[key] = pen;
            return pen;
        }

        private FormattedText CreateFormattedText(string text, Typeface typeface, double fontSize, Color color)
        {
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if (pixelsPerDip <= 0.0) pixelsPerDip = 1.0;
            return CreateFormattedTextWithDpi(text, typeface, fontSize, color, pixelsPerDip);
        }

        private FormattedText CreateFormattedTextWithDpi(string text, Typeface typeface, double fontSize, Color color, double pixelsPerDip)
        {
            return new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                GetFrozenBrush(color),
                pixelsPerDip);
        }

        private static double Lerp(double a, double b, double t)
        {
            return a + (b - a) * t;
        }

        private static double Damp(double current, double target, double lambda, double dt)
        {
            return Lerp(current, target, 1.0 - Math.Exp(-lambda * dt));
        }

        private static void StepSpring(ref double value, ref double velocity, double target, double stiffness, double damping, double dt)
        {
            int steps = (dt > 0.022) ? 2 : 1;
            double subDt = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                double accel = stiffness * (target - value) - damping * velocity;
                velocity += accel * subDt;
                value += velocity * subDt;
            }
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
