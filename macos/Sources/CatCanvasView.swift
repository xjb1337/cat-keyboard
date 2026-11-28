import AppKit
import CoreGraphics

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
            leftSparkTimer = 0
            rightSparkTimer = 0
            altPawToggle = false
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
    var onRequestContextMenu: ((NSEvent) -> Void)?

    // Animation state (using continuous integrated breathPhase + C1 smooth wake curve)
    private var elapsed: Double = 0
    private var breathPhase: Double = 0
    private var idleSeconds: Double = 0
    private(set) var isSleeping: Bool = false
    private var nextScrollFlick = 0.0
    private var sleepBlend: Double = 0
    private var wakeBounce: Double = 0
    private var wakeStrength: Double = 0

    private var blinkCountdown: Double = 2.6
    private var blinkProgress: Double = 0
    private var earTwitchCountdown: Double = 4.0
    private var leftEarAngle: Double = 0
    private var rightEarAngle: Double = 0

    private var leftPawDown: Double = 0
    private var rightPawDown: Double = 0
    private var leftPawHold: Double = 0
    private var rightPawHold: Double = 0
    private var leftTargetNormX: Double = 0.25
    private var leftTargetNormY: Double = 0.50
    private var rightTargetNormX: Double = 0.72
    private var rightTargetNormY: Double = 0.50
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
        if !isPrivacyActive, let code = keyCode {
            side = MacKeyFormatter.pawSide(for: code)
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
            leftPawDown = 1.0
            leftPawHold = 0.11
            leftSparkTimer = 0.14
        } else {
            mouseActivityTimer = 0
            rightTargetNormX = clamp(normX, 0.48, 0.96)
            rightTargetNormY = clamp(normY, 0.08, 0.94)
            rightPawDown = 1.0
            rightPawHold = 0.11
            rightSparkTimer = 0.14
        }
    }

    func onKeyUp(keyCode: Int) {
        keyboard.onKeyUp(keyCode)
    }

    func onMouseMove(normX: Double, normY: Double) {
        if abs(normX - mouseTargetX) > 0.015 || abs(normY - mouseTargetY) > 0.015 {
            mouseTargetX = clamp(normX, -1.0, 1.0)
            mouseTargetY = clamp(normY, -1.0, 1.0)
            if isSleeping { return }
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
    }

    func onMouseScroll(delta: Int) {
        if isSleeping {
            if elapsed >= nextScrollFlick {
                if delta > 0 { leftEarAngle = -8 } else { rightEarAngle = 8 }
                nextScrollFlick = elapsed + 0.65
            }
            return
        }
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
                leftEarAngle = -4.5 * wakeStrength
                rightEarAngle = 4.5 * wakeStrength
                blinkProgress = 0
                if blinkCountdown < 1.2 { blinkCountdown = 1.2 }
            }
        }
        idleSeconds = 0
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
        guard isDraggingWindow, let win = window else { return }
        let cur = NSEvent.mouseLocation
        let dx = cur.x - dragStartScreenPoint.x
        let dy = cur.y - dragStartScreenPoint.y
        win.setFrameOrigin(NSPoint(x: dragStartWindowOrigin.x + dx, y: dragStartWindowOrigin.y + dy))
    }

    override func mouseUp(with event: NSEvent) {
        guard isDraggingWindow else { return }
        isDraggingWindow = false
        let cur = NSEvent.mouseLocation
        let dist = hypot(cur.x - dragStartScreenPoint.x, cur.y - dragStartScreenPoint.y)
        if dist > 3.0 {
            onDragFinished?()
        } else {
            handleCatPetClick(at: mouseDownLocalPoint)
        }
    }

    override func rightMouseUp(with event: NSEvent) {
        if isLockedClickThrough && !isAltTempUnlockActive { return }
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
        idleSeconds += dt
        keyboard.update(dt: dt)

        if idleSeconds > 25.0 && !isHandoverActive {
            isSleeping = true
        }
        let sleepTarget = isSleeping ? 1.0 : 0.0
        let sleepRate = isSleeping ? 1.8 : 3.2
        sleepBlend += (sleepTarget - sleepBlend) * min(1.0, dt * sleepRate)

        let breathRate = 1.9 - sleepBlend * 0.75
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
        excitement += (targetExcite - excitement) * min(1.0, dt * 5.0)

        if blinkProgress > 0 {
            blinkProgress = max(0.0, blinkProgress - dt * (idleSeconds > 8 ? 2.4 : 5.0))
        } else {
            blinkCountdown -= dt
            if blinkCountdown <= 0 {
                blinkProgress = 1.0
                blinkCountdown = 2.1 + Double.random(in: 0...3.8)
            }
        }

        earTwitchCountdown -= dt
        if earTwitchCountdown <= 0 {
            if Bool.random() { leftEarAngle = -10.0 } else { rightEarAngle = 10.0 }
            earTwitchCountdown = 3.0 + Double.random(in: 0...5.0)
        }
        leftEarAngle += (0 - leftEarAngle) * min(1.0, dt * 9.0)
        rightEarAngle += (0 - rightEarAngle) * min(1.0, dt * 9.0)

        if leftPawHold > 0 { leftPawHold = max(0, leftPawHold - dt) }
        else { leftPawDown = max(0, leftPawDown - dt * 11.0) }
        if rightPawHold > 0 { rightPawHold = max(0, rightPawHold - dt) }
        else { rightPawDown = max(0, rightPawDown - dt * 11.0) }

        leftSparkTimer = max(0, leftSparkTimer - dt)
        rightSparkTimer = max(0, rightSparkTimer - dt)

        mouseActivityTimer = max(0, mouseActivityTimer - dt)
        let mouseTarget = mouseActivityTimer > 0 ? 1.0 : 0.0
        mouseModeBlend += (mouseTarget - mouseModeBlend) * min(1.0, dt * 8.0)
        mouseCurrX += (mouseTargetX - mouseCurrX) * min(1.0, dt * 14.0)
        mouseCurrY += (mouseTargetY - mouseCurrY) * min(1.0, dt * 14.0)
        mouseClickPress = max(0, mouseClickPress - dt * 9.0)
        mouseWheelNudge += (0 - mouseWheelNudge) * min(1.0, dt * 12.0)

        petIntensity = max(0, petIntensity - dt * 0.9)
        noseBoopTimer = max(0, noseBoopTimer - dt * 2.5)
        typingActivityTimer = max(0, typingActivityTimer - dt)

        cursorNearBlend += ((isCursorInside ? 1.0 : 0.0) - cursorNearBlend) * min(1.0, dt * 6.0)
        let toolbarTarget = (isCursorInside && (!isLockedClickThrough || isAltTempUnlockActive)) ? 1.0 : 0.0
        toolbarBlend += (toolbarTarget - toolbarBlend) * min(1.0, dt * 9.0)

        let statsTarget: Double
        switch statsOverlayMode {
        case .always: statsTarget = 1.0
        case .off: statsTarget = 0.0
        case .smartHover: statsTarget = (isCursorInside || typingActivityTimer > 0) ? 1.0 : 0.0
        }
        statsPillBlend += (statsTarget - statsPillBlend) * min(1.0, dt * 6.5)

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
        drawDeskAndKeyboard(ctx: ctx, p: pal)
        drawWirelessMouse(ctx: ctx, p: pal)

        // 3. Paws on top of keyboard/mouse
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

    func wardrobePortrait(for cat: CatVariant, outfit: CatOutfit) -> NSImage {
        NSImage(size: NSSize(width: 176, height: 151), flipped: true) { _ in
            guard let ctx = NSGraphicsContext.current?.cgContext else { return false }
            ctx.saveGState()
            ctx.translateBy(x: -113, y: -91)
            let palette = CatPalette.forVariant(cat, keyboardTheme: .auto)
            self.drawCat(ctx: ctx, p: palette, variant: cat, isWaving: false, outfit: outfit)
            self.drawPaws(ctx: ctx, p: palette, variant: cat, isWaving: false)
            ctx.restoreGState()
            return true
        }
    }

    private func drawCat(ctx: CGContext, p: CatPalette, variant: CatVariant, isWaving: Bool, outfit: CatOutfit) {
        let isDarkCoat = variant.isDarkMood
        let isChubby = (variant == .black || variant == .orange)

        let breath = sin(breathPhase) * (2.0 - sleepBlend * 0.5)
        let sleepDipY = sleepBlend * 11.0
        let wakeT = 1.0 - wakeBounce
        let wakeWave = wakeBounce > 0 ? sin(wakeT * .pi) : 0.0
        let wakePopY = -(wakeWave * wakeWave) * 3.2 * wakeStrength
        let typingBounce = (leftPawDown + rightPawDown) * 1.3
        let purrX = petIntensity > 0.12 ? sin(elapsed * 32.0) * petIntensity * 0.75 : 0.0
        let purrY = petIntensity > 0.12 ? cos(elapsed * 26.0) * petIntensity * 0.45 : 0.0

        let cx = CGFloat(202.0 - sleepBlend * 5.0 + purrX)
        let cy = CGFloat(176.0 + breath + sleepDipY + wakePopY + typingBounce + purrY)

        let mouseTilt = -(mouseCurrX * mouseModeBlend * 2.6)
        let cursorTilt = cursorNearBlend * cursorGazeX * 3.4 + sin(elapsed * 4.5) * petIntensity * 2.8
        let headTiltDeg = sin(elapsed * 0.9) + sleepBlend * 9.0 + lerp(mouseTilt, cursorTilt, cursorNearBlend)

        ctx.saveGState()
        ctx.translateBy(x: cx, y: cy + 32)
        ctx.rotate(by: CGFloat(headTiltDeg * .pi / 180.0))
        ctx.translateBy(x: -cx, y: -(cy + 32))

        // Ears
        let earOffX: CGFloat = isChubby ? 39 : 35
        let earOffY: CGFloat = isChubby ? -25 : -28
        let earScale: CGFloat = variant == .white ? 1.14 : (isChubby ? 0.92 : 1.02)
        drawEar(ctx: ctx, x: cx - earOffX, y: cy + earOffY, angleDeg: -19 + leftEarAngle - petIntensity * 6.0, scale: earScale, outer: p.earOuter, inner: p.innerEar, outline: p.outline)
        drawEar(ctx: ctx, x: cx + earOffX, y: cy + earOffY, angleDeg: 19 + rightEarAngle + petIntensity * 6.0, scale: earScale, outer: p.earOuterRight, inner: p.innerEar, outline: p.outline)

        // Head & body silhouette
        let bodyPath = buildBodyPath(cx: cx, cy: cy, isChubby: isChubby)
        if isDarkCoat {
            p.furRim.setStroke()
            bodyPath.lineWidth = 5.0
            bodyPath.stroke()
        }
        p.furBase.setFill()
        bodyPath.fill()

        // Clipped coat markings
        ctx.saveGState()
        bodyPath.addClip()

        p.furShadow.withAlphaComponent(0.32).setFill()
        NSBezierPath(ovalIn: NSRect(x: cx - 14, y: cy + 2, width: 84, height: 52)).fill()

        switch variant {
        case .white:
            p.maskCenter.withAlphaComponent(0.85).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - 40, y: cy - 25, width: 80, height: 54)).fill()
            p.maskCenter.withAlphaComponent(0.45).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - 22, y: cy - 31, width: 44, height: 30)).fill()
        case .black:
            NSColor(srgbRed: 0.80, green: 0.85, blue: 0.92, alpha: 0.25).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - 34, y: cy - 34, width: 68, height: 36)).fill()
        case .orange:
            NSColor(srgbRed: 1.0, green: 0.95, blue: 0.85, alpha: 1).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - 26, y: cy, width: 52, height: 32)).fill()
            NSBezierPath(ovalIn: NSRect(x: cx - 32, y: cy + 24, width: 64, height: 48)).fill()
            NSColor(srgbRed: 0.73, green: 0.37, blue: 0.13, alpha: 0.82).setStroke()
            let stripe = NSBezierPath()
            stripe.lineWidth = 4.0
            stripe.lineCapStyle = .round
            stripe.move(to: NSPoint(x: cx, y: cy - 34)); stripe.line(to: NSPoint(x: cx, y: cy - 20))
            stripe.move(to: NSPoint(x: cx - 11, y: cy - 31)); stripe.line(to: NSPoint(x: cx - 7.5, y: cy - 19))
            stripe.move(to: NSPoint(x: cx + 11, y: cy - 31)); stripe.line(to: NSPoint(x: cx + 7.5, y: cy - 19))
            stripe.stroke()
        case .tuxedo:
            NSColor(srgbRed: 0.98, green: 0.98, blue: 0.99, alpha: 1).setFill()
            let muzzle = NSBezierPath()
            muzzle.move(to: NSPoint(x: cx, y: cy - 4))
            muzzle.line(to: NSPoint(x: cx - 34, y: cy + 26))
            muzzle.line(to: NSPoint(x: cx - 30, y: cy + 68))
            muzzle.line(to: NSPoint(x: cx + 30, y: cy + 68))
            muzzle.line(to: NSPoint(x: cx + 34, y: cy + 26))
            muzzle.close()
            muzzle.fill()
        case .calico:
            NSColor(srgbRed: 0.93, green: 0.56, blue: 0.26, alpha: 0.92).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - 64, y: cy - 44, width: 58, height: 48)).fill()
            NSColor(srgbRed: 0.22, green: 0.21, blue: 0.24, alpha: 0.92).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx + 8, y: cy - 46, width: 56, height: 44)).fill()
        }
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
        drawEyes(cx: cx, cy: cy - 2, p: p, variant: variant, isChubby: isChubby, isWaving: isWaving)
        drawNoseAndMouth(cx: cx, cy: cy + 10, p: p, variant: variant, isWaving: isWaving)
        drawWhiskers(cx: cx, cy: cy + 4, p: p, isChubby: isChubby)

        if sleepBlend > 0.10 { drawCurledTail(ctx: ctx, cx: cx, cy: cy, p: p) }

        if outfit.bow { drawAccessory(.bowTie, cx: cx, cy: cy, isChubby: isChubby, outline: p.outline) }
        if outfit.glasses { drawAccessory(.roundGlasses, cx: cx, cy: cy, isChubby: isChubby, outline: p.outline) }
        if outfit.head == .headphones { drawAccessory(.headphones, cx: cx, cy: cy, isChubby: isChubby, outline: p.outline) }
        if outfit.head == .miniCrown { drawAccessory(.miniCrown, cx: cx, cy: cy, isChubby: isChubby, outline: p.outline) }

        ctx.restoreGState()
    }

    private func buildBodyPath(cx: CGFloat, cy: CGFloat, isChubby: Bool) -> NSBezierPath {
        let rx: CGFloat = isChubby ? 62 : 57
        let ry: CGFloat = isChubby ? 46 : 44
        let path = NSBezierPath()
        path.move(to: NSPoint(x: cx - rx + 4, y: cy + 58))
        path.curve(to: NSPoint(x: cx - rx, y: cy + 4), controlPoint1: NSPoint(x: cx - rx - 6, y: cy + 36), controlPoint2: NSPoint(x: cx - rx - 4, y: cy + 16))
        path.curve(to: NSPoint(x: cx, y: cy - ry), controlPoint1: NSPoint(x: cx - rx + 2, y: cy - ry * 0.72), controlPoint2: NSPoint(x: cx - rx * 0.45, y: cy - ry))
        path.curve(to: NSPoint(x: cx + rx, y: cy + 4), controlPoint1: NSPoint(x: cx + rx * 0.45, y: cy - ry), controlPoint2: NSPoint(x: cx + rx - 2, y: cy - ry * 0.72))
        path.curve(to: NSPoint(x: cx + rx - 4, y: cy + 58), controlPoint1: NSPoint(x: cx + rx + 4, y: cy + 16), controlPoint2: NSPoint(x: cx + rx + 6, y: cy + 36))
        path.close()
        return path
    }

    private func drawEar(ctx: CGContext, x: CGFloat, y: CGFloat, angleDeg: Double, scale: CGFloat, outer: NSColor, inner: NSColor, outline: NSColor) {
        ctx.saveGState()
        ctx.translateBy(x: x, y: y)
        ctx.rotate(by: CGFloat(angleDeg * .pi / 180.0))

        let h = 30.0 * scale
        let ear = NSBezierPath()
        ear.move(to: NSPoint(x: -15, y: 12))
        ear.curve(to: NSPoint(x: 0, y: -h), controlPoint1: NSPoint(x: -14, y: -6), controlPoint2: NSPoint(x: -6, y: -h))
        ear.curve(to: NSPoint(x: 15, y: 12), controlPoint1: NSPoint(x: 6, y: -h), controlPoint2: NSPoint(x: 14, y: -6))
        ear.close()
        outer.setFill()
        ear.fill()
        outline.setStroke()
        ear.lineWidth = 3.0
        ear.lineJoinStyle = .round
        ear.stroke()

        let inn = NSBezierPath()
        inn.move(to: NSPoint(x: -8, y: 8))
        inn.line(to: NSPoint(x: 0, y: -h * 0.62))
        inn.line(to: NSPoint(x: 8, y: 8))
        inn.close()
        inner.setFill()
        inn.fill()

        ctx.restoreGState()
    }

    private func drawEyes(cx: CGFloat, cy: CGFloat, p: CatPalette, variant: CatVariant, isChubby: Bool, isWaving: Bool) {
        let offsetX: CGFloat = isChubby ? 21.5 : 19.5
        let lookX = CGFloat(lerp(-mouseCurrX * mouseModeBlend * 2.8, cursorGazeX * 3.4, cursorNearBlend))
        let lookY = CGFloat(lerp(-mouseCurrY * mouseModeBlend * 1.6, cursorGazeY * 2.3, cursorNearBlend))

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
                let arc = NSBezierPath()
                arc.lineWidth = 2.8; arc.lineCapStyle = .round
                arc.move(to: NSPoint(x: ex - 7, y: cy + 1))
                arc.curve(to: NSPoint(x: ex + 7, y: cy + 1), controlPoint1: NSPoint(x: ex - 3, y: cy + 7), controlPoint2: NSPoint(x: ex + 3, y: cy + 7))
                arc.stroke()
            }
            return
        }

        if isWaving || excitement > 0.65 || petIntensity > 0.36 {
            for side: CGFloat in [-1, 1] {
                let ex = cx + side * offsetX
                let arc = NSBezierPath()
                arc.lineWidth = 2.8; arc.lineCapStyle = .round
                arc.move(to: NSPoint(x: ex - 7, y: cy + 4))
                arc.curve(to: NSPoint(x: ex + 7, y: cy + 4), controlPoint1: NSPoint(x: ex - 3, y: cy - 5), controlPoint2: NSPoint(x: ex + 3, y: cy - 5))
                arc.stroke()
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

        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        ctx.saveGState()
        defer { ctx.restoreGState() }
        ctx.translateBy(x: 0, y: cy + 1)
        ctx.scaleBy(x: 1, y: CGFloat(1 - closure * 0.92))
        ctx.translateBy(x: 0, y: -cy - 1)
        for side: CGFloat in [-1, 1] {
            let ex = cx + side * offsetX
            let eyeRect = NSRect(x: ex - 8.5, y: cy - 8.5, width: 17, height: 17)
            p.eyeTop.setFill()
            let eyePath = NSBezierPath(ovalIn: eyeRect)
            eyePath.fill()
            p.outline.setStroke()
            eyePath.lineWidth = 1.8
            eyePath.stroke()

            p.eyePupil.setFill()
            NSBezierPath(ovalIn: NSRect(x: ex + lookX - 4.2, y: cy + lookY - 5.2, width: 8.4, height: 10.4)).fill()

            NSColor.white.setFill()
            NSBezierPath(ovalIn: NSRect(x: ex + lookX - 3.6, y: cy + lookY - 4.4, width: 3.6, height: 3.6)).fill()
            NSBezierPath(ovalIn: NSRect(x: ex + lookX + 1.4, y: cy + lookY + 1.2, width: 1.8, height: 1.8)).fill()
        }
    }

    private func drawNoseAndMouth(cx: CGFloat, cy: CGFloat, p: CatPalette, variant: CatVariant, isWaving: Bool) {
        let nose = NSBezierPath()
        nose.move(to: NSPoint(x: cx - 4.2, y: cy - 2.5))
        nose.line(to: NSPoint(x: cx + 4.2, y: cy - 2.5))
        nose.line(to: NSPoint(x: cx, y: cy + 2.5))
        nose.close()
        p.nose.setFill()
        nose.fill()

        let mouthCol = (variant == .white) ? NSColor(srgbRed: 0.93, green: 0.85, blue: 0.78, alpha: 1) : p.outline
        mouthCol.setStroke()
        let mouth = NSBezierPath()
        mouth.lineWidth = 2.3; mouth.lineCapStyle = .round
        mouth.move(to: NSPoint(x: cx - 6.5, y: cy + 4.0))
        mouth.curve(to: NSPoint(x: cx, y: cy + 3.0), controlPoint1: NSPoint(x: cx - 4.0, y: cy + 8.0), controlPoint2: NSPoint(x: cx - 1.0, y: cy + 7.5))
        mouth.curve(to: NSPoint(x: cx + 6.5, y: cy + 4.0), controlPoint1: NSPoint(x: cx + 1.0, y: cy + 7.5), controlPoint2: NSPoint(x: cx + 4.0, y: cy + 8.0))
        mouth.stroke()

        if (excitement > 0.6 || isWaving || petIntensity > 0.42) && sleepBlend < 0.3 {
            NSColor(srgbRed: 1.0, green: 0.54, blue: 0.64, alpha: 0.95).setFill()
            NSBezierPath(ovalIn: NSRect(x: cx - 3.6, y: cy + 4.5, width: 7.2, height: 6.2)).fill()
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
        let breath = sin(breathPhase) * (1.5 - sleepBlend * 0.45)

        let catLeftKeyX = Double(kbX + kbPadX) + (1.0 - leftTargetNormX) * Double(kbW - kbPadX * 2)
        let catLeftKeyY = Double(kbY + kbPadY) + (1.0 - leftTargetNormY) * Double(kbH - kbPadY * 2) - 4.0
        let catRightKeyX = Double(kbX + kbPadX) + (1.0 - rightTargetNormX) * Double(kbW - kbPadX * 2)
        let catRightKeyY = Double(kbY + kbPadY) + (1.0 - rightTargetNormY) * Double(kbH - kbPadY * 2)

        let rightRaisedX = 136.0 + sleepBlend * 38.0
        let rightRaisedY = 210.0 + sleepBlend * 10.0 + breath
        if isWaving {
            let wavePhase = elapsed * 14.0
            drawSinglePaw(ctx: ctx, x: CGFloat(rightRaisedX - 16 + sin(wavePhase) * 10), y: CGFloat(rightRaisedY - 22), angleDeg: -28 + sin(wavePhase) * 20, p: p, showBeans: true)
        } else {
            let kbXPos = lerp(rightRaisedX, catRightKeyX, rightPawDown)
            let kbYPos = lerp(rightRaisedY, catRightKeyY, rightPawDown)
            let mouseXPos = 68.0 - mouseCurrX * 15.0
            let mouseYPos = 278.0 - mouseCurrY * 13.0 + mouseClickPress * 4.5
            let rx = lerp(kbXPos, mouseXPos, mouseModeBlend)
            let ry = lerp(kbYPos, mouseYPos, mouseModeBlend)
            let rRot = lerp(lerp(-18.0, 6.0, rightPawDown), 8.0 - mouseCurrX * 7.0, mouseModeBlend)
            drawSinglePaw(ctx: ctx, x: CGFloat(rx), y: CGFloat(ry), angleDeg: rRot, p: p,
                          showBeans: mouseModeBlend < 0.35 && rightPawDown < 0.45 && sleepBlend < 0.55,
                          press: lerp(rightPawDown, mouseClickPress, mouseModeBlend))
        }

        let leftRaisedX = 266.0 - sleepBlend * 43.0
        let leftRaisedY = 208.0 + sleepBlend * 11.0 + breath
        let lx = lerp(leftRaisedX, catLeftKeyX, leftPawDown)
        let ly = lerp(leftRaisedY, catLeftKeyY, leftPawDown)
        let lRot = lerp(18.0, -6.0, leftPawDown)
        drawSinglePaw(ctx: ctx, x: CGFloat(lx), y: CGFloat(ly), angleDeg: lRot, p: p,
                      showBeans: leftPawDown < 0.45 && sleepBlend < 0.55, press: leftPawDown)
    }

    private func drawSinglePaw(ctx: CGContext, x: CGFloat, y: CGFloat, angleDeg: Double, p: CatPalette, showBeans: Bool, press: Double = 0) {
        ctx.saveGState()
        ctx.translateBy(x: x, y: y)
        ctx.rotate(by: CGFloat(angleDeg * .pi / 180.0))

        ctx.translateBy(x: 0, y: 10)
        ctx.scaleBy(x: CGFloat(1 + 0.09 * press), y: CGFloat(1 - 0.16 * press))
        ctx.translateBy(x: 0, y: -10)
        let paw = NSBezierPath(ovalIn: NSRect(x: -17, y: -14, width: 34, height: 28))
        p.pawBase.setFill()
        paw.fill()
        p.outline.setStroke()
        paw.lineWidth = 2.6
        paw.stroke()

        if showBeans {
            p.pawPad.setFill()
            NSBezierPath(ovalIn: NSRect(x: -6, y: -2, width: 12, height: 9)).fill()
            NSBezierPath(ovalIn: NSRect(x: -10, y: -9, width: 5.5, height: 5.5)).fill()
            NSBezierPath(ovalIn: NSRect(x: -2.8, y: -11, width: 5.5, height: 5.5)).fill()
            NSBezierPath(ovalIn: NSRect(x: 4.5, y: -9, width: 5.5, height: 5.5)).fill()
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

    private func clamp(_ v: Double, _ lo: Double, _ hi: Double) -> Double {
        min(max(v, lo), hi)
    }

    private func lerp(_ a: Double, _ b: Double, _ t: Double) -> Double {
        a + (b - a) * t
    }

    private func smoothStep(_ edge0: Double, _ edge1: Double, _ x: Double) -> Double {
        let t = clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0)
        return t * t * (3.0 - 2.0 * t)
    }
}
