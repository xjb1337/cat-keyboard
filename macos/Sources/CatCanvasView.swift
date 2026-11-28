import AppKit
import CoreGraphics
import Carbon.HIToolbox

enum WidgetToolbarAction: Int {
    case none = 0
    case nextCat = 1
    case toggleSound = 2
    case togglePrivacy = 3
    case toggleLock = 4
    case openSettings = 5
}

enum BubbleKind {
    case input
    case privacy
    case shift
    case reminder
}

private struct BubbleItem {
    var text: String
    var kind: BubbleKind
    var age: Double = 0
    var maxAge: Double
    var popTimer: Double = 0.20
    var offsetX: Double = 0
}

private struct CatParticle {
    var isHeart: Bool
    var x: Double
    var y: Double
    var vx: Double
    var vy: Double
    var age: Double = 0
    var life: Double
    var size: Double
    var color: NSColor
    var phase: Double
}

final class CatCanvasView: NSView {
    static let logicalWidth: CGFloat = 400.0
    static let logicalHeight: CGFloat = 380.0
    static let peekLogicalWidth: CGFloat = 76.0
    static let peekLogicalHeight: CGFloat = 132.0

    private let kbX: CGFloat = 104.0
    private let kbY: CGFloat = 224.0
    private let kbW: CGFloat = 276.0
    private let kbH: CGFloat = 108.0
    private let kbPadX: CGFloat = 7.0
    private let kbPadY: CGFloat = 7.0

    let keyboard = FullKeyboardModel()

    private(set) var activeVariant: CatVariant = .white
    private var fromVariant: CatVariant = .white
    private(set) var targetVariant: CatVariant = .white
    private var isHandoverActive = false
    private var handoverTimer: Double = 0
    private var handoverBubbleShown = false
    private let handoverDuration: Double = 2.2

    // Public render configuration
    var keyboardTheme: KeyboardThemeKind = .auto
    var outfitForVariant: (CatVariant) -> CatOutfit = { _ in CatOutfit() }
    var statsOverlayMode: StatsOverlayMode = .smartHover
    var isDayAmbient: Bool = true
    var isPrivacyActive = false {
        didSet {
            guard isPrivacyActive && !oldValue else { return }
            clearInputBubbles()
            for key in keyboard.keys {
                key.isHeld = false
                key.glow = 0
            }
            leftPawHold = 0
            rightPawHold = 0
            leftPawDown = 0
            rightPawDown = 0
            leftTargetNormX = 0.25
            leftTargetNormY = 0.50
            leftCurrNormX = 0.25
            leftCurrNormY = 0.50
            rightTargetNormX = 0.72
            rightTargetNormY = 0.50
            rightCurrNormX = 0.72
            rightCurrNormY = 0.50
            leftImpact = 0
            rightImpact = 0
            leftHeavyTap = false
            rightHeavyTap = false
            leftSparkTimer = 0
            rightSparkTimer = 0
            altPawToggle = false
            typingActivityTimer = 0
            recentPressTimes.removeAll()
            excitement = 0
            focusBlend = 0
            typingSway = 0
            deskJolt = 0
            headBounceY = 0
            headBounceVel = 0
            bodySquash = 0
            bodySquashVel = 0
            headTiltSpring = 0
            headTiltVel = 0
            leftEarAngle = 0
            leftEarVel = 0
            rightEarAngle = 0
            rightEarVel = 0
            needsDisplay = true
        }
    }
    var isSoundEnabled: Bool = true
    var isLockedClickThrough: Bool = false
    var isAltTempUnlockActive: Bool = false
    var useCompactLegends: Bool = false
    var todayKeystrokes: Int = 0
    var currentWpm: Int = 0

    // Callbacks
    var onSoundRequested: ((CatSoundEffect) -> Void)?
    var onMeowRequested: ((CatVariant) -> Void)?
    var onPetInteraction: (() -> Void)?
    var onToolbarAction: ((WidgetToolbarAction) -> Void)?
    var onDragFinished: (() -> Void)?
    var onDockedDragMove: ((CGFloat, CGFloat) -> Void)?
    var onDockedDragEnd: ((Bool) -> Void)?
    var onRequestContextMenu: ((NSEvent) -> Void)?

    // Edge-docked peeking state
    var dockSide: EdgeDockSide = .none {
        didSet {
            guard dockSide != oldValue else { return }
            peekHoverBlend = 0
            isPeekHovered = false
            peekPullOffset = 0
            if dockSide != .none {
                isSleeping = false
                sleepBlend = 0
                idleSeconds = 0
                drowsyBlend = 0
                yawnTimer = 0
                blepTimer = 0
                idleLookTimer = 0
                for key in keyboard.keys {
                    key.isHeld = false
                    key.glow = 0
                }
                clearInputBubbles()
            }
            needsDisplay = true
        }
    }
    private var _peekPullOffset: Double = 0
    var peekPullOffset: Double {
        get { _peekPullOffset }
        set { _peekPullOffset = clamp(newValue, 0.0, 14.0) }
    }
    private var peekHoverBlend: Double = 0
    private var isPeekHovered: Bool = false
    private var popOutBounce: Double = 0

    // Animation state (using continuous integrated breathPhase + C1 smooth wake curve)
    private var elapsed: Double = 0
    private var breathPhase: Double = 0
    private var idleSeconds: Double = 0
    private(set) var isSleeping: Bool = false
    private var sleepBlend: Double = 0
    private var wakeBounce: Double = 0
    private var wakeStrength: Double = 0

    private var blinkCountdown: Double = 2.6
    private var blinkProgress: Double = 0
    private var earTwitchCountdown: Double = 4.0
    private var leftEarAngle: Double = 0
    private var leftEarVel: Double = 0
    private var rightEarAngle: Double = 0
    private var rightEarVel: Double = 0

    private var leftPawDown: Double = 0
    private var rightPawDown: Double = 0
    private var leftPawHold: Double = 0
    private var rightPawHold: Double = 0
    private var leftTargetNormX: Double = 0.25
    private var leftTargetNormY: Double = 0.50
    private var leftCurrNormX: Double = 0.25
    private var leftCurrNormY: Double = 0.50
    private var leftImpact: Double = 0
    private var leftHeavyTap: Bool = false
    private var rightTargetNormX: Double = 0.72
    private var rightTargetNormY: Double = 0.50
    private var rightCurrNormX: Double = 0.72
    private var rightCurrNormY: Double = 0.50
    private var rightImpact: Double = 0
    private var rightHeavyTap: Bool = false
    private var altPawToggle: Bool = false
    private var leftSparkTimer: Double = 0
    private var rightSparkTimer: Double = 0

    private var mouseActivityTimer: Double = 0
    private var mouseModeBlend: Double = 0
    private var mouseTargetX: Double = 0
    private var mouseTargetY: Double = 0
    private var mouseCurrX: Double = 0
    private var mouseCurrY: Double = 0
    private var mouseClickPress: Double = 0
    private var mouseWheelNudge: Double = 0

    private var recentPressTimes: [Double] = []
    private var excitement: Double = 0
    private var focusBlend: Double = 0
    private var typingSway: Double = 0
    private var deskJolt: Double = 0

    // Second-order body & head springs
    private var headBounceY: Double = 0
    private var headBounceVel: Double = 0
    private var headTiltSpring: Double = 0
    private var headTiltVel: Double = 0
    private var bodySquash: Double = 0
    private var bodySquashVel: Double = 0

    // Tail, drowsy/yawn transition & idle curiosity micro-actions
    private var tailPhase: Double = 0
    private var drowsyBlend: Double = 0
    private var yawnTimer: Double = 0
    private let yawnDuration: Double = 1.9
    private var hasYawnedThisIdle: Bool = false
    private var idleActionCooldown: Double = 5.0
    private var idleLookTimer: Double = 0
    private var idleLookDir: Double = 0
    private var blepTimer: Double = 0
    private var staggerEarTimer: Double = 0
    private var staggerEarSide: Int = 0

    // Petting & hover HUD state
    private var petIntensity: Double = 0
    private var noseBoopTimer: Double = 0
    private var cursorGazeX: Double = 0
    private var cursorGazeY: Double = 0
    private var cursorNearBlend: Double = 0
    private var isCursorInside: Bool = false
    private var toolbarBlend: Double = 0
    private var hoveredToolbarAction: WidgetToolbarAction = .none
    private var statsPillBlend: Double = 0
    private var typingActivityTimer: Double = 0

    private var bubbles: [BubbleItem] = []
    private var particles: [CatParticle] = []

    // Window dragging state
    private var isDraggingWindow = false
    private var dragStartScreenPoint = NSPoint.zero
    private var dragStartWindowOrigin = NSPoint.zero
    private var mouseDownLocalPoint = NSPoint.zero

    var canThrottleFrameRate: Bool {
        if dockSide != .none {
            return !isPeekHovered &&
                peekHoverBlend < 0.01 &&
                peekPullOffset < 0.1 &&
                blinkProgress <= 0.0 &&
                abs(leftEarAngle) < 0.5 &&
                abs(rightEarAngle) < 0.5
        }

        return isSleeping &&
            sleepBlend > 0.985 &&
            !isHandoverActive &&
            particles.isEmpty &&
            bubbles.isEmpty &&
            leftPawDown < 0.01 &&
            rightPawDown < 0.01 &&
            mouseModeBlend < 0.01 &&
            (toolbarBlend < 0.01 || toolbarBlend > 0.99) &&
            wakeBounce <= 0.0 &&
            petIntensity < 0.01 &&
            !keyboard.hasActiveGlow &&
            noseBoopTimer <= 0.0 &&
            yawnTimer <= 0.0 &&
            deskJolt < 0.01 &&
            drowsyBlend < 0.01 &&
            blepTimer <= 0.0 &&
            idleLookTimer <= 0.0 &&
            abs(headBounceY) < 0.15 &&
            abs(headBounceVel) < 0.8 &&
            abs(bodySquash) < 0.005 &&
            abs(bodySquashVel) < 0.05 &&
            abs(leftEarAngle) < 0.6 &&
            abs(leftEarVel) < 1.5 &&
            abs(rightEarAngle) < 0.6 &&
            abs(rightEarVel) < 1.5 &&
            leftImpact < 0.01 &&
            rightImpact < 0.01
    }

    override var isFlipped: Bool { true }

    override init(frame frameRect: NSRect) {
        super.init(frame: frameRect)
        wantsLayer = true
        layer?.backgroundColor = NSColor.clear.cgColor
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) has not been implemented")
    }

    func setInitialVariant(_ variant: CatVariant) {
        activeVariant = variant
        fromVariant = variant
        targetVariant = variant
        isHandoverActive = false
        handoverTimer = 0
        needsDisplay = true
    }

    func startShiftHandover(to target: CatVariant, forceReplay: Bool) {
        if !forceReplay && target == targetVariant { return }
        fromVariant = activeVariant
        targetVariant = target
        isHandoverActive = true
        handoverTimer = 0
        handoverBubbleShown = false
        wakeUp()
    }

    func showBubble(_ text: String, kind: BubbleKind) {
        if kind == .input && bubbles.count >= 4 {
            bubbles.removeFirst()
        }
        let maxAge: Double
        switch kind {
        case .input: maxAge = 1.6
        case .privacy: maxAge = 2.6
        case .shift: maxAge = 3.2
        case .reminder: maxAge = 5.6
        }
        let offsetX = (kind == .input) ? Double.random(in: -26.0...26.0) : 0.0
        bubbles.append(BubbleItem(text: text, kind: kind, age: 0, maxAge: maxAge, popTimer: 0.20, offsetX: offsetX))
    }

    func clearInputBubbles() {
        bubbles.removeAll { $0.kind == .input }
    }

    func triggerRestReminder(minutes: Int) {
        wakeUp()
        wakeStrength = 0.75
        wakeBounce = 1.0
        showBubble("☕ 已连续活跃 \(minutes) 分钟，伸个懒腰休息一下吧~", kind: .reminder)
        spawnParticle(isHeart: true, x: 184, y: 134, vx: -18, vy: -34, life: 1.3, size: 7.2, color: NSColor(srgbRed: 0.80, green: 0.47, blue: 0.36, alpha: 1))
        spawnParticle(isHeart: false, x: 222, y: 130, vx: 16, vy: -36, life: 1.2, size: 6.0, color: NSColor(srgbRed: 0.91, green: 0.65, blue: 0.35, alpha: 1))
        onSoundRequested?(.restChime)
    }

    func onKeyDown(keyCode: Int?) {
        wakeUp()
        typingActivityTimer = 3.5
        recentPressTimes.append(elapsed)

        var normX = 0.5
        var normY = 0.5
        var side = PawSide.either
        var isHeavy = false
        if !isPrivacyActive, let code = keyCode {
            side = MacKeyFormatter.pawSide(for: code)
            isHeavy = (code == kVK_Return || code == kVK_ANSI_KeypadEnter || code == kVK_Space)
            if let pos = keyboard.onKeyDown(code) {
                normX = pos.normX
                normY = pos.normY
            }
        }

        if side == .either {
            if mouseActivityTimer > 0.15 {
                side = .left
            } else {
                altPawToggle.toggle()
                side = altPawToggle ? .left : .right
            }
            normX = (side == .left) ? 0.36 : 0.56
            normY = 0.90
        }

        if side == .left {
            leftTargetNormX = clamp(normX, 0.04, 0.52)
            leftTargetNormY = clamp(normY, 0.08, 0.94)
            leftHeavyTap = isHeavy
            leftPawDown = max(leftPawDown, 0.35)
            leftPawHold = isHeavy ? 0.13 : 0.10
            leftImpact = isHeavy ? 1.0 : 0.65
            leftSparkTimer = 0.14
        } else {
            mouseActivityTimer = 0
            rightTargetNormX = clamp(normX, 0.48, 0.96)
            rightTargetNormY = clamp(normY, 0.08, 0.94)
            rightHeavyTap = isHeavy
            rightPawDown = max(rightPawDown, 0.35)
            rightPawHold = isHeavy ? 0.13 : 0.10
            rightImpact = isHeavy ? 1.0 : 0.65
            rightSparkTimer = 0.14
        }

        headBounceVel += isHeavy ? 52.0 : 24.0
        bodySquashVel += isHeavy ? 0.62 : 0.24
        typingSway = (side == .left) ? -1.0 : 1.0
        if isHeavy {
            let isReturn = !isPrivacyActive && (keyCode == kVK_Return || keyCode == kVK_ANSI_KeypadEnter)
            deskJolt = max(deskJolt, isReturn ? 1.0 : 0.65)
            leftEarVel -= 42.0
            rightEarVel += 42.0
        }
    }

    func onKeyUp(keyCode: Int) {
        keyboard.onKeyUp(keyCode)
    }

    func onMouseMove(normX: Double, normY: Double) {
        let tx = clamp(normX, -1.0, 1.0)
        let ty = clamp(normY, -1.0, 1.0)
        let threshold = isSleeping ? 0.045 : 0.015
        if abs(tx - mouseTargetX) > threshold || abs(ty - mouseTargetY) > threshold {
            mouseTargetX = tx
            mouseTargetY = ty
            wakeUp()
            mouseActivityTimer = 2.0
        }
    }

    func onMouseButtonDown() {
        wakeUp()
        typingActivityTimer = 3.0
        recentPressTimes.append(elapsed)
        mouseActivityTimer = 2.4
        mouseClickPress = 1.0
        rightSparkTimer = 0.14
        headBounceVel += 16.0
        bodySquashVel += 0.16
    }

    func onMouseScroll(delta: Int) {
        wakeUp()
        mouseActivityTimer = 2.0
        mouseWheelNudge = delta > 0 ? -3.0 : 3.0
        mouseClickPress = 0.55
    }

    func wakeUp() {
        if isSleeping {
            isSleeping = false
            if sleepBlend > 0.15 {
                wakeStrength = clamp(sleepBlend, 0.25, 1.0)
                wakeBounce = 1.0
                headBounceVel = -52.0 * wakeStrength
                bodySquashVel = -0.68 * wakeStrength
                leftEarVel = -90.0 * wakeStrength
                rightEarVel = 90.0 * wakeStrength
                blinkProgress = 0
                if blinkCountdown < 1.2 { blinkCountdown = 1.2 }
            }
        }
        idleSeconds = 0
        drowsyBlend = 0
        yawnTimer = 0
        hasYawnedThisIdle = false
        idleLookTimer = 0
        blepTimer = 0
    }

    func updatePeekHover(logicalPoint: NSPoint?, inside: Bool) {
        isPeekHovered = inside
        if let pt = logicalPoint, inside {
            let anchorX = 12.0 + peekHoverBlend * 11.0 + clamp(peekPullOffset, 0.0, 14.0)
            let anchorY = 66.0
            let dx = Double(pt.x) - anchorX
            let dy = Double(pt.y) - anchorY
            let headDx = dy
            let headDy = (dockSide == .right) ? -(Double(CatCanvasView.peekLogicalWidth) - Double(pt.x) - anchorX) : -dx
            cursorGazeX = clamp(headDx / 40.0, -1.0, 1.0)
            cursorGazeY = clamp(headDy / 40.0, -1.0, 1.0)
            cursorNearBlend = 1.0
        }
    }

    func triggerPopOutBounce() {
        wakeUp()
        popOutBounce = 1.0
        wakeStrength = 0.85
        wakeBounce = 1.0
        headBounceVel = -70.0
        bodySquashVel = -0.85
        leftEarVel = -110.0
        rightEarVel = 110.0
        spawnParticle(isHeart: true, x: 184, y: 134, vx: -18, vy: -34, life: 1.05, size: 7.2, color: NSColor(srgbRed: 1.0, green: 0.46, blue: 0.62, alpha: 1))
        spawnParticle(isHeart: false, x: 224, y: 130, vx: 18, vy: -34, life: 0.95, size: 5.6, color: NSColor(srgbRed: 1.0, green: 0.84, blue: 0.40, alpha: 1))
    }

    func updateCursorHover(logicalPoint: NSPoint?, inside: Bool) {
        isCursorInside = inside
        if let pt = logicalPoint, inside {
            let dx = Double(pt.x) - 202.0
            let dy = Double(pt.y) - 172.0
            cursorGazeX = clamp(dx / 120.0, -1.0, 1.0)
            cursorGazeY = clamp(dy / 100.0, -1.0, 1.0)
            hoveredToolbarAction = hitTestToolbar(pt)
        } else {
            hoveredToolbarAction = .none
        }
    }

    private func logicalPoint(from viewPoint: NSPoint) -> NSPoint {
        guard bounds.width > 1, bounds.height > 1 else { return .zero }
        let sx = CatCanvasView.logicalWidth / bounds.width
        let sy = CatCanvasView.logicalHeight / bounds.height
        return NSPoint(x: viewPoint.x * sx, y: viewPoint.y * sy)
    }

    private func toolbarRects() -> [(WidgetToolbarAction, NSRect)] {
        let btnW: CGFloat = 26
        let btnH: CGFloat = 22
        let gap: CGFloat = 5
        let count: CGFloat = 5
        let totalW = count * btnW + (count - 1) * gap
        let startX = (CatCanvasView.logicalWidth - totalW) * 0.5
        let y: CGFloat = 344
        let actions: [WidgetToolbarAction] = [.nextCat, .toggleSound, .togglePrivacy, .toggleLock, .openSettings]
        return actions.enumerated().map { idx, act in
            (act, NSRect(x: startX + CGFloat(idx) * (btnW + gap), y: y, width: btnW, height: btnH))
        }
    }

    func hitTestToolbar(_ logicalPt: NSPoint) -> WidgetToolbarAction {
        guard toolbarBlend > 0.15 else { return .none }
        for (act, rect) in toolbarRects() {
            if rect.insetBy(dx: -2, dy: -2).contains(logicalPt) {
                return act
            }
        }
        return .none
    }

    // MARK: - Mouse Interaction (Toolbar / Drag / Petting)

    override func mouseDown(with event: NSEvent) {
        let local = logicalPoint(from: convert(event.locationInWindow, from: nil))
        mouseDownLocalPoint = local

        if dockSide != .none {
            isDraggingWindow = true
            dragStartScreenPoint = NSEvent.mouseLocation
            dragStartWindowOrigin = window?.frame.origin ?? .zero
            return
        }

        let action = hitTestToolbar(local)
        if action != .none {
            onToolbarAction?(action)
            return
        }

        if isLockedClickThrough && !isAltTempUnlockActive { return }

        if let win = window {
            isDraggingWindow = true
            dragStartScreenPoint = NSEvent.mouseLocation
            dragStartWindowOrigin = win.frame.origin
        }
    }

    override func mouseDragged(with event: NSEvent) {
        guard isDraggingWindow else { return }
        let cur = NSEvent.mouseLocation
        let dx = cur.x - dragStartScreenPoint.x
        let dy = cur.y - dragStartScreenPoint.y
        if dockSide != .none {
            onDockedDragMove?(dx, dy)
            return
        }
        if let win = window {
            win.setFrameOrigin(NSPoint(x: dragStartWindowOrigin.x + dx, y: dragStartWindowOrigin.y + dy))
        }
    }

    override func mouseUp(with event: NSEvent) {
        guard isDraggingWindow else { return }
        isDraggingWindow = false
        let cur = NSEvent.mouseLocation
        let dist = hypot(cur.x - dragStartScreenPoint.x, cur.y - dragStartScreenPoint.y)
        if dockSide != .none {
            onDockedDragEnd?(dist > 4.0)
            return
        }
        if dist > 3.0 {
            onDragFinished?()
        } else {
            handleCatPetClick(at: mouseDownLocalPoint)
        }
    }

    override func rightMouseUp(with event: NSEvent) {
        if dockSide == .none && isLockedClickThrough && !isAltTempUnlockActive { return }
        onRequestContextMenu?(event)
    }

    private func handleCatPetClick(at pt: NSPoint) {
        let dx = Double(pt.x) - 202.0
        let dy = Double(pt.y) - 176.0
        guard hypot(dx, dy) <= 92.0 else { return }

        wakeUp()
        petIntensity = 1.0
        onPetInteraction?()

        let distNose = hypot(Double(pt.x) - 202.0, Double(pt.y) - 183.0)
        if distNose < 15.0 {
            noseBoopTimer = 1.0
            blepTimer = 0.75
            wakeBounce = 0.85
            headBounceVel = -45.0
            bodySquashVel = 0.55
            leftEarVel = -160.0
            rightEarVel = 160.0
            onSoundRequested?(.boopSqueak)
            showBubble("噗！戳鼻头啦~", kind: .input)
            spawnParticle(isHeart: false, x: Double(pt.x), y: Double(pt.y) - 10, vx: 0, vy: -38, life: 0.9, size: 6.5, color: NSColor.systemYellow)
        } else {
            if Double.random(in: 0...1) < 0.55 {
                onMeowRequested?(activeVariant)
            } else {
                onSoundRequested?(.purr)
            }
            let lines = ["喵~ 好舒服", "呼噜呼噜~", "再摸摸头!", "乖巧营业中♪", "贴贴~"]
            showBubble(lines[Int.random(in: 0..<lines.count)], kind: .input)
            spawnParticle(isHeart: true, x: Double(pt.x) - 8, y: Double(pt.y) - 8, vx: -14, vy: -42, life: 1.1, size: 7.0, color: NSColor(srgbRed: 1.0, green: 0.52, blue: 0.68, alpha: 1))
            spawnParticle(isHeart: true, x: Double(pt.x) + 10, y: Double(pt.y) - 10, vx: 14, vy: -38, life: 1.0, size: 6.0, color: NSColor(srgbRed: 1.0, green: 0.65, blue: 0.78, alpha: 1))
        }
    }

    private func spawnParticle(isHeart: Bool, x: Double, y: Double, vx: Double, vy: Double, life: Double, size: Double, color: NSColor) {
        if particles.count > 24 { particles.removeFirst() }
        particles.append(CatParticle(isHeart: isHeart, x: x, y: y, vx: vx, vy: vy, age: 0, life: life, size: size, color: color, phase: Double.random(in: 0...6.28)))
    }

    // MARK: - Animation Step (60fps)

    func update(dt rawDt: Double) {
        let dt = min(rawDt, 0.05)
        elapsed += dt

        if popOutBounce > 0 {
            popOutBounce = max(0.0, popOutBounce - dt * 2.4)
        }

        if dockSide != .none {
            idleSeconds = 0
            isSleeping = false
            sleepBlend = 0
            drowsyBlend = 0
            yawnTimer = 0
            blepTimer = 0
            idleLookTimer = 0
            breathPhase += dt * 1.9
            if breathPhase > .pi * 2000.0 { breathPhase -= .pi * 2000.0 }

            let hoverTarget = isPeekHovered ? 1.0 : 0.0
            peekHoverBlend = damp(peekHoverBlend, hoverTarget, lambda: 12.0, dt: dt)
            if !isPeekHovered {
                cursorNearBlend = damp(cursorNearBlend, 0.35, lambda: 6.0, dt: dt)
                cursorGazeX = damp(cursorGazeX, 0.0, lambda: 6.0, dt: dt)
                cursorGazeY = damp(cursorGazeY, -0.35, lambda: 6.0, dt: dt)
            }

            if blinkProgress > 0 {
                blinkProgress = max(0.0, blinkProgress - dt * 4.5)
            } else {
                blinkCountdown -= dt
                if blinkCountdown <= 0 {
                    blinkProgress = 1.0
                    blinkCountdown = 2.4 + Double.random(in: 0...4.0)
                }
            }

            earTwitchCountdown -= dt
            if earTwitchCountdown <= 0 {
                if Bool.random() { leftEarVel -= 140.0 } else { rightEarVel += 140.0 }
                earTwitchCountdown = 2.8 + Double.random(in: 0...4.8)
            }
            stepSpring(&leftEarAngle, &leftEarVel, target: 0, stiffness: 180.0, damping: 14.0, dt: dt)
            stepSpring(&rightEarAngle, &rightEarVel, target: 0, stiffness: 180.0, damping: 14.0, dt: dt)

            needsDisplay = true
            return
        }

        idleSeconds += dt
        keyboard.update(dt: dt)

        if idleSeconds > 25.0 && !isHandoverActive {
            isSleeping = true
        }
        let sleepTarget = isSleeping ? 1.0 : 0.0
        let sleepRate = isSleeping ? 1.8 : 3.2
        sleepBlend = damp(sleepBlend, sleepTarget, lambda: sleepRate, dt: dt)

        if !isSleeping && !isHandoverActive && idleSeconds > 17.0 {
            drowsyBlend = smoothStep(17.0, 24.5, idleSeconds)
            if idleSeconds >= 19.5 && !hasYawnedThisIdle {
                hasYawnedThisIdle = true
                yawnTimer = yawnDuration
                bodySquashVel -= 0.45
                headBounceVel -= 26.0
            }
        } else if isSleeping {
            drowsyBlend = damp(drowsyBlend, 0.0, lambda: 6.0, dt: dt)
        } else {
            drowsyBlend = damp(drowsyBlend, 0.0, lambda: 10.0, dt: dt)
        }
        if yawnTimer > 0 { yawnTimer = max(0.0, yawnTimer - dt) }

        let breathRate = 1.9 - drowsyBlend * 0.35 - sleepBlend * 0.75 + excitement * 0.45
        breathPhase += dt * breathRate
        if breathPhase > .pi * 2000.0 {
            breathPhase -= .pi * 2000.0
        }

        if wakeBounce > 0 {
            wakeBounce = max(0.0, wakeBounce - dt * 1.8)
            if wakeBounce <= 0 { wakeStrength = 0 }
        }

        if isHandoverActive {
            handoverTimer += dt
            if handoverTimer >= 1.45 && !handoverBubbleShown {
                handoverBubbleShown = true
                let icon = targetVariant.isDarkMood ? "☾ " : "☀ "
                showBubble(icon + targetVariant.shortName + "接班啦!", kind: .shift)
                onSoundRequested?(targetVariant.isDarkMood ? .shiftNight : .shiftDay)
            }
            if handoverTimer >= handoverDuration {
                activeVariant = targetVariant
                fromVariant = targetVariant
                isHandoverActive = false
                handoverTimer = 0
            }
        }

        recentPressTimes.removeAll { elapsed - $0 > 1.2 }
        let targetExcite = recentPressTimes.count >= 5 ? clamp(Double(recentPressTimes.count - 4) / 6.0, 0.0, 1.0) : 0.0
        excitement = damp(excitement, targetExcite, lambda: 5.0, dt: dt)

        let focusTarget = recentPressTimes.count >= 4 ? clamp(Double(recentPressTimes.count - 3) / 5.0, 0.0, 1.0) : 0.0
        focusBlend = damp(focusBlend, focusTarget, lambda: 4.5, dt: dt)

        // Idle curiosity micro-actions
        if !isSleeping && !isHandoverActive && idleSeconds > 3.0 && idleSeconds < 16.5 && mouseActivityTimer <= 0 && !isCursorInside {
            idleActionCooldown -= dt
            if idleActionCooldown <= 0 {
                let roll = Double.random(in: 0..<1)
                if roll < 0.48 {
                    idleLookTimer = 1.8
                    idleLookDir = Bool.random() ? -1.0 : 1.0
                    if idleLookDir < 0 { leftEarVel -= 95.0 } else { rightEarVel += 95.0 }
                } else if roll < 0.78 {
                    leftEarVel -= 140.0
                    staggerEarTimer = 0.14
                    staggerEarSide = 1
                } else {
                    blepTimer = 1.6
                    idleLookTimer = 1.4
                    idleLookDir = Bool.random() ? -0.6 : 0.6
                }
                idleActionCooldown = 4.2 + Double.random(in: 0...4.5)
            }
        }
        if idleLookTimer > 0 { idleLookTimer = max(0.0, idleLookTimer - dt) }
        if blepTimer > 0 { blepTimer = max(0.0, blepTimer - dt) }
        if staggerEarTimer > 0 {
            staggerEarTimer -= dt
            if staggerEarTimer <= 0 {
                if staggerEarSide > 0 { rightEarVel += 140.0 } else { leftEarVel -= 140.0 }
            }
        }

        if blinkProgress > 0 {
            blinkProgress = max(0.0, blinkProgress - dt * (idleSeconds > 8 ? 2.4 : 5.0))
        } else {
            blinkCountdown -= dt
            if blinkCountdown <= 0 {
                blinkProgress = 1.0
                blinkCountdown = 2.1 + Double.random(in: 0...3.8)
            }
        }

        if !isSleeping {
            earTwitchCountdown -= dt
            if earTwitchCountdown <= 0 {
                if Bool.random() { leftEarVel -= 145.0 } else { rightEarVel += 145.0 }
                earTwitchCountdown = 3.0 + Double.random(in: 0...5.0)
            }
        }
        stepSpring(&leftEarAngle, &leftEarVel, target: 0, stiffness: 180.0, damping: 13.0, dt: dt)
        stepSpring(&rightEarAngle, &rightEarVel, target: 0, stiffness: 180.0, damping: 13.0, dt: dt)

        let tailSpeed = 1.7 + excitement * 4.2 + petIntensity * 2.4 - drowsyBlend * 0.7 - sleepBlend * 1.1
        tailPhase += dt * max(0.5, tailSpeed)
        if tailPhase > .pi * 2000.0 { tailPhase -= .pi * 2000.0 }

        typingSway = damp(typingSway, 0.0, lambda: 11.0, dt: dt)
        deskJolt = max(0.0, deskJolt - dt * 11.0)
        leftImpact = max(0.0, leftImpact - dt * 8.5)
        rightImpact = max(0.0, rightImpact - dt * 8.5)

        stepSpring(&headBounceY, &headBounceVel, target: 0, stiffness: 220.0, damping: 18.0, dt: dt)
        headBounceY = clamp(headBounceY, -9.0, 8.0)
        stepSpring(&bodySquash, &bodySquashVel, target: 0, stiffness: 260.0, damping: 20.0, dt: dt)
        bodySquash = clamp(bodySquash, -0.075, 0.085)

        leftCurrNormX = damp(leftCurrNormX, leftTargetNormX, lambda: 28.0, dt: dt)
        leftCurrNormY = damp(leftCurrNormY, leftTargetNormY, lambda: 28.0, dt: dt)
        rightCurrNormX = damp(rightCurrNormX, rightTargetNormX, lambda: 28.0, dt: dt)
        rightCurrNormY = damp(rightCurrNormY, rightTargetNormY, lambda: 28.0, dt: dt)

        if leftPawHold > 0 {
            leftPawHold = max(0, leftPawHold - dt)
            leftPawDown = damp(leftPawDown, 1.0, lambda: 38.0, dt: dt)
        } else {
            leftPawDown = damp(leftPawDown, 0.0, lambda: 14.5, dt: dt)
        }
        if rightPawHold > 0 {
            rightPawHold = max(0, rightPawHold - dt)
            rightPawDown = damp(rightPawDown, 1.0, lambda: 38.0, dt: dt)
        } else {
            rightPawDown = damp(rightPawDown, 0.0, lambda: 14.5, dt: dt)
        }

        leftSparkTimer = max(0, leftSparkTimer - dt)
        rightSparkTimer = max(0, rightSparkTimer - dt)

        mouseActivityTimer = max(0, mouseActivityTimer - dt)
        let mouseTarget = (!isSleeping && mouseActivityTimer > 0) ? 1.0 : 0.0
        mouseModeBlend = damp(mouseModeBlend, mouseTarget, lambda: 12.0, dt: dt)
        mouseCurrX = damp(mouseCurrX, mouseTargetX, lambda: 18.0, dt: dt)
        mouseCurrY = damp(mouseCurrY, mouseTargetY, lambda: 18.0, dt: dt)
        mouseClickPress = max(0, mouseClickPress - dt * 9.0)
        mouseWheelNudge = damp(mouseWheelNudge, 0.0, lambda: 15.0, dt: dt)

        petIntensity = max(0, petIntensity - dt * 0.9)
        noseBoopTimer = max(0, noseBoopTimer - dt * 2.5)
        typingActivityTimer = max(0, typingActivityTimer - dt)

        cursorNearBlend = damp(cursorNearBlend, isCursorInside ? 1.0 : 0.0, lambda: 6.0, dt: dt)
        let toolbarTarget = (isCursorInside && (!isLockedClickThrough || isAltTempUnlockActive)) ? 1.0 : 0.0
        toolbarBlend = damp(toolbarBlend, toolbarTarget, lambda: 9.0, dt: dt)

        let statsTarget: Double
        switch statsOverlayMode {
        case .always: statsTarget = 1.0
        case .off: statsTarget = 0.0
        case .smartHover: statsTarget = (isCursorInside || typingActivityTimer > 0) ? 1.0 : 0.0
        }
        statsPillBlend = damp(statsPillBlend, statsTarget, lambda: 6.5, dt: dt)

        let idleLookBlend = (idleLookTimer > 0.0) ? sin(clamp(idleLookTimer / 1.8, 0.0, 1.0) * .pi) : 0.0
        let yawnProgress = (yawnTimer > 0.0) ? (1.0 - yawnTimer / yawnDuration) : 0.0
        let yawnFactor = (yawnTimer > 0.0) ? clamp(sin(yawnProgress * .pi) * 1.35, 0.0, 1.0) : 0.0
        let mouseTilt = -(mouseCurrX * mouseModeBlend * 2.6)
        let cursorTilt = cursorNearBlend * cursorGazeX * 3.4 + sin(elapsed * 4.5) * petIntensity * 2.8
        let targetTilt = sin(elapsed * 0.9) * (1.0 - sleepBlend * 0.8)
            + sleepBlend * 9.0
            + lerp(mouseTilt, cursorTilt, cursorNearBlend)
            + typingSway * 2.4
            + idleLookDir * 6.5 * idleLookBlend
            - 5.0 * yawnFactor
        stepSpring(&headTiltSpring, &headTiltVel, target: targetTilt, stiffness: 115.0, damping: 13.0, dt: dt)

        for i in (0..<bubbles.count).reversed() {
            bubbles[i].age += dt
            if bubbles[i].popTimer > 0 { bubbles[i].popTimer = max(0, bubbles[i].popTimer - dt) }
            if bubbles[i].age >= bubbles[i].maxAge { bubbles.remove(at: i) }
        }
        for i in (0..<particles.count).reversed() {
            particles[i].age += dt
            particles[i].x += particles[i].vx * dt + sin(elapsed * 5.0 + particles[i].phase) * 9.0 * dt
            particles[i].y += particles[i].vy * dt
            if particles[i].age >= particles[i].life { particles.remove(at: i) }
        }

        needsDisplay = true
    }

    // MARK: - CoreGraphics Vector Drawing

    override func draw(_ dirtyRect: NSRect) {
        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        ctx.saveGState()
        defer { ctx.restoreGState() }

        if dockSide != .none {
            let sx = bounds.width / CatCanvasView.peekLogicalWidth
            let sy = bounds.height / CatCanvasView.peekLogicalHeight
            ctx.scaleBy(x: sx, y: sy)
            ctx.setShouldAntialias(true)
            ctx.setAllowsAntialiasing(true)
            drawEdgePeekingCat(ctx: ctx)
            return
        }

        let sx = bounds.width / CatCanvasView.logicalWidth
        let sy = bounds.height / CatCanvasView.logicalHeight
        ctx.scaleBy(x: sx, y: sy)
        ctx.setShouldAntialias(true)
        ctx.setAllowsAntialiasing(true)

        var drawVariant = activeVariant
        var catSlideX: CGFloat = 0
        var catSlideY: CGFloat = 0
        var isWaving = false

        if isHandoverActive {
            if handoverTimer < 0.85 {
                drawVariant = fromVariant
                isWaving = handoverTimer < 0.50
                let outT = smoothStep(0.45, 0.85, handoverTimer)
                catSlideX = CGFloat(-outT * 210.0)
            } else {
                drawVariant = targetVariant
                let inT = smoothStep(0.85, 1.50, handoverTimer)
                catSlideX = CGFloat((1.0 - inT) * 210.0)
                catSlideY = CGFloat(-sin(inT * .pi) * 7.0)
                isWaving = handoverTimer >= 1.35 && handoverTimer < 2.05
            }
        }

        let pal = CatPalette.forVariant(drawVariant, keyboardTheme: keyboardTheme)

        // 1. Cat body/head/ears/accessories behind desk
        ctx.saveGState()
        ctx.translateBy(x: catSlideX, y: catSlideY)
        drawCat(ctx: ctx, p: pal, variant: drawVariant, isWaving: isWaving, outfit: outfitForVariant(drawVariant))
        ctx.restoreGState()

        // 2. Desk, compact 79-key keyboard & wireless mouse
        ctx.saveGState()
        if deskJolt > 0.01 { ctx.translateBy(x: 0, y: CGFloat(deskJolt * 1.4)) }
        drawDeskAndKeyboard(ctx: ctx, p: pal)
        drawWirelessMouse(ctx: ctx, p: pal)
        ctx.restoreGState()

        // 3. Paws on top of keyboard/mouse (floating paws)
        ctx.saveGState()
        ctx.translateBy(x: catSlideX, y: catSlideY)
        drawPaws(ctx: ctx, p: pal, variant: drawVariant, isWaving: isWaving)
        ctx.restoreGState()

        // 4. Sleep Zzz
        if sleepBlend > 0.15 && !isHandoverActive {
            drawSleepZzz(ctx: ctx, p: pal, alpha: sleepBlend)
        }

        // 5. Top-right Privacy Badge or Stats Pill
        if isPrivacyActive {
            drawTopBadge(ctx: ctx, text: "🔒 隐私保护中", bg: pal.bubblePrivacyBg, border: pal.bubblePrivacyBorder, textCol: pal.bubbleText, alpha: 1.0)
        } else if statsPillBlend > 0.04 {
            let txt = currentWpm > 0 ? "⌨ \(todayKeystrokes) · \(currentWpm) wpm" : "⌨ \(todayKeystrokes)"
            drawTopBadge(ctx: ctx, text: txt, bg: pal.bubbleBg, border: pal.bubbleBorder, textCol: pal.bubbleText, alpha: statsPillBlend)
        }

        // 6. Particles & Comic Bubbles
        drawParticles(ctx: ctx)
        drawBubbles(ctx: ctx, p: pal)

        // 7. Bottom desk-edge hover toolbar
        if toolbarBlend > 0.03 {
            drawHoverToolbar(ctx: ctx, p: pal)
        }
        if isAltTempUnlockActive {
            drawAltBanner(ctx: ctx, p: pal)
        }
    }

    private func drawEdgePeekingCat(ctx: CGContext) {
        let pal = CatPalette.forVariant(activeVariant, keyboardTheme: keyboardTheme)
        let outfit = outfitForVariant(activeVariant)

        ctx.saveGState()
        if dockSide == .right {
            ctx.translateBy(x: CatCanvasView.peekLogicalWidth, y: 0)
            ctx.scaleBy(x: -1, y: 1)
        }
        ctx.clip(to: CGRect(x: 0, y: 0, width: CatCanvasView.peekLogicalWidth, height: CatCanvasView.peekLogicalHeight))

        let breath = sin(breathPhase) * 1.4
        let pull = clamp(peekPullOffset, 0.0, 14.0)
        let anchorX = CGFloat(12.0 + peekHoverBlend * 11.0 + pull)
        let anchorY = CGFloat(66.0 + breath * 0.7)

        NSColor(srgbRed: 0, green: 0, blue: 0, alpha: 46.0 / 255.0).setFill()
        NSBezierPath(ovalIn: NSRect(x: anchorX * 0.55 - 18.0, y: 66.0 - 48.0, width: 36.0, height: 96.0)).fill()

        let savedBounce = headBounceY
        let savedSquash = bodySquash
        let savedTilt = headTiltSpring
        let savedDrowsy = drowsyBlend
        let savedYawn = yawnTimer
        let savedBlep = blepTimer
        let savedIdleLook = idleLookTimer
        let savedFocus = focusBlend
        let savedMouse = mouseModeBlend
        let savedExcite = excitement
        let savedPet = petIntensity

        headBounceY = 0
        bodySquash = 0
        headTiltSpring = 0
        drowsyBlend = 0
        yawnTimer = 0
        blepTimer = 0
        idleLookTimer = 0
        focusBlend = 0
        mouseModeBlend = 0
        excitement = 0
        petIntensity = isPeekHovered ? 0.20 : 0.0

        let rotDeg = 86.0 - peekHoverBlend * 7.0 + sin(breathPhase * 0.9) * 1.4
        ctx.saveGState()
        ctx.translateBy(x: anchorX, y: anchorY)
        ctx.rotate(by: CGFloat(rotDeg * .pi / 180.0))
        ctx.scaleBy(x: 0.56, y: 0.56)
        ctx.translateBy(x: -202.0, y: -176.0)
        drawCat(ctx: ctx, p: pal, variant: activeVariant, isWaving: false, outfit: outfit, showAwakeTail: false)
        ctx.restoreGState()

        headBounceY = savedBounce
        bodySquash = savedSquash
        headTiltSpring = savedTilt
        drowsyBlend = savedDrowsy
        yawnTimer = savedYawn
        blepTimer = savedBlep
        idleLookTimer = savedIdleLook
        focusBlend = savedFocus
        mouseModeBlend = savedMouse
        excitement = savedExcite
        petIntensity = savedPet

        let pawX = CGFloat(7.0 + peekHoverBlend * 2.5 + pull * 0.45)
        drawEdgeGripPaw(ctx: ctx, x: pawX, y: CGFloat(23.0 + breath * 0.3), angleDeg: 76.0 - peekHoverBlend * 6.0, p: pal)
        drawEdgeGripPaw(ctx: ctx, x: pawX, y: CGFloat(109.0 - breath * 0.3), angleDeg: 104.0 + peekHoverBlend * 6.0, p: pal)

        if peekHoverBlend > 0.15 {
            ctx.saveGState()
            ctx.setAlpha(CGFloat(clamp(peekHoverBlend, 0.0, 1.0)))
            drawFourPointStar(center: NSPoint(x: anchorX + 34.0, y: 32.0), radius: 3.6 + sin(elapsed * 6.0) * 0.6, color: NSColor(srgbRed: 1.0, green: 214.0/255.0, blue: 102.0/255.0, alpha: 1))
            drawFourPointStar(center: NSPoint(x: anchorX + 38.0, y: 98.0), radius: 2.8 + cos(elapsed * 5.0) * 0.5, color: NSColor(srgbRed: 1.0, green: 168.0/255.0, blue: 196.0/255.0, alpha: 1))
            ctx.restoreGState()
        }

        ctx.restoreGState()
    }

    private func drawEdgeGripPaw(ctx: CGContext, x: CGFloat, y: CGFloat, angleDeg: Double, p: CatPalette) {
        ctx.saveGState()
        ctx.translateBy(x: x, y: y)
        ctx.scaleBy(x: 0.62, y: 0.62)
        drawSinglePaw(ctx: ctx, x: 0, y: 0, angleDeg: angleDeg, p: p, isDarkCoat: activeVariant.isDarkMood, showBeans: false, press: 0)
        ctx.restoreGState()
    }

    private func drawFourPointStar(center: NSPoint, radius r: Double, color: NSColor) {
        guard r > 0.4 else { return }
        let inner = r * 0.32
        let star = NSBezierPath()
        star.move(to: NSPoint(x: Double(center.x), y: Double(center.y) - r))
        star.line(to: NSPoint(x: Double(center.x) + inner, y: Double(center.y) - inner))
        star.line(to: NSPoint(x: Double(center.x) + r, y: Double(center.y)))
        star.line(to: NSPoint(x: Double(center.x) + inner, y: Double(center.y) + inner))
        star.line(to: NSPoint(x: Double(center.x), y: Double(center.y) + r))
        star.line(to: NSPoint(x: Double(center.x) - inner, y: Double(center.y) + inner))
        star.line(to: NSPoint(x: Double(center.x) - r, y: Double(center.y)))
        star.line(to: NSPoint(x: Double(center.x) - inner, y: Double(center.y) - inner))
        star.close()
        color.setFill()
        star.fill()
    }

    func wardrobePortrait(for cat: CatVariant, outfit: CatOutfit) -> NSImage {
        NSImage(size: NSSize(width: 176, height: 151), flipped: true) { _ in
            guard let ctx = NSGraphicsContext.current?.cgContext else { return false }
            let sSleep = self.sleepBlend
            let sDrowsy = self.drowsyBlend
            let sYawn = self.yawnTimer
            let sBlep = self.blepTimer
            let sLook = self.idleLookTimer
            let sBounce = self.headBounceY
            let sSquash = self.bodySquash
            let sTilt = self.headTiltSpring
            let sMouse = self.mouseModeBlend
            let sL = self.leftPawDown
            let sR = self.rightPawDown
            self.sleepBlend = 0
            self.drowsyBlend = 0
            self.yawnTimer = 0
            self.blepTimer = 0
            self.idleLookTimer = 0
            self.headBounceY = 0
            self.bodySquash = 0
            self.headTiltSpring = 0
            self.mouseModeBlend = 0
            self.leftPawDown = 0
            self.rightPawDown = 0
            ctx.saveGState()
            ctx.translateBy(x: -113, y: -91)
            let palette = CatPalette.forVariant(cat, keyboardTheme: .auto)
            self.drawCat(ctx: ctx, p: palette, variant: cat, isWaving: false, outfit: outfit, showAwakeTail: true)
            self.drawPaws(ctx: ctx, p: palette, variant: cat, isWaving: false)
            ctx.restoreGState()
            self.sleepBlend = sSleep
            self.drowsyBlend = sDrowsy
            self.yawnTimer = sYawn
            self.blepTimer = sBlep
            self.idleLookTimer = sLook
            self.headBounceY = sBounce
            self.bodySquash = sSquash
            self.headTiltSpring = sTilt
            self.mouseModeBlend = sMouse
            self.leftPawDown = sL
            self.rightPawDown = sR
            return true
        }
    }

    private func drawCat(ctx: CGContext, p: CatPalette, variant: CatVariant, isWaving: Bool, outfit: CatOutfit, showAwakeTail: Bool = true) {
        let isDarkCoat = variant.isDarkMood
        let isChubby = (variant == .black || variant == .orange)

        let yawnProgress = (yawnTimer > 0.0) ? (1.0 - yawnTimer / yawnDuration) : 0.0
        let yawnWave = (yawnTimer > 0.0) ? clamp(sin(yawnProgress * .pi) * 1.35, 0.0, 1.0) : 0.0
        let drowsyNod = sin(breathPhase * 0.7) * 2.2 * drowsyBlend

        let breath = sin(breathPhase) * (2.0 - sleepBlend * 0.5)
        let sleepDipY = sleepBlend * 11.0
        let wakeT = 1.0 - wakeBounce
        let wakeWave = wakeBounce > 0 ? sin(wakeT * .pi) : 0.0
        let wakePopY = -(wakeWave * wakeWave) * 3.2 * wakeStrength
        let focusDipY = focusBlend * 2.4
        let yawnLiftY = -yawnWave * 4.5
        let purrX = petIntensity > 0.12 ? sin(elapsed * 32.0) * petIntensity * 0.75 : 0.0
        let purrY = petIntensity > 0.12 ? cos(elapsed * 26.0) * petIntensity * 0.45 : 0.0

        let cx = CGFloat(202.0 - sleepBlend * 5.0 + purrX)
        let cy = CGFloat(176.0 + breath + sleepDipY + wakePopY + headBounceY + drowsyNod + focusDipY + yawnLiftY + purrY)

        let headTiltDeg = headTiltSpring
        let squash = clamp(bodySquash - yawnWave * 0.035, -0.09, 0.09)

        let tailAlpha = 1.0 - smoothStep(0.08, 0.58, sleepBlend)
        if showAwakeTail && tailAlpha > 0.02 {
            drawAwakeTail(ctx: ctx, cx: cx, cy: cy, p: p, variant: variant, alpha: tailAlpha)
        }

        ctx.saveGState()
        ctx.translateBy(x: cx, y: cy + 32)
        ctx.rotate(by: CGFloat(headTiltDeg * .pi / 180.0))
        ctx.translateBy(x: -cx, y: -(cy + 32))
        ctx.translateBy(x: cx, y: cy + 54)
        ctx.scaleBy(x: CGFloat(1.0 + squash), y: CGFloat(1.0 - squash))
        ctx.translateBy(x: -cx, y: -(cy + 54))

        // Ears
        let earOffX: CGFloat = isChubby ? 39 : 35
        let earOffY: CGFloat = isChubby ? -25 : -28
        let earScale: CGFloat = variant == .white ? 1.14 : (isChubby ? 0.92 : 1.02)
        let baseEarSpread = 6.0 * focusBlend + 12.0 * yawnWave + 8.0 * sleepBlend
        drawEar(ctx: ctx, x: cx - earOffX, y: cy + earOffY, angleDeg: -19 - baseEarSpread + leftEarAngle - petIntensity * 6.0, scale: earScale, outer: p.earOuter, inner: p.innerEar, fluff: p.furLight, outline: p.outline, rim: isDarkCoat ? p.furRim : nil, isLeft: true)
        drawEar(ctx: ctx, x: cx + earOffX, y: cy + earOffY, angleDeg: 19 + baseEarSpread + rightEarAngle + petIntensity * 6.0, scale: earScale, outer: p.earOuterRight, inner: p.innerEar, fluff: p.furLight, outline: p.outline, rim: isDarkCoat ? p.furRim : nil, isLeft: false)

        // Head & body silhouette with fluffy cheeks
        let bodyPath = buildBodyPath(cx: cx, cy: cy, isChubby: isChubby)
        if isDarkCoat {
            p.furRim.setStroke()
            bodyPath.lineWidth = 5.0
            bodyPath.stroke()
        }

        ctx.saveGState()
        bodyPath.addClip()
        drawLinearGradient(ctx: ctx, from: NSPoint(x: cx, y: cy - 38), to: NSPoint(x: cx, y: cy + 58), colors: [p.furLight, p.furBase])

        // Volumetric crown glow & cheek shadow
        drawRadialGlow(ctx: ctx, center: NSPoint(x: cx - 10, y: cy - 20), rx: 40, ry: 22, inner: p.furLight.withAlphaComponent(isDarkCoat ? 0.16 : 0.34))
        p.furShadow.withAlphaComponent(0.32).setFill()
        NSBezierPath(ovalIn: NSRect(x: cx - 14, y: cy + 2, width: 84, height: 52)).fill()

        switch variant {
        case .white:
            drawRadialStops(
                ctx: ctx,
                center: NSPoint(x: cx, y: cy + 2),
                rx: 43, ry: 29.5,
                stops: [
                    (0.0, NSColor(srgbRed: 66/255.0, green: 44/255.0, blue: 36/255.0, alpha: 0.96)),
                    (0.48, NSColor(srgbRed: 78/255.0, green: 54/255.0, blue: 44/255.0, alpha: 0.91)),
                    (0.76, NSColor(srgbRed: 114/255.0, green: 82/255.0, blue: 66/255.0, alpha: 0.54)),
                    (1.0, NSColor(srgbRed: 146/255.0, green: 110/255.0, blue: 88/255.0, alpha: 0.0))
                ]
            )
            drawRadialGlow(ctx: ctx, center: NSPoint(x: cx, y: cy - 16), rx: 23, ry: 15, inner: NSColor(srgbRed: 78/255.0, green: 54/255.0, blue: 44/255.0, alpha: 0.50))
            NSColor(srgbRed: 1.0, green: 250/255.0, blue: 240/255.0, alpha: 0.30).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - 28, y: cy + 30, width: 56, height: 34)).fill()
        case .black:
            drawRadialGlow(ctx: ctx, center: NSPoint(x: cx - 4, y: cy - 17), rx: 36, ry: 19, inner: NSColor(srgbRed: 210/255.0, green: 222/255.0, blue: 240/255.0, alpha: 0.37))
            NSColor(srgbRed: 190/255.0, green: 204/255.0, blue: 224/255.0, alpha: 0.28).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - 48, y: cy + 0.5, width: 46, height: 31)).fill()
            NSBezierPath(ovalIn: NSRect(x: cx + 2, y: cy + 0.5, width: 46, height: 31)).fill()
        case .orange:
            NSColor(srgbRed: 1.0, green: 243/255.0, blue: 220/255.0, alpha: 1).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - 27, y: cy, width: 54, height: 33)).fill()
            NSBezierPath(ovalIn: NSRect(x: cx - 33, y: cy + 25, width: 66, height: 48)).fill()

            NSColor(srgbRed: 184/255.0, green: 92/255.0, blue: 30/255.0, alpha: 0.82).setStroke()
            drawQuadraticStroke(from: NSPoint(x: cx, y: cy - 35), control: NSPoint(x: cx, y: cy - 26), to: NSPoint(x: cx, y: cy - 18), lineWidth: 3.6)
            drawQuadraticStroke(from: NSPoint(x: cx - 12, y: cy - 32), control: NSPoint(x: cx - 9, y: cy - 24), to: NSPoint(x: cx - 7.5, y: cy - 17.5), lineWidth: 3.6)
            drawQuadraticStroke(from: NSPoint(x: cx + 12, y: cy - 32), control: NSPoint(x: cx + 9, y: cy - 24), to: NSPoint(x: cx + 7.5, y: cy - 17.5), lineWidth: 3.6)

            NSColor(srgbRed: 184/255.0, green: 92/255.0, blue: 30/255.0, alpha: 0.68).setStroke()
            drawQuadraticStroke(from: NSPoint(x: cx - 64, y: cy + 6), control: NSPoint(x: cx - 53, y: cy + 8), to: NSPoint(x: cx - 44, y: cy + 12), lineWidth: 2.8)
            drawQuadraticStroke(from: NSPoint(x: cx - 62, y: cy + 15), control: NSPoint(x: cx - 52, y: cy + 16), to: NSPoint(x: cx - 43, y: cy + 19), lineWidth: 2.8)
            drawQuadraticStroke(from: NSPoint(x: cx + 64, y: cy + 6), control: NSPoint(x: cx + 53, y: cy + 8), to: NSPoint(x: cx + 44, y: cy + 12), lineWidth: 2.8)
            drawQuadraticStroke(from: NSPoint(x: cx + 62, y: cy + 15), control: NSPoint(x: cx + 52, y: cy + 16), to: NSPoint(x: cx + 43, y: cy + 19), lineWidth: 2.8)
        case .tuxedo:
            NSColor(srgbRed: 249/255.0, green: 250/255.0, blue: 254/255.0, alpha: 1).setFill()
            let muzzle = NSBezierPath()
            muzzle.move(to: NSPoint(x: cx, y: cy - 2))
            appendQuad(to: muzzle, from: NSPoint(x: cx, y: cy - 2), control: NSPoint(x: cx - 12, y: cy + 8), to: NSPoint(x: cx - 34, y: cy + 16))
            appendQuad(to: muzzle, from: NSPoint(x: cx - 34, y: cy + 16), control: NSPoint(x: cx - 34, y: cy + 44), to: NSPoint(x: cx - 30, y: cy + 64))
            muzzle.line(to: NSPoint(x: cx + 30, y: cy + 64))
            appendQuad(to: muzzle, from: NSPoint(x: cx + 30, y: cy + 64), control: NSPoint(x: cx + 34, y: cy + 44), to: NSPoint(x: cx + 34, y: cy + 16))
            appendQuad(to: muzzle, from: NSPoint(x: cx + 34, y: cy + 16), control: NSPoint(x: cx + 12, y: cy + 8), to: NSPoint(x: cx, y: cy - 2))
            muzzle.close()
            muzzle.fill()
            drawRadialGlow(ctx: ctx, center: NSPoint(x: cx - 4, y: cy - 22), rx: 28, ry: 13, inner: NSColor(srgbRed: 188/255.0, green: 204/255.0, blue: 236/255.0, alpha: 0.24))
        case .calico:
            let ginger = NSColor(srgbRed: 234/255.0, green: 146/255.0, blue: 72/255.0, alpha: 1)
            let cocoa = NSColor(srgbRed: 82/255.0, green: 56/255.0, blue: 46/255.0, alpha: 1)
            ginger.setFill()
            let gCloud = NSBezierPath()
            gCloud.move(to: NSPoint(x: cx - 68, y: cy - 2))
            gCloud.curve(to: NSPoint(x: cx - 12, y: cy - 30), controlPoint1: NSPoint(x: cx - 64, y: cy - 42), controlPoint2: NSPoint(x: cx - 26, y: cy - 46))
            gCloud.curve(to: NSPoint(x: cx - 42, y: cy - 4), controlPoint1: NSPoint(x: cx - 14, y: cy - 16), controlPoint2: NSPoint(x: cx - 34, y: cy - 14))
            appendQuad(to: gCloud, from: NSPoint(x: cx - 42, y: cy - 4), control: NSPoint(x: cx - 56, y: cy + 6), to: NSPoint(x: cx - 68, y: cy - 2))
            gCloud.close()
            gCloud.fill()

            cocoa.setFill()
            let cCloud = NSBezierPath()
            cCloud.move(to: NSPoint(x: cx + 68, y: cy + 2))
            cCloud.curve(to: NSPoint(x: cx + 14, y: cy - 26), controlPoint1: NSPoint(x: cx + 62, y: cy - 38), controlPoint2: NSPoint(x: cx + 28, y: cy - 44))
            cCloud.curve(to: NSPoint(x: cx + 44, y: cy), controlPoint1: NSPoint(x: cx + 16, y: cy - 14), controlPoint2: NSPoint(x: cx + 36, y: cy - 12))
            appendQuad(to: cCloud, from: NSPoint(x: cx + 44, y: cy), control: NSPoint(x: cx + 58, y: cy + 10), to: NSPoint(x: cx + 68, y: cy + 2))
            cCloud.close()
            cCloud.fill()

            ginger.setFill()
            NSBezierPath(ovalIn: NSRect(x: cx + 32, y: cy + 17, width: 36, height: 30)).fill()
            cocoa.setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - 67, y: cy + 22, width: 34, height: 28)).fill()
        }

        // Crown tuft (hidden under miniCrown) & chest tuft
        if outfit.head != .miniCrown {
            p.outline.setStroke()
            drawQuadraticStroke(from: NSPoint(x: cx - 5.5, y: cy - 35), control: NSPoint(x: cx - 2, y: cy - 41), to: NSPoint(x: cx + 0.5, y: cy - 35.5), lineWidth: 1.8)
            drawQuadraticStroke(from: NSPoint(x: cx + 0.5, y: cy - 35.5), control: NSPoint(x: cx + 4, y: cy - 40.5), to: NSPoint(x: cx + 6.5, y: cy - 35), lineWidth: 1.8)
        }
        p.furLight.withAlphaComponent(0.36).setStroke()
        drawQuadraticStroke(from: NSPoint(x: cx - 10, y: cy + 34), control: NSPoint(x: cx - 4, y: cy + 40), to: NSPoint(x: cx, y: cy + 36), lineWidth: 2.0)
        drawQuadraticStroke(from: NSPoint(x: cx, y: cy + 36), control: NSPoint(x: cx + 4, y: cy + 40), to: NSPoint(x: cx + 10, y: cy + 34), lineWidth: 2.0)
        ctx.restoreGState()

        // Silhouette outline
        p.outline.setStroke()
        bodyPath.lineWidth = 3.1
        bodyPath.lineJoinStyle = .round
        bodyPath.stroke()

        // Cheek blush
        p.cheekBlush.setFill()
        NSBezierPath(ovalIn: NSRect(x: cx - 44, y: cy + 2, width: 18, height: 11)).fill()
        NSBezierPath(ovalIn: NSRect(x: cx + 26, y: cy + 2, width: 18, height: 11)).fill()

        // Eyes, nose, mouth, whiskers
        drawEyes(ctx: ctx, cx: cx, cy: cy - 2, p: p, variant: variant, isChubby: isChubby, isWaving: isWaving, yawnWave: yawnWave)
        drawNoseAndMouth(cx: cx, cy: cy + 11, p: p, variant: variant, isWaving: isWaving, yawnWave: yawnWave)
        drawWhiskers(cx: cx, cy: cy + 4, p: p, isChubby: isChubby)

        if sleepBlend > 0.10 { drawCurledTail(ctx: ctx, cx: cx, cy: cy, p: p) }

        if outfit.bow { drawAccessory(.bowTie, cx: cx, cy: cy, isChubby: isChubby, outline: p.outline) }
        if outfit.glasses { drawAccessory(.roundGlasses, cx: cx, cy: cy, isChubby: isChubby, outline: p.outline) }
        if outfit.head == .headphones { drawAccessory(.headphones, cx: cx, cy: cy, isChubby: isChubby, outline: p.outline) }
        if outfit.head == .miniCrown { drawAccessory(.miniCrown, cx: cx, cy: cy, isChubby: isChubby, outline: p.outline) }

        ctx.restoreGState()
    }

    private func buildBodyPath(cx: CGFloat, cy: CGFloat, isChubby: Bool) -> NSBezierPath {
        let cheekW: CGFloat = isChubby ? 70 : 62
        let shoulderW: CGFloat = isChubby ? 66 : 60
        let templeW: CGFloat = isChubby ? 58 : 52
        let crownY: CGFloat = isChubby ? -36 : -38
        let path = NSBezierPath()
        path.move(to: NSPoint(x: cx - shoulderW, y: cy + 58))
        path.curve(to: NSPoint(x: cx - cheekW, y: cy + 10),
                   controlPoint1: NSPoint(x: cx - shoulderW - 4, y: cy + 38),
                   controlPoint2: NSPoint(x: cx - cheekW - 4, y: cy + 25))
        path.curve(to: NSPoint(x: cx, y: cy + crownY),
                   controlPoint1: NSPoint(x: cx - cheekW + 2, y: cy - 8),
                   controlPoint2: NSPoint(x: cx - templeW * 0.68, y: cy + crownY + 2))
        path.curve(to: NSPoint(x: cx + cheekW, y: cy + 10),
                   controlPoint1: NSPoint(x: cx + templeW * 0.68, y: cy + crownY + 2),
                   controlPoint2: NSPoint(x: cx + cheekW - 2, y: cy - 8))
        path.curve(to: NSPoint(x: cx + shoulderW, y: cy + 58),
                   controlPoint1: NSPoint(x: cx + cheekW + 4, y: cy + 25),
                   controlPoint2: NSPoint(x: cx + shoulderW + 4, y: cy + 38))
        path.close()
        return path
    }

    private func drawEar(ctx: CGContext, x: CGFloat, y: CGFloat, angleDeg: Double, scale: CGFloat, outer: NSColor, inner: NSColor, fluff: NSColor, outline: NSColor, rim: NSColor?, isLeft: Bool) {
        ctx.saveGState()
        ctx.translateBy(x: x, y: y + 12)
        ctx.rotate(by: CGFloat(angleDeg * .pi / 180.0))
        ctx.translateBy(x: 0, y: -(y + 12))

        let dir: CGFloat = isLeft ? -1.0 : 1.0
        let ear = NSBezierPath()
        ear.move(to: NSPoint(x: x - 18 * dir, y: y + 16))
        appendQuad(to: ear, from: NSPoint(x: x - 18 * dir, y: y + 16), control: NSPoint(x: x - 4 * dir, y: y - 24 * scale), to: NSPoint(x: x + 8 * dir, y: y - 21 * scale))
        appendQuad(to: ear, from: NSPoint(x: x + 8 * dir, y: y - 21 * scale), control: NSPoint(x: x + 20 * dir, y: y - 7 * scale), to: NSPoint(x: x + 18 * dir, y: y + 18))
        ear.close()
        if let rim = rim {
            rim.setStroke()
            ear.lineWidth = 5.0
            ear.lineJoinStyle = .round
            ear.stroke()
        }
        outer.setFill()
        ear.fill()
        outline.setStroke()
        ear.lineWidth = 3.0
        ear.lineJoinStyle = .round
        ear.stroke()

        let inn = NSBezierPath()
        inn.move(to: NSPoint(x: x - 8.5 * dir, y: y + 12))
        appendQuad(to: inn, from: NSPoint(x: x - 8.5 * dir, y: y + 12), control: NSPoint(x: x - 1 * dir, y: y - 12 * scale), to: NSPoint(x: x + 6 * dir, y: y - 10 * scale))
        appendQuad(to: inn, from: NSPoint(x: x + 6 * dir, y: y - 10 * scale), control: NSPoint(x: x + 12 * dir, y: y - 1.5 * scale), to: NSPoint(x: x + 10 * dir, y: y + 12))
        inn.close()
        inner.setFill()
        inn.fill()

        fluff.withAlphaComponent(0.78).setStroke()
        drawQuadraticStroke(from: NSPoint(x: x - 4.5 * dir, y: y + 10), control: NSPoint(x: x + 1 * dir, y: y + 5.5), to: NSPoint(x: x + 5 * dir, y: y + 7.5), lineWidth: 1.6)
        drawQuadraticStroke(from: NSPoint(x: x - 3 * dir, y: y + 6), control: NSPoint(x: x + 1.5 * dir, y: y + 2), to: NSPoint(x: x + 4.5 * dir, y: y + 3.8), lineWidth: 1.6)

        ctx.restoreGState()
    }

    private func drawEyes(ctx: CGContext, cx: CGFloat, cy: CGFloat, p: CatPalette, variant: CatVariant, isChubby: Bool, isWaving: Bool, yawnWave: Double) {
        let offsetX: CGFloat = isChubby ? 21.5 : 19.5
        let idleLookBlend = (idleLookTimer > 0.0) ? sin(clamp(idleLookTimer / 1.8, 0.0, 1.0) * .pi) : 0.0
        let mouseLookX = -mouseCurrX * mouseModeBlend * 2.8
        let mouseLookY = -mouseCurrY * mouseModeBlend * 1.6
        let lookX = CGFloat(lerp(mouseLookX, cursorGazeX * 3.4, cursorNearBlend) + idleLookDir * idleLookBlend * 3.2 * (1.0 - cursorNearBlend))
        let lookY = CGFloat(lerp(mouseLookY, cursorGazeY * 2.3, cursorNearBlend))

        let arcCol = (variant == .white || variant == .tuxedo)
            ? NSColor(srgbRed: 0.93, green: 0.85, blue: 0.78, alpha: 1)
            : p.outline
        arcCol.setStroke()

        if noseBoopTimer > 0.22 {
            let scrunch = NSBezierPath()
            scrunch.lineWidth = 2.8; scrunch.lineCapStyle = .round
            for side: CGFloat in [-1, 1] {
                let ex = cx + side * offsetX
                scrunch.move(to: NSPoint(x: ex - side * 6, y: cy - 4.5))
                scrunch.line(to: NSPoint(x: ex + side * 4.5, y: cy + 0.5))
                scrunch.line(to: NSPoint(x: ex - side * 6, y: cy + 5.5))
            }
            scrunch.stroke()
            return
        }

        if sleepBlend > 0.85 {
            for side: CGFloat in [-1, 1] {
                let ex = cx + side * offsetX
                drawQuadraticStroke(from: NSPoint(x: ex - 7, y: cy + 1), control: NSPoint(x: ex, y: cy + 7), to: NSPoint(x: ex + 7, y: cy + 1), lineWidth: 2.8)
            }
            return
        }

        if yawnWave > 0.25 {
            for side: CGFloat in [-1, 1] {
                let ex = cx + side * offsetX
                drawQuadraticStroke(from: NSPoint(x: ex - 6.8, y: cy + 2.5), control: NSPoint(x: ex, y: cy - 3.5), to: NSPoint(x: ex + 6.8, y: cy + 2.5), lineWidth: 2.8)
            }
            return
        }

        if isWaving || excitement > 0.65 || petIntensity > 0.36 {
            for side: CGFloat in [-1, 1] {
                let ex = cx + side * offsetX
                drawQuadraticStroke(from: NSPoint(x: ex - 7, y: cy + 4), control: NSPoint(x: ex, y: cy - 5), to: NSPoint(x: ex + 7, y: cy + 4), lineWidth: 2.8)
            }
            return
        }

        let closure = max(sin(.pi * blinkProgress), smoothStep(0.05, 0.85, sleepBlend))
        if closure > 0.96 {
            let line = NSBezierPath()
            line.lineWidth = 2.8; line.lineCapStyle = .round
            for side: CGFloat in [-1, 1] {
                let ex = cx + side * offsetX
                line.move(to: NSPoint(x: ex - 7, y: cy + 1))
                line.line(to: NSPoint(x: ex + 7, y: cy + 1))
            }
            line.stroke()
            return
        }

        let midIris = p.eyeTop.blended(withFraction: 0.55, of: p.eyeBottom) ?? p.eyeTop
        let lidFill: NSColor
        switch variant {
        case .white: lidFill = NSColor(srgbRed: 74/255.0, green: 52/255.0, blue: 44/255.0, alpha: 1)
        case .tuxedo: lidFill = NSColor(srgbRed: 44/255.0, green: 48/255.0, blue: 60/255.0, alpha: 1)
        default: lidFill = p.furBase
        }
        let drowsyCover = CGFloat(clamp(drowsyBlend * 0.54, 0.0, 0.58))
        let rx: CGFloat = isChubby ? 8.3 : 7.7
        let ry: CGFloat = isChubby ? 8.5 : 7.6

        ctx.saveGState()
        defer { ctx.restoreGState() }
        ctx.translateBy(x: 0, y: cy + 1)
        ctx.scaleBy(x: 1, y: CGFloat(1 - closure * 0.92))
        ctx.translateBy(x: 0, y: -cy - 1)
        for side: CGFloat in [-1, 1] {
            let ex = cx + side * offsetX + lookX * 0.65
            let ey = cy + lookY * 0.65
            let eyeRect = NSRect(x: ex - rx, y: ey - ry, width: rx * 2, height: ry * 2)
            let eyePath = NSBezierPath(ovalIn: eyeRect)

            ctx.saveGState()
            eyePath.addClip()
            drawLinearGradient(ctx: ctx, from: NSPoint(x: ex, y: ey - ry), to: NSPoint(x: ex, y: ey + ry), colors: [p.eyeTop, midIris, p.eyeBottom])
            ctx.restoreGState()

            p.outline.setStroke()
            eyePath.lineWidth = 1.8
            eyePath.stroke()

            p.eyeBottom.withAlphaComponent(0.37).setFill()
            NSBezierPath(ovalIn: NSRect(x: ex - rx * 0.68, y: ey + ry * 0.04, width: rx * 1.36, height: ry * 0.64)).fill()

            let pupilRx = CGFloat(3.6 + petIntensity * 0.55 + focusBlend * 0.35)
            let pupilRy = CGFloat(5.2 + petIntensity * 0.45 + focusBlend * 0.35)
            p.eyePupil.setFill()
            NSBezierPath(ovalIn: NSRect(x: ex + lookX * 0.55 - pupilRx, y: ey + lookY * 0.45 - pupilRy, width: pupilRx * 2, height: pupilRy * 2)).fill()

            NSColor.white.setFill()
            NSBezierPath(ovalIn: NSRect(x: ex - 2.4 - 2.6, y: ey - 2.7 - 2.6, width: 5.2, height: 5.2)).fill()
            NSBezierPath(ovalIn: NSRect(x: ex + 2.4 - 1.3, y: ey + 2.5 - 1.3, width: 2.6, height: 2.6)).fill()

            let sparkleLevel = max(excitement, max(petIntensity * 0.9, focusBlend * 0.75))
            if sparkleLevel > 0.25 {
                drawFourPointStar(center: NSPoint(x: ex + 2.4, y: ey - 3.0), radius: 2.6 * sparkleLevel, color: .white)
            }

            p.outline.setStroke()
            drawQuadraticStroke(from: NSPoint(x: ex - rx - 0.5, y: ey - 1.5), control: NSPoint(x: ex, y: ey - ry - 1.4), to: NSPoint(x: ex + rx + (side > 0 ? 1.8 : 0.5), y: ey - 1.5), lineWidth: 2.2)

            if drowsyCover > 0.04 {
                let lidBottomY = (ey - ry) + (ry * 2.0) * drowsyCover
                ctx.saveGState()
                NSBezierPath(ovalIn: NSRect(x: ex - rx - 0.5, y: ey - ry - 0.5, width: (rx + 0.5) * 2, height: (ry + 0.5) * 2)).addClip()
                lidFill.setFill()
                NSRect(x: ex - rx - 2.0, y: ey - ry - 2.0, width: (rx + 2.0) * 2.0, height: lidBottomY - (ey - ry - 2.0)).fill()
                p.outline.setStroke()
                let lidLine = NSBezierPath()
                lidLine.lineWidth = 2.0
                lidLine.lineCapStyle = .round
                lidLine.move(to: NSPoint(x: ex - rx - 1.0, y: lidBottomY))
                lidLine.line(to: NSPoint(x: ex + rx + 1.0, y: lidBottomY))
                lidLine.stroke()
                ctx.restoreGState()
            }
        }
    }

    private func drawNoseAndMouth(cx: CGFloat, cy: CGFloat, p: CatPalette, variant: CatVariant, isWaving: Bool, yawnWave: Double) {
        let nosePop = CGFloat(sin(noseBoopTimer * .pi) * 1.4)
        let nose = NSBezierPath()
        nose.move(to: NSPoint(x: cx - 3.2 - nosePop * 0.4, y: cy - 5.0 - nosePop))
        appendQuad(to: nose, from: NSPoint(x: cx - 3.2 - nosePop * 0.4, y: cy - 5.0 - nosePop), control: NSPoint(x: cx, y: cy - 5.6 - nosePop), to: NSPoint(x: cx + 3.2 + nosePop * 0.4, y: cy - 5.0 - nosePop))
        nose.line(to: NSPoint(x: cx, y: cy - 1.6 - nosePop * 0.4))
        nose.close()
        p.nose.setFill()
        nose.fill()
        NSColor.white.withAlphaComponent(0.66).setFill()
        NSBezierPath(ovalIn: NSRect(x: cx - 2.1, y: cy - 4.95 - nosePop, width: 1.8, height: 1.3)).fill()

        let mouthCol = (variant == .white) ? NSColor(srgbRed: 0.93, green: 0.85, blue: 0.78, alpha: 1) : p.outline
        mouthCol.setStroke()

        if yawnWave > 0.12 {
            let yr = CGFloat(4.0 + yawnWave * 4.4)
            let xr = CGFloat(3.2 + yawnWave * 2.4)
            let yawnOval = NSBezierPath(ovalIn: NSRect(x: cx - xr, y: cy + 4.5 - yr, width: xr * 2, height: yr * 2))
            NSColor(srgbRed: 228/255.0, green: 108/255.0, blue: 134/255.0, alpha: 1).setFill()
            yawnOval.fill()
            yawnOval.lineWidth = 2.2
            yawnOval.stroke()
            NSColor(srgbRed: 1.0, green: 162/255.0, blue: 182/255.0, alpha: 1).setFill()
            let tr = xr * 0.65
            let ty = yr * 0.42
            NSBezierPath(ovalIn: NSRect(x: cx - tr, y: cy + 5.6 + CGFloat(yawnWave * 1.2) - ty, width: tr * 2, height: ty * 2)).fill()
            return
        }

        if noseBoopTimer > 0.20 {
            let oPath = NSBezierPath(ovalIn: NSRect(x: cx - 3.6, y: cy, width: 7.2, height: 8.4))
            NSColor(srgbRed: 1.0, green: 138/255.0, blue: 162/255.0, alpha: 1).setFill()
            oPath.fill()
            oPath.lineWidth = 2.2
            oPath.stroke()
            return
        }

        if (excitement > 0.6 || isWaving || petIntensity > 0.42) && sleepBlend < 0.3 {
            let openMouth = NSBezierPath()
            openMouth.move(to: NSPoint(x: cx - 5.8, y: cy + 0.5))
            appendQuad(to: openMouth, from: NSPoint(x: cx - 5.8, y: cy + 0.5), control: NSPoint(x: cx, y: cy + 11.5), to: NSPoint(x: cx + 5.8, y: cy + 0.5))
            openMouth.close()
            NSColor(srgbRed: 1.0, green: 138/255.0, blue: 162/255.0, alpha: 1).setFill()
            openMouth.fill()
            openMouth.lineWidth = 2.2
            openMouth.stroke()
            return
        }

        drawQuadraticStroke(from: NSPoint(x: cx - 7.5, y: cy + 0.5), control: NSPoint(x: cx - 3.7, y: cy + 5.6), to: NSPoint(x: cx, y: cy + 0.5), lineWidth: 2.2)
        drawQuadraticStroke(from: NSPoint(x: cx, y: cy + 0.5), control: NSPoint(x: cx + 3.7, y: cy + 5.6), to: NSPoint(x: cx + 7.5, y: cy + 0.5), lineWidth: 2.2)

        if blepTimer > 0.05 && sleepBlend < 0.25 {
            let blepT = sin(clamp(blepTimer / 1.6, 0.0, 1.0) * .pi)
            let blepScale = clamp(blepT * 1.6, 0.0, 1.0)
            let tongueH = CGFloat(4.6 * blepScale)
            if tongueH > 0.4 {
                let blep = NSBezierPath()
                blep.move(to: NSPoint(x: cx - 2.6, y: cy + 2.8))
                appendQuad(to: blep, from: NSPoint(x: cx - 2.6, y: cy + 2.8), control: NSPoint(x: cx, y: cy + 2.8 + tongueH * 1.6), to: NSPoint(x: cx + 2.6, y: cy + 2.8))
                blep.close()
                NSColor(srgbRed: 1.0, green: 146/255.0, blue: 174/255.0, alpha: 1).setFill()
                blep.fill()
                blep.lineWidth = 1.3
                blep.stroke()
            }
        }
    }

    private func drawWhiskers(cx: CGFloat, cy: CGFloat, p: CatPalette, isChubby: Bool) {
        let wx: CGFloat = isChubby ? 48 : 44
        p.outline.withAlphaComponent(0.65).setStroke()
        let w = NSBezierPath()
        w.lineWidth = 1.6; w.lineCapStyle = .round
        w.move(to: NSPoint(x: cx - wx, y: cy - 1)); w.line(to: NSPoint(x: cx - wx - 16, y: cy - 4))
        w.move(to: NSPoint(x: cx - wx, y: cy + 5)); w.line(to: NSPoint(x: cx - wx - 17, y: cy + 6))
        w.move(to: NSPoint(x: cx + wx, y: cy - 1)); w.line(to: NSPoint(x: cx + wx + 16, y: cy - 4))
        w.move(to: NSPoint(x: cx + wx, y: cy + 5)); w.line(to: NSPoint(x: cx + wx + 17, y: cy + 6))
        w.stroke()
    }

    private func drawAwakeTail(ctx: CGContext, cx: CGFloat, cy: CGFloat, p: CatPalette, variant: CatVariant, alpha: Double) {
        let amp = 1.0 + excitement * 0.55 + petIntensity * 0.35 - drowsyBlend * 0.45
        let sway1 = CGFloat(sin(tailPhase) * 5.8 * amp)
        let sway2 = CGFloat(sin(tailPhase - 0.85) * 9.5 * amp)

        let start = NSPoint(x: cx + 45, y: cy + 45)
        let c1 = NSPoint(x: cx + 68 + sway1 * 0.5, y: cy + 36)
        let c2 = NSPoint(x: cx + 71 + sway1, y: cy + 14)
        let tip = NSPoint(x: cx + 63 + sway2, y: cy - 7)

        let tailPath = NSBezierPath()
        tailPath.lineCapStyle = .round
        tailPath.move(to: start)
        tailPath.curve(to: tip, controlPoint1: c1, controlPoint2: c2)

        ctx.saveGState()
        ctx.setAlpha(CGFloat(clamp(alpha, 0.0, 1.0)))
        ctx.beginTransparencyLayer(auxiliaryInfo: nil)

        p.outline.setStroke()
        tailPath.lineWidth = 15.0
        tailPath.stroke()

        let tailBody = (variant == .calico) ? NSColor(srgbRed: 234/255.0, green: 146/255.0, blue: 72/255.0, alpha: 1) : p.furBase
        tailBody.setStroke()
        tailPath.lineWidth = 10.2
        tailPath.stroke()

        if variant == .orange {
            NSColor(srgbRed: 184/255.0, green: 92/255.0, blue: 30/255.0, alpha: 0.72).setStroke()
            let ring = NSBezierPath()
            ring.lineWidth = 2.8
            ring.lineCapStyle = .round
            ring.move(to: NSPoint(x: cx + 63 + sway1 * 0.45, y: cy + 25))
            ring.line(to: NSPoint(x: cx + 69.5 + sway1 * 0.55, y: cy + 22))
            ring.move(to: NSPoint(x: cx + 63.5 + sway1 * 0.75, y: cy + 12))
            ring.line(to: NSPoint(x: cx + 70 + sway1 * 0.85, y: cy + 10))
            ring.stroke()
        }

        p.pawBase.setStroke()
        drawQuadraticStroke(from: NSPoint(x: cx + 66.5 + (sway1 + sway2) * 0.48, y: cy + 2), control: NSPoint(x: cx + 65.5 + sway2 * 0.85, y: cy - 3.5), to: tip, lineWidth: 9.2)

        ctx.endTransparencyLayer()
        ctx.restoreGState()
    }

    private func drawCurledTail(ctx: CGContext, cx: CGFloat, cy: CGFloat, p: CatPalette) {
        let curl = CGFloat(smoothStep(0.10, 0.90, sleepBlend))
        let tipY = cy + 37 - 22 * curl
        let curve = NSBezierPath()
        curve.lineCapStyle = .round
        curve.move(to: NSPoint(x: cx + 50, y: cy + 39))
        curve.curve(to: NSPoint(x: cx - 30, y: cy + 40), controlPoint1: NSPoint(x: cx + 55, y: cy + 61), controlPoint2: NSPoint(x: cx - 37, y: cy + 65))
        curve.curve(to: NSPoint(x: cx - 7, y: tipY), controlPoint1: NSPoint(x: cx - 28, y: tipY + 8), controlPoint2: NSPoint(x: cx - 19, y: tipY))
        ctx.saveGState()
        ctx.setAlpha(curl)
        ctx.beginTransparencyLayer(auxiliaryInfo: nil)
        p.outline.setStroke()
        curve.lineWidth = 16
        curve.stroke()
        p.furShadow.setStroke()
        curve.lineWidth = 11
        curve.stroke()
        let tip = NSBezierPath()
        tip.lineCapStyle = .round
        tip.lineWidth = 10
        tip.move(to: NSPoint(x: cx - 17, y: tipY + 2.4))
        tip.line(to: NSPoint(x: cx - 7, y: tipY))
        p.pawBase.setStroke()
        tip.stroke()
        ctx.endTransparencyLayer()
        ctx.restoreGState()
    }

    private func drawAccessory(_ accessory: CatAccessoryKind, cx: CGFloat, cy: CGFloat, isChubby: Bool, outline: NSColor) {
        switch accessory {
        case .none:
            return
        case .roundGlasses:
            let ox: CGFloat = isChubby ? 21.5 : 19.5
            let ey = cy - 2.0
            NSColor(srgbRed: 0.90, green: 0.96, blue: 1.0, alpha: 0.22).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - ox - 12.5, y: ey - 12.5, width: 25, height: 25)).fill()
            NSBezierPath(ovalIn: NSRect(x: cx + ox - 12.5, y: ey - 12.5, width: 25, height: 25)).fill()
            NSColor(srgbRed: 0.78, green: 0.56, blue: 0.30, alpha: 1).setStroke()
            let frame = NSBezierPath()
            frame.lineWidth = 2.4
            frame.appendOval(in: NSRect(x: cx - ox - 12.5, y: ey - 12.5, width: 25, height: 25))
            frame.appendOval(in: NSRect(x: cx + ox - 12.5, y: ey - 12.5, width: 25, height: 25))
            frame.move(to: NSPoint(x: cx - ox + 12.5, y: ey - 1))
            frame.line(to: NSPoint(x: cx + ox - 12.5, y: ey - 1))
            frame.stroke()
        case .bowTie:
            let by = cy + 36.0
            let fillCol = NSColor(srgbRed: 0.84, green: 0.32, blue: 0.36, alpha: 1)
            fillCol.setFill()
            outline.setStroke()
            let leftWing = NSBezierPath()
            leftWing.move(to: NSPoint(x: cx - 3, y: by))
            leftWing.line(to: NSPoint(x: cx - 18, y: by - 8))
            leftWing.line(to: NSPoint(x: cx - 18, y: by + 8))
            leftWing.close(); leftWing.lineWidth = 2.0; leftWing.fill(); leftWing.stroke()
            let rightWing = NSBezierPath()
            rightWing.move(to: NSPoint(x: cx + 3, y: by))
            rightWing.line(to: NSPoint(x: cx + 18, y: by - 8))
            rightWing.line(to: NSPoint(x: cx + 18, y: by + 8))
            rightWing.close(); rightWing.lineWidth = 2.0; rightWing.fill(); rightWing.stroke()
            let knot = NSBezierPath(ovalIn: NSRect(x: cx - 5, y: by - 5, width: 10, height: 10))
            knot.lineWidth = 2.0; knot.fill(); knot.stroke()
        case .headphones:
            let rx: CGFloat = isChubby ? 62 : 57
            let band = NSBezierPath()
            band.lineWidth = 5.5; band.lineCapStyle = .round
            band.move(to: NSPoint(x: cx - rx + 2, y: cy - 6))
            band.curve(to: NSPoint(x: cx + rx - 2, y: cy - 6), controlPoint1: NSPoint(x: cx - rx + 4, y: cy - 66), controlPoint2: NSPoint(x: cx + rx - 4, y: cy - 66))
            NSColor(srgbRed: 0.24, green: 0.25, blue: 0.30, alpha: 1).setStroke()
            band.stroke()
            for side: CGFloat in [-1, 1] {
                let cup = NSBezierPath(roundedRect: NSRect(x: cx + side * rx - 8, y: cy - 12, width: 16, height: 28), xRadius: 7, yRadius: 7)
                NSColor(srgbRed: 0.80, green: 0.47, blue: 0.36, alpha: 1).setFill()
                cup.fill()
                outline.setStroke()
                cup.lineWidth = 2.2
                cup.stroke()
            }
        case .miniCrown:
            let topY = cy - (isChubby ? 46 : 44) - 2
            let crown = NSBezierPath()
            crown.move(to: NSPoint(x: cx - 16, y: topY + 2))
            crown.line(to: NSPoint(x: cx - 20, y: topY - 14))
            crown.line(to: NSPoint(x: cx - 8, y: topY - 6))
            crown.line(to: NSPoint(x: cx, y: topY - 19))
            crown.line(to: NSPoint(x: cx + 8, y: topY - 6))
            crown.line(to: NSPoint(x: cx + 20, y: topY - 14))
            crown.line(to: NSPoint(x: cx + 16, y: topY + 2))
            crown.close()
            NSColor(srgbRed: 0.98, green: 0.78, blue: 0.24, alpha: 1).setFill()
            crown.fill()
            outline.setStroke()
            crown.lineWidth = 2.2; crown.lineJoinStyle = .round; crown.stroke()
            NSColor(srgbRed: 0.90, green: 0.28, blue: 0.36, alpha: 1).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - 3, y: topY - 7, width: 6, height: 6)).fill()
        }
    }

    private func drawDeskAndKeyboard(ctx: CGContext, p: CatPalette) {
        // Desk mat
        let deskRect = NSRect(x: 12, y: 214, width: 376, height: 148)
        let deskPath = NSBezierPath(roundedRect: deskRect, xRadius: 18, yRadius: 18)
        p.deskTop.setFill()
        deskPath.fill()
        p.deskEdge.setStroke()
        deskPath.lineWidth = 2.4
        deskPath.stroke()

        // Keyboard frame
        let kbRect = NSRect(x: kbX, y: kbY, width: kbW, height: kbH)
        let kbPath = NSBezierPath(roundedRect: kbRect, xRadius: 11, yRadius: 11)
        p.kbBody.setFill()
        kbPath.fill()
        p.kbRim.setStroke()
        kbPath.lineWidth = 2.0
        kbPath.stroke()

        let innerW = kbW - kbPadX * 2
        let innerH = kbH - kbPadY * 2
        let unitW = innerW / CGFloat(FullKeyboardModel.totalUnitsX)
        let rowH = innerH / CGFloat(FullKeyboardModel.rowCount)

        for key in keyboard.keys {
            let rx = kbX + kbPadX + CGFloat(key.x) * unitW + 1.0
            let ry = kbY + kbPadY + CGFloat(key.y) * rowH + 1.0
            let rw = max(4, CGFloat(key.width) * unitW - 2.0)
            let rh = max(4, rowH - 2.2)
            let rect = NSRect(x: rx, y: ry, width: rw, height: rh)
            let cap = NSBezierPath(roundedRect: rect, xRadius: 3.2, yRadius: 3.2)

            let baseFill = key.isModifier ? p.keyCapMod : p.keyCap
            let lit = key.glow > 0.05
            if lit {
                baseFill.blended(withFraction: CGFloat(key.glow), of: p.keyCapLit)?.setFill()
            } else {
                baseFill.setFill()
            }
            cap.fill()
            (lit ? p.keyCapLitGlow : p.keyCapBorder).setStroke()
            cap.lineWidth = lit ? 1.4 : 0.9
            cap.stroke()

            if !useCompactLegends || key.width >= 1.5 {
                let fontSize: CGFloat = key.label.count > 2 ? 5.6 : 6.8
                let attrs: [NSAttributedString.Key: Any] = [
                    .font: NSFont.systemFont(ofSize: fontSize, weight: .semibold),
                    .foregroundColor: lit ? p.keyLegendLit : p.keyLegend
                ]
                let ns = key.label as NSString
                let sz = ns.size(withAttributes: attrs)
                ns.draw(at: NSPoint(x: rect.midX - sz.width * 0.5, y: rect.midY - sz.height * 0.5), withAttributes: attrs)
            }
        }
    }

    private func drawWirelessMouse(ctx: CGContext, p: CatPalette) {
        let mx = CGFloat(66.0 - mouseCurrX * 15.0)
        let my = CGFloat(276.0 - mouseCurrY * 13.0)
        let rect = NSRect(x: mx - 18, y: my - 26, width: 36, height: 52)
        let body = NSBezierPath(roundedRect: rect, xRadius: 17, yRadius: 17)
        (mouseClickPress > 0.15 ? p.mouseLit : p.mouseBody).setFill()
        body.fill()
        p.mouseBorder.setStroke()
        body.lineWidth = 2.0
        body.stroke()

        // Split & wheel
        let split = NSBezierPath()
        split.move(to: NSPoint(x: mx - 16, y: my - 6)); split.line(to: NSPoint(x: mx + 16, y: my - 6))
        split.move(to: NSPoint(x: mx, y: my - 25)); split.line(to: NSPoint(x: mx, y: my - 6))
        split.lineWidth = 1.2
        split.stroke()

        p.mouseBorder.setFill()
        NSBezierPath(roundedRect: NSRect(x: mx - 2.3, y: my - 19 + CGFloat(mouseWheelNudge), width: 4.6, height: 9), xRadius: 2.2, yRadius: 2.2).fill()
    }

    private func drawPaws(ctx: CGContext, p: CatPalette, variant: CatVariant, isWaving: Bool) {
        let isDarkCoat = variant.isDarkMood
        let breath = sin(breathPhase) * (1.5 - sleepBlend * 0.45)

        let catLeftKeyX = Double(kbX + kbPadX) + (1.0 - leftCurrNormX) * Double(kbW - kbPadX * 2)
        let catLeftKeyY = Double(kbY + kbPadY) + (1.0 - leftCurrNormY) * Double(kbH - kbPadY * 2) - 4.0
        let catRightKeyX = Double(kbX + kbPadX) + (1.0 - rightCurrNormX) * Double(kbW - kbPadX * 2)
        let catRightKeyY = Double(kbY + kbPadY) + (1.0 - rightCurrNormY) * Double(kbH - kbPadY * 2)

        let rightRaisedX = 136.0 + sleepBlend * 38.0
        let rightRaisedY = 210.0 + sleepBlend * 10.0 + breath
        if isWaving {
            let wavePhase = elapsed * 14.0
            drawSinglePaw(ctx: ctx, x: CGFloat(rightRaisedX - 16 + sin(wavePhase) * 10), y: CGFloat(rightRaisedY - 22), angleDeg: -28 + sin(wavePhase) * 20, p: p, isDarkCoat: isDarkCoat, showBeans: true)
        } else {
            let rightArc = sin(clamp(rightPawDown, 0.0, 1.0) * .pi) * (rightHeavyTap ? 15.0 : 9.5)
            let kbXPos = lerp(rightRaisedX, catRightKeyX, rightPawDown)
            let kbYPos = lerp(rightRaisedY, catRightKeyY, rightPawDown) - rightArc * (1.0 - mouseModeBlend)
            let mouseXPos = 68.0 - mouseCurrX * 15.0
            let mouseYPos = 278.0 - mouseCurrY * 13.0 + mouseClickPress * 4.5
            let rx = lerp(kbXPos, mouseXPos, mouseModeBlend)
            let ry = lerp(kbYPos, mouseYPos, mouseModeBlend)
            let rRot = lerp(lerp(-18.0, 6.0, rightPawDown), 8.0 - mouseCurrX * 7.0, mouseModeBlend)
            drawSinglePaw(ctx: ctx, x: CGFloat(rx), y: CGFloat(ry), angleDeg: rRot, p: p, isDarkCoat: isDarkCoat,
                          showBeans: mouseModeBlend < 0.35 && rightPawDown < 0.45 && sleepBlend < 0.55,
                          press: lerp(rightPawDown + rightImpact * 0.35, mouseClickPress, mouseModeBlend))
        }

        let leftRaisedX = 266.0 - sleepBlend * 43.0
        let leftRaisedY = 208.0 + sleepBlend * 11.0 + breath
        let leftArc = sin(clamp(leftPawDown, 0.0, 1.0) * .pi) * (leftHeavyTap ? 15.0 : 9.5)
        let lx = lerp(leftRaisedX, catLeftKeyX, leftPawDown)
        let ly = lerp(leftRaisedY, catLeftKeyY, leftPawDown) - leftArc
        let lRot = lerp(18.0, -6.0, leftPawDown)
        drawSinglePaw(ctx: ctx, x: CGFloat(lx), y: CGFloat(ly), angleDeg: lRot, p: p, isDarkCoat: isDarkCoat,
                      showBeans: leftPawDown < 0.45 && sleepBlend < 0.55, press: leftPawDown + leftImpact * 0.35)
    }

    private func drawSinglePaw(ctx: CGContext, x: CGFloat, y: CGFloat, angleDeg: Double, p: CatPalette, isDarkCoat: Bool, showBeans: Bool, press: Double = 0) {
        let squash = clamp(press, 0.0, 1.35)
        ctx.saveGState()
        ctx.translateBy(x: x, y: y)
        ctx.rotate(by: CGFloat(angleDeg * .pi / 180.0))

        ctx.translateBy(x: 0, y: 10)
        ctx.scaleBy(x: CGFloat(1 + 0.09 * squash), y: CGFloat(1 - 0.16 * squash))
        ctx.translateBy(x: 0, y: -10)
        let paw = NSBezierPath(ovalIn: NSRect(x: -16, y: -13.5, width: 32, height: 27))
        if isDarkCoat {
            p.furRim.setStroke()
            paw.lineWidth = 4.4
            paw.stroke()
        }
        p.pawBase.setFill()
        paw.fill()
        p.outline.setStroke()
        paw.lineWidth = 2.7
        paw.stroke()

        if showBeans {
            p.pawPad.setFill()
            NSBezierPath(ovalIn: NSRect(x: -5.6, y: -1.8, width: 11.2, height: 8.4)).fill()
            NSBezierPath(ovalIn: NSRect(x: -8.8, y: -7.5, width: 5.0, height: 5.6)).fill()
            NSBezierPath(ovalIn: NSRect(x: -2.5, y: -9.5, width: 5.0, height: 5.8)).fill()
            NSBezierPath(ovalIn: NSRect(x: 3.8, y: -7.5, width: 5.0, height: 5.6)).fill()
        } else {
            p.furLight.withAlphaComponent(0.28).setFill()
            NSBezierPath(ovalIn: NSRect(x: -9.5, y: -7.6, width: 13.0, height: 7.2)).fill()
            let dimple = NSBezierPath()
            dimple.lineWidth = 1.9
            dimple.lineCapStyle = .round
            dimple.move(to: NSPoint(x: -4.8, y: 6.5)); dimple.line(to: NSPoint(x: -4.8, y: 11.4))
            dimple.move(to: NSPoint(x: 4.8, y: 6.5)); dimple.line(to: NSPoint(x: 4.8, y: 11.4))
            p.outline.setStroke()
            dimple.stroke()
        }
        ctx.restoreGState()
    }

    private func drawSleepZzz(ctx: CGContext, p: CatPalette, alpha: Double) {
        for i in 0..<3 {
            let phase = (elapsed * 0.45 + Double(i) * 0.33).truncatingRemainder(dividingBy: 1.0)
            let zx = CGFloat(274.0 + phase * 22.0 + sin(phase * 5.0) * 4.0)
            let zy = CGFloat(152.0 - phase * 42.0)
            let zAlpha = CGFloat(clamp(sin(phase * .pi) * alpha, 0.0, 1.0))
            let attrs: [NSAttributedString.Key: Any] = [
                .font: NSFont.boldSystemFont(ofSize: CGFloat(11 + i * 3)),
                .foregroundColor: p.bubbleBorder.withAlphaComponent(zAlpha)
            ]
            ((i == 2 ? "Z" : "z") as NSString).draw(at: NSPoint(x: zx, y: zy), withAttributes: attrs)
        }
    }

    private func drawTopBadge(ctx: CGContext, text: String, bg: NSColor, border: NSColor, textCol: NSColor, alpha: Double) {
        let attrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 10.5, weight: .semibold),
            .foregroundColor: textCol.withAlphaComponent(CGFloat(alpha))
        ]
        let ns = text as NSString
        let sz = ns.size(withAttributes: attrs)
        let w = sz.width + 18
        let h: CGFloat = 22
        let rect = NSRect(x: 386 - w, y: 12, width: w, height: h)
        let pill = NSBezierPath(roundedRect: rect, xRadius: 11, yRadius: 11)
        bg.withAlphaComponent(CGFloat(alpha * 0.94)).setFill()
        pill.fill()
        border.withAlphaComponent(CGFloat(alpha * 0.85)).setStroke()
        pill.lineWidth = 1.2
        pill.stroke()
        ns.draw(at: NSPoint(x: rect.minX + 9, y: rect.midY - sz.height * 0.5), withAttributes: attrs)
    }

    private func drawParticles(ctx: CGContext) {
        for pt in particles {
            let alpha = CGFloat(max(0.0, 1.0 - pt.age / pt.life))
            let attrs: [NSAttributedString.Key: Any] = [
                .font: NSFont.systemFont(ofSize: CGFloat(pt.size * 1.7)),
                .foregroundColor: pt.color.withAlphaComponent(alpha)
            ]
            ((pt.isHeart ? "♥" : "✦") as NSString).draw(at: NSPoint(x: CGFloat(pt.x), y: CGFloat(pt.y)), withAttributes: attrs)
        }
    }

    private func drawBubbles(ctx: CGContext, p: CatPalette) {
        for (idx, b) in bubbles.enumerated() {
            let t = b.age / b.maxAge
            let fade = t > 0.78 ? max(0.0, (1.0 - t) / 0.22) : min(1.0, b.age / 0.12)
            let rise = t * 18.0 + Double(bubbles.count - 1 - idx) * 26.0
            let bg: NSColor
            let border: NSColor
            switch b.kind {
            case .input: bg = p.bubbleBg; border = p.bubbleBorder
            case .privacy: bg = p.bubblePrivacyBg; border = p.bubblePrivacyBorder
            case .shift: bg = p.bubbleShiftBg; border = p.bubbleShiftBorder
            case .reminder: bg = p.bubbleReminderBg; border = p.bubbleReminderBorder
            }

            let attrs: [NSAttributedString.Key: Any] = [
                .font: NSFont.systemFont(ofSize: 12.0, weight: .semibold),
                .foregroundColor: p.bubbleText.withAlphaComponent(CGFloat(fade))
            ]
            let ns = b.text as NSString
            let sz = ns.size(withAttributes: attrs)
            let w = min(340, sz.width + 20)
            let h: CGFloat = 26
            let cx = CGFloat(202.0 + b.offsetX)
            let y = CGFloat(max(8.0, 92.0 - rise))
            let rect = NSRect(x: clamp(Double(cx - w * 0.5), 14.0, Double(386 - w)), y: Double(y), width: Double(w), height: Double(h))

            let path = NSBezierPath(roundedRect: rect, xRadius: 12, yRadius: 12)
            bg.withAlphaComponent(CGFloat(fade * 0.96)).setFill()
            path.fill()
            border.withAlphaComponent(CGFloat(fade)).setStroke()
            path.lineWidth = 1.6
            path.stroke()

            ns.draw(at: NSPoint(x: rect.minX + 10, y: rect.midY - sz.height * 0.5), withAttributes: attrs)
        }
    }

    private func drawHoverToolbar(ctx: CGContext, p: CatPalette) {
        let a = CGFloat(toolbarBlend)
        let rects = toolbarRects()
        guard let first = rects.first?.1, let last = rects.last?.1 else { return }
        let barRect = NSRect(x: first.minX - 6, y: first.minY - 3, width: last.maxX - first.minX + 12, height: first.height + 6)
        let bar = NSBezierPath(roundedRect: barRect, xRadius: 12, yRadius: 12)
        p.bubbleBg.withAlphaComponent(a * 0.94).setFill()
        bar.fill()
        p.bubbleBorder.withAlphaComponent(a * 0.75).setStroke()
        bar.lineWidth = 1.2
        bar.stroke()

        let icons: [(WidgetToolbarAction, String, Bool)] = [
            (.nextCat, "🐱", false),
            (.toggleSound, isSoundEnabled ? "🔊" : "🔇", !isSoundEnabled),
            (.togglePrivacy, "🔒", isPrivacyActive),
            (.toggleLock, isLockedClickThrough ? "📌" : "🔓", isLockedClickThrough),
            (.openSettings, "⚙", false)
        ]

        for ((act, rect), (_, glyph, active)) in zip(rects, icons) {
            let hovered = (act == hoveredToolbarAction)
            if hovered || active {
                let bg = active
                    ? NSColor(srgbRed: 0.80, green: 0.47, blue: 0.36, alpha: a * 0.28)
                    : p.bubbleBorder.withAlphaComponent(a * 0.18)
                bg.setFill()
                NSBezierPath(roundedRect: rect, xRadius: 7, yRadius: 7).fill()
            }
            let attrs: [NSAttributedString.Key: Any] = [
                .font: NSFont.systemFont(ofSize: 12.5),
                .foregroundColor: p.bubbleText.withAlphaComponent(a)
            ]
            let ns = glyph as NSString
            let sz = ns.size(withAttributes: attrs)
            ns.draw(at: NSPoint(x: rect.midX - sz.width * 0.5, y: rect.midY - sz.height * 0.5), withAttributes: attrs)
        }
    }

    private func drawAltBanner(ctx: CGContext, p: CatPalette) {
        let attrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 10.5, weight: .semibold),
            .foregroundColor: NSColor.white
        ]
        let ns = "⌥ 临时解锁拖拽中" as NSString
        let sz = ns.size(withAttributes: attrs)
        let rect = NSRect(x: (CatCanvasView.logicalWidth - sz.width - 18) * 0.5, y: 12, width: sz.width + 18, height: 22)
        let path = NSBezierPath(roundedRect: rect, xRadius: 11, yRadius: 11)
        NSColor(srgbRed: 0.80, green: 0.47, blue: 0.36, alpha: 0.94).setFill()
        path.fill()
        ns.draw(at: NSPoint(x: rect.minX + 9, y: rect.midY - sz.height * 0.5), withAttributes: attrs)
    }

    private func appendQuad(to path: NSBezierPath, from p0: NSPoint, control c: NSPoint, to p2: NSPoint) {
        let cp1 = NSPoint(x: p0.x + (c.x - p0.x) * (2.0 / 3.0), y: p0.y + (c.y - p0.y) * (2.0 / 3.0))
        let cp2 = NSPoint(x: p2.x + (c.x - p2.x) * (2.0 / 3.0), y: p2.y + (c.y - p2.y) * (2.0 / 3.0))
        path.curve(to: p2, controlPoint1: cp1, controlPoint2: cp2)
    }

    private func drawQuadraticStroke(from p0: NSPoint, control c: NSPoint, to p2: NSPoint, lineWidth: CGFloat) {
        let path = NSBezierPath()
        path.lineWidth = lineWidth
        path.lineCapStyle = .round
        path.move(to: p0)
        appendQuad(to: path, from: p0, control: c, to: p2)
        path.stroke()
    }

    private func drawLinearGradient(ctx: CGContext, from start: NSPoint, to end: NSPoint, colors: [NSColor]) {
        guard colors.count >= 2 else { return }
        let cgColors = colors.map { ($0.usingColorSpace(.sRGB) ?? $0).cgColor } as CFArray
        let locs: [CGFloat] = (0..<colors.count).map { CGFloat($0) / CGFloat(colors.count - 1) }
        guard let cs = CGColorSpace(name: CGColorSpace.sRGB),
              let grad = CGGradient(colorsSpace: cs, colors: cgColors, locations: locs) else { return }
        ctx.drawLinearGradient(grad, start: start, end: end, options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
    }

    private func drawRadialGlow(ctx: CGContext, center: NSPoint, rx: CGFloat, ry: CGFloat, inner: NSColor) {
        drawRadialStops(ctx: ctx, center: center, rx: rx, ry: ry, stops: [(0.0, inner), (1.0, inner.withAlphaComponent(0))])
    }

    private func drawRadialStops(ctx: CGContext, center: NSPoint, rx: CGFloat, ry: CGFloat, stops: [(CGFloat, NSColor)]) {
        let cgColors = stops.map { ($0.1.usingColorSpace(.sRGB) ?? $0.1).cgColor } as CFArray
        let locs = stops.map { $0.0 }
        guard let cs = CGColorSpace(name: CGColorSpace.sRGB),
              let grad = CGGradient(colorsSpace: cs, colors: cgColors, locations: locs) else { return }
        ctx.saveGState()
        ctx.translateBy(x: center.x, y: center.y)
        ctx.scaleBy(x: 1.0, y: ry / max(0.01, rx))
        ctx.drawRadialGradient(grad, startCenter: .zero, startRadius: 0, endCenter: .zero, endRadius: rx, options: [])
        ctx.restoreGState()
    }

    private func clamp(_ v: Double, _ lo: Double, _ hi: Double) -> Double {
        min(max(v, lo), hi)
    }

    private func lerp(_ a: Double, _ b: Double, _ t: Double) -> Double {
        a + (b - a) * t
    }

    private func damp(_ current: Double, _ target: Double, lambda: Double, dt: Double) -> Double {
        lerp(current, target, 1.0 - exp(-lambda * dt))
    }

    private func stepSpring(_ value: inout Double, _ velocity: inout Double, target: Double, stiffness: Double, damping: Double, dt: Double) {
        let steps = dt > 0.022 ? 2 : 1
        let subDt = dt / Double(steps)
        for _ in 0..<steps {
            let accel = stiffness * (target - value) - damping * velocity
            velocity += accel * subDt
            value += velocity * subDt
        }
    }

    private func smoothStep(_ edge0: Double, _ edge1: Double, _ x: Double) -> Double {
        let t = clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0)
        return t * t * (3.0 - 2.0 * t)
    }
}
