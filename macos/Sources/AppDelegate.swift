import AppKit
import Carbon.HIToolbox

final class FloatingPetWindow: NSWindow {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }
}

final class AppDelegate: NSObject, NSApplicationDelegate {
    private let edgeSnapThreshold: CGFloat = 18.0

    private var settings = AppSettings.load()
    private let statsTracker = TypingStatsTracker()
    private let soundEngine = SoundEngine()
    private let inputMonitor = GlobalInputMonitor()

    private var window: FloatingPetWindow!
    private var canvasView: CatCanvasView!
    private var statusItem: NSStatusItem!
    private var settingsController: SettingsWindowController?

    private var frameTimer: Timer?
    private var slowTimer: Timer?
    private var lastFrameTime: TimeInterval = ProcessInfo.processInfo.systemUptime
    private var lastRenderedUptime: TimeInterval = 0
    private var lastHiddenStatsUptime: TimeInterval = 0
    private var lastStatsTime = Date.timeIntervalSinceReferenceDate
    private var isFullscreenSuppressed = false
    private var isAltTempUnlocked = false
    private var latestUpdate: UpdateReleaseInfo?
    private var screenObserver: NSObjectProtocol?

    private var dockSide: EdgeDockSide = .none
    private var isDockAnimating = false
    private var animTimer: Double = 0
    private var animDuration: Double = 0
    private var animStartX: CGFloat = 0
    private var animTargetX: CGFloat = 0
    private var animIsDockingIn = false
    private var pendingDockSide: EdgeDockSide = .none
    private var pendingDockCenterY: CGFloat = 0
    private var isDraggingDockedWindow = false
    private var dockDragStartOriginY: CGFloat = 0

    private var isSoundSuppressed: Bool {
        isFullscreenSuppressed || dockSide != .none
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        settings.autoStart = StartupManager.isAutoStartEnabled()
        statsTracker.onRestReminderTriggered = { [weak self] mins in
            self?.canvasView.triggerRestReminder(minutes: mins)
        }

        setupFloatingWindow()
        setupStatusBar()
        applySettingsToUI()
        setupInputMonitor()
        restoreOrDefaultPosition()

        window.orderFrontRegardless()
        let icon = canvasView.activeVariant.isDarkMood ? "☾ " : "☀ "
        canvasView.showBubble(icon + canvasView.activeVariant.shortName + "就位!", kind: .shift)

        if !inputMonitor.isAccessibilityTrusted {
            canvasView.showBubble("请在系统设置授予「辅助功能」权限以监听按键", kind: .reminder)
        }

        lastFrameTime = ProcessInfo.processInfo.systemUptime
        let ft = Timer(timeInterval: 1.0 / 60.0, repeats: true) { [weak self] _ in
            self?.onFrameTick()
        }
        RunLoop.main.add(ft, forMode: .common)
        frameTimer = ft

        let st = Timer(timeInterval: 1.0, repeats: true) { [weak self] _ in
            self?.onSlowTick()
        }
        RunLoop.main.add(st, forMode: .common)
        slowTimer = st

        if settings.autoCheckUpdates {
            DispatchQueue.main.asyncAfter(deadline: .now() + 4.0) { [weak self] in
                self?.runBackgroundUpdateCheck()
            }
        }

        screenObserver = NotificationCenter.default.addObserver(
            forName: NSApplication.didChangeScreenParametersNotification,
            object: nil,
            queue: .main
        ) { [weak self] _ in
            guard let self = self else { return }
            if self.dockSide != .none {
                self.realignDockedWindowOrPopOut()
            } else {
                self.clampWindowToScreens()
                self.saveWindowPosition()
            }
        }
    }

    func applicationWillTerminate(_ notification: Notification) {
        if let obs = screenObserver {
            NotificationCenter.default.removeObserver(obs)
            screenObserver = nil
        }
        frameTimer?.invalidate()
        slowTimer?.invalidate()
        inputMonitor.stop()
        saveWindowPosition()
        settings.save()
        statsTracker.flush()
    }

    // MARK: - Window Setup

    private func setupFloatingWindow() {
        let initialSize = NSSize(
            width: CatCanvasView.logicalWidth * CGFloat(settings.scale),
            height: CatCanvasView.logicalHeight * CGFloat(settings.scale)
        )
        window = FloatingPetWindow(
            contentRect: NSRect(origin: .zero, size: initialSize),
            styleMask: [.borderless],
            backing: .buffered,
            defer: false
        )
        window.isOpaque = false
        window.backgroundColor = .clear
        window.hasShadow = false
        window.level = .floating
        window.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary]
        window.isMovableByWindowBackground = false

        canvasView = CatCanvasView(frame: NSRect(origin: .zero, size: initialSize))
        canvasView.autoresizingMask = [.width, .height]
        let initialVariant = ShiftScheduler.resolveVariant(settings: settings)
        canvasView.setInitialVariant(initialVariant)

        canvasView.onSoundRequested = { [weak self] fx in
            guard let self = self, !self.isFullscreenSuppressed, self.settings.soundEnabled, self.settings.soundInteract else { return }
            self.soundEngine.play(fx)
        }
        canvasView.onMeowRequested = { [weak self] variant in
            guard let self = self, !self.isFullscreenSuppressed, self.settings.soundEnabled, self.settings.soundInteract else { return }
            self.soundEngine.playMeow(variant)
        }
        canvasView.onPetInteraction = { [weak self] in
            guard let self = self else { return }
            self.advanceStatsClock()
            self.statsTracker.recordPetInteraction()
        }
        canvasView.onToolbarAction = { [weak self] action in
            self?.handleToolbarAction(action)
        }
        canvasView.onDragFinished = { [weak self] in
            guard let self = self else { return }
            if self.settings.autoDockToEdges {
                let trigger = self.checkEdgeDockTriggerAfterDrag()
                if trigger != .none {
                    self.startDockToEdge(trigger)
                    return
                }
            }
            if self.settings.snapToEdges { self.snapToScreenEdges() }
            self.clampWindowToScreens()
            self.saveWindowPosition()
        }
        canvasView.onDockedDragMove = { [weak self] dx, dy in
            guard let self = self, self.dockSide != .none else { return }
            if !self.isDraggingDockedWindow {
                self.isDraggingDockedWindow = true
                self.dockDragStartOriginY = self.window.frame.origin.y
            }
            let vf = (self.window.screen ?? NSScreen.main)?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1280, height: 800)
            let h = self.window.frame.height
            let minY = vf.minY + 6.0
            let maxY = max(minY, vf.maxY - h - 6.0)
            var origin = self.window.frame.origin
            origin.y = min(max(self.dockDragStartOriginY + dy, minY), maxY)
            self.window.setFrameOrigin(origin)

            let inward = (self.dockSide == .left) ? dx : -dx
            self.canvasView.peekPullOffset = Double(max(0.0, min(14.0, inward * 0.38)))
            if inward >= 38.0 {
                self.isDraggingDockedWindow = false
                self.canvasView.peekPullOffset = 0.0
                self.undockFromEdge()
            }
        }
        canvasView.onDockedDragEnd = { [weak self] didMove in
            guard let self = self else { return }
            self.isDraggingDockedWindow = false
            self.canvasView.peekPullOffset = 0.0
            if !didMove && self.dockSide != .none {
                self.undockFromEdge()
            }
        }
        canvasView.onRequestContextMenu = { [weak self] event in
            guard let self = self else { return }
            let menu = self.buildMenu()
            NSMenu.popUpContextMenu(menu, with: event, for: self.canvasView)
        }

        window.contentView = canvasView
    }

    private func setupStatusBar() {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        updateStatusIcon(canvasView.activeVariant)
        rebuildStatusMenu()
    }

    private func updateStatusIcon(_ variant: CatVariant) {
        statusItem?.button?.image = CatIconFactory.createStatusIcon(for: variant, size: 18)
        statusItem?.button?.toolTip = "猫猫敲键盘 · \(variant.shortName) · 今日 \(statsTracker.today.keyPresses) 键"
    }

    private var isEffectivePrivacyActive: Bool {
        settings.manualPrivacy || inputMonitor.isSecureInputActive()
    }

    private func setupInputMonitor() {
        inputMonitor.onKeyDown = { [weak self] keyCode, flags in
            guard let self = self else { return }
            self.advanceStatsClock()
            self.statsTracker.recordKeyPress()
            if self.dockSide != .none { return }
            let effectivePrivacy = self.isEffectivePrivacyActive
            self.canvasView.isPrivacyActive = effectivePrivacy
            self.canvasView.onKeyDown(keyCode: keyCode)

            if !self.isSoundSuppressed, self.settings.soundEnabled,
               self.settings.soundTyping || self.settingsController?.isAuditioning == true {
                self.soundEngine.playKey(code: effectivePrivacy ? kVK_ANSI_A : (keyCode ?? kVK_ANSI_A))
            }
            if self.settings.showBubbles {
                if let keyCode = keyCode, !effectivePrivacy {
                    let formatted = MacKeyFormatter.formatShortcut(keyCode: keyCode, flags: flags, model: self.canvasView.keyboard)
                    if self.settings.bubbleFilter == .all || formatted.isShortcut {
                        self.canvasView.showBubble(formatted.text, kind: .input)
                    }
                } else if effectivePrivacy && self.settings.privacyMaskStyle == .maskDots {
                    self.canvasView.showBubble("•••", kind: .privacy)
                }
            }
        }
        inputMonitor.onKeyUp = { [weak self] keyCode in
            self?.canvasView.onKeyUp(keyCode: keyCode)
        }
        inputMonitor.onMouseMove = { [weak self] nx, ny in
            guard let self = self, self.dockSide == .none else { return }
            self.canvasView.onMouseMove(normX: nx, normY: ny)
        }
        inputMonitor.onMouseDown = { [weak self] btn in
            guard let self = self else { return }
            self.advanceStatsClock()
            self.statsTracker.recordMouseClick()
            if self.dockSide != .none { return }
            self.canvasView.onMouseButtonDown()
            if !self.isSoundSuppressed && self.settings.soundEnabled && self.settings.soundTyping {
                self.soundEngine.play(.mouseClick)
            }
            if self.settings.showBubbles && self.settings.bubbleFilter == .all && !self.isEffectivePrivacyActive {
                let txt = btn == .left ? "左键" : (btn == .right ? "右键" : "中键")
                self.canvasView.showBubble(txt, kind: .input)
            }
        }
        inputMonitor.onMouseScroll = { [weak self] delta in
            guard let self = self, self.dockSide == .none else { return }
            self.canvasView.onMouseScroll(delta: delta)
            if self.settings.showBubbles && self.settings.showScrollBubbles && self.settings.bubbleFilter == .all && !self.isEffectivePrivacyActive {
                self.canvasView.showBubble(delta > 0 ? "滚轮 ↑" : "滚轮 ↓", kind: .input)
            }
        }
        inputMonitor.onTogglePrivacyHotkey = { [weak self] in
            self?.toggleManualPrivacy()
        }
        inputMonitor.onToggleLockHotkey = { [weak self] in
            self?.toggleLockClickThrough()
        }
        inputMonitor.onToggleMuteHotkey = { [weak self] in
            self?.toggleSound()
        }
        inputMonitor.onNextCatHotkey = { [weak self] in
            self?.cycleNextCat()
        }
        inputMonitor.start(promptIfNeeded: false)
    }

    // MARK: - Loops

    private func advanceStatsClock() {
        let now = Date.timeIntervalSinceReferenceDate
        let elapsed = now - lastStatsTime
        lastStatsTime = now
        statsTracker.update(dt: elapsed, reminderEnabled: settings.restReminderEnabled && !isSoundSuppressed,
                            reminderMinutes: settings.restReminderMinutes)
    }

    private func onFrameTick() {
        let now = ProcessInfo.processInfo.systemUptime
        if isFullscreenSuppressed && settings.fullscreenBehavior == .hideAndMute && !window.isVisible {
            if now - lastHiddenStatsUptime >= 0.2 {
                lastHiddenStatsUptime = now
                advanceStatsClock()
            }
            return
        }

        if !isDockAnimating && canvasView.canThrottleFrameRate && lastRenderedUptime > 0 {
            if now - lastRenderedUptime < 0.060 {
                return
            }
        }

        let dt = max(0.001, min(0.05, now - lastFrameTime))
        lastFrameTime = now
        lastRenderedUptime = now

        if isDockAnimating {
            stepDockAnimation(dt: dt)
        }

        if dockSide != .none {
            if isAltTempUnlocked {
                isAltTempUnlocked = false
                canvasView.isAltTempUnlockActive = false
            }
            let mouseScreen = NSEvent.mouseLocation
            let winFrame = window.frame
            let inside = winFrame.contains(mouseScreen)
            if inside {
                let localX = (mouseScreen.x - winFrame.minX) * (CatCanvasView.peekLogicalWidth / max(1, winFrame.width))
                let localY = (winFrame.maxY - mouseScreen.y) * (CatCanvasView.peekLogicalHeight / max(1, winFrame.height))
                canvasView.updatePeekHover(logicalPoint: NSPoint(x: localX, y: localY), inside: true)
            } else {
                canvasView.updatePeekHover(logicalPoint: nil, inside: false)
            }
            advanceStatsClock()
            canvasView.update(dt: dt)
            return
        }

        // Option key temporary unlock when click-through locked
        let optionHeld = NSEvent.modifierFlags.contains(.option)
        let shouldTempUnlock = settings.isLockedClickThrough && settings.altDragWhenLocked && optionHeld
        if shouldTempUnlock != isAltTempUnlocked {
            isAltTempUnlocked = shouldTempUnlock
            canvasView.isAltTempUnlockActive = shouldTempUnlock
            window.ignoresMouseEvents = settings.isLockedClickThrough && !isAltTempUnlocked
        }

        // Cursor hover tracking (works even when window is not key)
        let mouseScreen = NSEvent.mouseLocation
        let winFrame = window.frame
        let inside = winFrame.contains(mouseScreen)
        if inside {
            let localX = (mouseScreen.x - winFrame.minX) * (CatCanvasView.logicalWidth / max(1, winFrame.width))
            let localY = (winFrame.maxY - mouseScreen.y) * (CatCanvasView.logicalHeight / max(1, winFrame.height))
            canvasView.updateCursorHover(logicalPoint: NSPoint(x: localX, y: localY), inside: true)
        } else {
            canvasView.updateCursorHover(logicalPoint: nil, inside: false)
        }

        advanceStatsClock()
        canvasView.todayKeystrokes = statsTracker.today.keyPresses
        canvasView.currentWpm = statsTracker.currentWpm
        canvasView.update(dt: dt)
    }

    private func onSlowTick() {
        // Shift check
        let desired = ShiftScheduler.resolveVariant(settings: settings)
        if desired != canvasView.targetVariant {
            if dockSide != .none {
                canvasView.setInitialVariant(desired)
            } else {
                canvasView.startShiftHandover(to: desired, forceReplay: false)
            }
            updateStatusIcon(desired)
            settingsController?.syncActiveCat(desired)
        }

        // Fullscreen check
        let isFs: Bool
        if settings.fullscreenBehavior == .doNothing {
            isFs = false
        } else {
            isFs = FullscreenWatcher.isFullscreenAppOnScreen(of: window)
        }
        applyFullscreenSuppression(isFs)

        // Retry event tap if user granted Accessibility permission later
        if !inputMonitor.isAccessibilityTrusted && GlobalInputMonitor.checkAccessibility(prompt: false) {
            inputMonitor.start(promptIfNeeded: false)
            if dockSide == .none {
                canvasView.showBubble("辅助功能权限已就绪，开始同步敲键盘!", kind: .shift)
            }
        }

        canvasView.isPrivacyActive = isEffectivePrivacyActive
        statusItem?.button?.toolTip = "猫猫敲键盘 · \(canvasView.targetVariant.shortName) · 今日 \(statsTracker.today.keyPresses) 键"
    }

    private func applyFullscreenSuppression(_ suppressed: Bool) {
        let shouldHide = suppressed && settings.fullscreenBehavior == .hideAndMute
        if shouldHide && window.isVisible {
            window.orderOut(nil)
        } else if !shouldHide && !window.isVisible {
            window.orderFrontRegardless()
        }
        if isFullscreenSuppressed != suppressed {
            isFullscreenSuppressed = suppressed
            soundEngine.enabled = settings.soundEnabled && !isSoundSuppressed
        }
    }

    // MARK: - Settings Application & Persistence

    private func mutateSettings(_ block: (inout AppSettings) -> Void) {
        block(&settings)
        settings.save()
        applySettingsToUI()
        rebuildStatusMenu()
    }

    private func applySettingsToUI() {
        canvasView.useCompactLegends = settings.scale < 0.8
        canvasView.keyboardTheme = settings.keyboardTheme
        canvasView.outfitForVariant = settings.outfit(for:)
        canvasView.statsOverlayMode = settings.statsOverlayMode
        canvasView.isSoundEnabled = settings.soundEnabled
        canvasView.isLockedClickThrough = settings.isLockedClickThrough
        inputMonitor.isPrivacyActive = settings.manualPrivacy
        inputMonitor.privacyHotkey = settings.privacyHotkey
        inputMonitor.lockHotkey = settings.lockHotkey
        inputMonitor.muteHotkey = settings.muteHotkey
        inputMonitor.nextCatHotkey = settings.nextCatHotkey
        canvasView.isPrivacyActive = isEffectivePrivacyActive
        if !settings.showBubbles { canvasView.clearInputBubbles() }

        var frame = window.frame
        if dockSide != .none {
            let peekScale = CGFloat(min(max(settings.scale, 0.75), 1.35))
            let targetW = CatCanvasView.peekLogicalWidth * peekScale
            let targetH = CatCanvasView.peekLogicalHeight * peekScale
            let vf = (window.screen ?? NSScreen.main)?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1280, height: 800)
            frame.size = NSSize(width: targetW, height: targetH)
            frame.origin.x = (dockSide == .left) ? vf.minX : (vf.maxX - targetW)
            window.setFrame(frame, display: true)
        } else {
            let targetW = CatCanvasView.logicalWidth * CGFloat(settings.scale)
            let targetH = CatCanvasView.logicalHeight * CGFloat(settings.scale)
            if abs(frame.width - targetW) > 0.5 || abs(frame.height - targetH) > 0.5 {
                frame.size = NSSize(width: targetW, height: targetH)
                window.setFrame(frame, display: true)
                clampWindowToScreens()
                saveWindowPosition()
            }
        }
        window.alphaValue = CGFloat(settings.opacity)
        window.ignoresMouseEvents = settings.isLockedClickThrough && !isAltTempUnlocked && dockSide == .none

        soundEngine.volume = Float(settings.soundVolume)
        soundEngine.soundProfile = settings.soundProfile
        soundEngine.enabled = settings.soundEnabled && !isSoundSuppressed

        let desired = ShiftScheduler.resolveVariant(settings: settings)
        canvasView.isDayAmbient = (settings.shiftMode == .auto)
            ? ShiftScheduler.isDayWindow(settings: settings)
            : !desired.isDarkMood
        if desired != canvasView.targetVariant {
            if dockSide != .none {
                canvasView.setInitialVariant(desired)
            } else {
                canvasView.startShiftHandover(to: desired, forceReplay: false)
            }
            updateStatusIcon(desired)
        }
        settingsController?.syncActiveCat(desired)
    }

    private func restoreOrDefaultPosition() {
        if let wx = settings.windowX, let wy = settings.windowY {
            window.setFrameOrigin(NSPoint(x: wx, y: wy))
            clampWindowToScreens()
        } else {
            resetPositionToBottomRight()
        }
    }

    private func resetPositionToBottomRight() {
        isDockAnimating = false
        isDraggingDockedWindow = false
        if dockSide != .none {
            dockSide = .none
            canvasView.dockSide = .none
            let size = NSSize(
                width: CatCanvasView.logicalWidth * CGFloat(settings.scale),
                height: CatCanvasView.logicalHeight * CGFloat(settings.scale)
            )
            window.setFrame(NSRect(origin: window.frame.origin, size: size), display: true)
            window.ignoresMouseEvents = settings.isLockedClickThrough && !isAltTempUnlocked
            soundEngine.enabled = settings.soundEnabled && !isSoundSuppressed
        }
        let visible = (window.screen ?? NSScreen.main)?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1280, height: 800)
        let origin = NSPoint(x: visible.maxX - window.frame.width - 24, y: visible.minY + 12)
        window.setFrameOrigin(origin)
        saveWindowPosition()
        rebuildStatusMenu()
    }

    private func snapToScreenEdges() {
        guard let screen = window.screen ?? NSScreen.main else { return }
        let vf = screen.visibleFrame
        var origin = window.frame.origin
        let w = window.frame.width
        let h = window.frame.height

        if abs(origin.x - vf.minX) <= edgeSnapThreshold { origin.x = vf.minX }
        else if abs((origin.x + w) - vf.maxX) <= edgeSnapThreshold { origin.x = vf.maxX - w }

        if abs(origin.y - vf.minY) <= edgeSnapThreshold { origin.y = vf.minY }
        else if abs((origin.y + h) - vf.maxY) <= edgeSnapThreshold { origin.y = vf.maxY - h }

        window.setFrameOrigin(origin)
    }

    private func clampWindowToScreens() {
        let screens = NSScreen.screens
        guard !screens.isEmpty else { return }
        let frame = window.frame
        let center = NSPoint(x: frame.midX, y: frame.midY)
        if screens.contains(where: { $0.frame.contains(center) }) { return }
        let vf = (NSScreen.main ?? screens[0]).visibleFrame
        let x = max(vf.minX, min(frame.minX, vf.maxX - frame.width))
        let y = max(vf.minY, min(frame.minY, vf.maxY - frame.height))
        window.setFrameOrigin(NSPoint(x: x, y: y))
    }

    private func saveWindowPosition() {
        guard dockSide == .none && !isDockAnimating else { return }
        let orig = window.frame.origin
        if let sx = settings.windowX, let sy = settings.windowY,
           abs(sx - Double(orig.x)) <= 0.5 && abs(sy - Double(orig.y)) <= 0.5 {
            return
        }
        settings.windowX = Double(orig.x)
        settings.windowY = Double(orig.y)
        settings.save()
    }

    // MARK: - Edge Docking

    private func checkEdgeDockTriggerAfterDrag() -> EdgeDockSide {
        let frame = window.frame
        let screen = window.screen ?? NSScreen.main
        guard let curScreen = screen else { return .none }
        let vf = curScreen.visibleFrame
        let cursor = NSEvent.mouseLocation
        let allBounds = NSScreen.screens.map { $0.frame }
        return EdgeDockHelper.detectEdgeDockTrigger(
            winLeft: frame.minX,
            winWidth: frame.width,
            visibleLeft: vf.minX,
            visibleRight: vf.maxX,
            cursorX: cursor.x,
            screenBounds: curScreen.frame,
            allScreenBounds: allBounds,
            windowCenterY: frame.midY
        )
    }

    private func dockNearestEdgeFromMenu() {
        guard dockSide == .none && !isDockAnimating else { return }
        guard let curScreen = window.screen ?? NSScreen.main else { return }
        let vf = curScreen.visibleFrame
        let frame = window.frame
        let allBounds = NSScreen.screens.map { $0.frame }
        var preferred: EdgeDockSide = (frame.midX < vf.midX) ? .left : .right
        if EdgeDockHelper.hasAdjacentScreen(currentBounds: curScreen.frame, allScreenBounds: allBounds, side: preferred, windowCenterY: frame.midY) {
            let other: EdgeDockSide = (preferred == .left) ? .right : .left
            if !EdgeDockHelper.hasAdjacentScreen(currentBounds: curScreen.frame, allScreenBounds: allBounds, side: other, windowCenterY: frame.midY) {
                preferred = other
            }
        }
        startDockToEdge(preferred)
    }

    private func startDockToEdge(_ side: EdgeDockSide) {
        guard side != .none && dockSide != side else { return }
        canvasView.clearInputBubbles()
        let curScreen = window.screen ?? NSScreen.main
        let vf = curScreen?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1280, height: 800)
        let frame = window.frame
        pendingDockSide = side
        pendingDockCenterY = frame.midY
        animStartX = frame.minX
        animTargetX = (side == .left) ? (vf.minX - frame.width * 0.42) : (vf.maxX - frame.width * 0.58)
        animTimer = 0
        animDuration = 0.17
        animIsDockingIn = true
        isDockAnimating = true
    }

    private func enterDockedState(_ side: EdgeDockSide, centerY: CGFloat) {
        dockSide = side
        isDockAnimating = false
        canvasView.clearInputBubbles()
        canvasView.dockSide = side

        let peekScale = CGFloat(min(max(settings.scale, 0.75), 1.35))
        let w = CatCanvasView.peekLogicalWidth * peekScale
        let h = CatCanvasView.peekLogicalHeight * peekScale
        let curScreen = NSScreen.screens.first(where: { $0.frame.contains(NSPoint(x: window.frame.midX, y: centerY)) })
            ?? window.screen ?? NSScreen.main
        let vf = curScreen?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1280, height: 800)

        let x = (side == .left) ? vf.minX : (vf.maxX - w)
        let minY = vf.minY + 6.0
        let maxY = max(minY, vf.maxY - h - 6.0)
        let y = min(max(centerY - h * 0.5, minY), maxY)
        window.setFrame(NSRect(x: x, y: y, width: w, height: h), display: true)
        window.ignoresMouseEvents = false
        soundEngine.enabled = settings.soundEnabled && !isSoundSuppressed
        window.orderFrontRegardless()
        rebuildStatusMenu()
    }

    private func undockFromEdge() {
        guard dockSide != .none else { return }
        let fromSide = dockSide
        let centerY = window.frame.midY
        let curScreen = window.screen ?? NSScreen.main
        let vf = curScreen?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1280, height: 800)

        dockSide = .none
        canvasView.dockSide = .none

        let w = CatCanvasView.logicalWidth * CGFloat(settings.scale)
        let h = CatCanvasView.logicalHeight * CGFloat(settings.scale)
        let targetX = EdgeDockHelper.computePopOutX(side: fromSide, visibleLeft: vf.minX, visibleRight: vf.maxX, expandedWidth: w)
        let maxY = max(vf.minY, vf.maxY - h)
        let targetY = min(max(centerY - h * 0.5, vf.minY), maxY)
        let startX = (fromSide == .left) ? (vf.minX - w * 0.25) : (vf.maxX - w * 0.75)

        window.setFrame(NSRect(x: startX, y: targetY, width: w, height: h), display: true)
        animStartX = startX
        animTargetX = targetX
        animTimer = 0
        animDuration = 0.28
        animIsDockingIn = false
        isDockAnimating = true

        window.ignoresMouseEvents = settings.isLockedClickThrough && !isAltTempUnlocked
        soundEngine.enabled = settings.soundEnabled && !isSoundSuppressed
        canvasView.triggerPopOutBounce()
        if settings.soundEnabled && settings.soundInteract && !isFullscreenSuppressed {
            soundEngine.playMeow(canvasView.targetVariant)
        }
        window.orderFrontRegardless()
        rebuildStatusMenu()
    }

    private func stepDockAnimation(dt: Double) {
        animTimer += dt
        let t = animDuration > 0 ? min(1.0, animTimer / animDuration) : 1.0
        var origin = window.frame.origin
        if animIsDockingIn {
            let e = t * (2.0 - t)
            origin.x = animStartX + (animTargetX - animStartX) * CGFloat(e)
            window.setFrameOrigin(origin)
            if t >= 1.0 {
                isDockAnimating = false
                enterDockedState(pendingDockSide, centerY: pendingDockCenterY)
            }
        } else {
            let c1 = 1.70158
            let c3 = c1 + 1.0
            let u = t - 1.0
            let e = 1.0 + c3 * u * u * u + c1 * u * u
            origin.x = animStartX + (animTargetX - animStartX) * CGFloat(e)
            window.setFrameOrigin(origin)
            if t >= 1.0 {
                isDockAnimating = false
                origin.x = animTargetX
                window.setFrameOrigin(origin)
                clampWindowToScreens()
                saveWindowPosition()
            }
        }
    }

    private func realignDockedWindowOrPopOut() {
        guard dockSide != .none else { return }
        let center = NSPoint(x: window.frame.midX, y: window.frame.midY)
        if !NSScreen.screens.contains(where: { $0.frame.contains(center) }) {
            undockFromEdge()
            clampWindowToScreens()
            return
        }
        enterDockedState(dockSide, centerY: window.frame.midY)
    }

    // MARK: - Actions & Menu

    private func handleToolbarAction(_ action: WidgetToolbarAction) {
        switch action {
        case .none: break
        case .nextCat:
            let next = canvasView.targetVariant.nextBreed
            mutateSettings {
                $0.shiftMode = .fixed
                $0.fixedCatVariant = next
            }
        case .toggleSound:
            toggleSound()
        case .togglePrivacy:
            toggleManualPrivacy()
        case .toggleLock:
            toggleLockClickThrough()
        case .openSettings:
            openSettingsWindow()
        }
    }

    private func cycleNextCat() {
        let next = canvasView.targetVariant.nextBreed
        mutateSettings {
            $0.shiftMode = .fixed
            $0.fixedCatVariant = next
        }
        settingsController?.refreshFromSettings()
    }

    private func toggleSound() {
        mutateSettings { $0.soundEnabled.toggle() }
        if settings.soundEnabled && !isFullscreenSuppressed {
            soundEngine.playMeow(canvasView.activeVariant)
        }
        settingsController?.refreshFromSettings()
    }

    private func toggleManualPrivacy() {
        mutateSettings { $0.manualPrivacy.toggle() }
        if settings.manualPrivacy {
            canvasView.showBubble("隐私模式已开启", kind: .privacy)
        } else {
            canvasView.showBubble("手动隐私已关闭", kind: .privacy)
        }
        settingsController?.refreshFromSettings()
    }

    private func toggleLockClickThrough() {
        mutateSettings { $0.isLockedClickThrough.toggle() }
        canvasView.showBubble(settings.isLockedClickThrough ? "已锁定鼠标穿透" : "已解锁位置", kind: .privacy)
        settingsController?.refreshFromSettings()
    }

    private func previewHandover() {
        let scheduled = ShiftScheduler.resolveVariant(settings: settings)
        let other = (settings.shiftMode == .auto)
            ? (scheduled == settings.dayCatVariant ? settings.nightCatVariant : settings.dayCatVariant)
            : scheduled.nextBreed
        let startFrom = (other == scheduled) ? scheduled.nextBreed : other
        canvasView.setInitialVariant(startFrom)
        canvasView.startShiftHandover(to: scheduled, forceReplay: true)
    }

    private func openSettingsWindow(forUpdate: Bool = false) {
        if settingsController == nil {
            let ctrl = SettingsWindowController(
                getSettings: { [weak self] in self?.settings ?? AppSettings() },
                updateSettings: { [weak self] mutator in self?.mutateSettings(mutator) },
                statsTracker: statsTracker,
                activeCat: canvasView.targetVariant,
                initialRelease: latestUpdate
            )
            ctrl.onPreviewHandover = { [weak self] in self?.previewHandover() }
            ctrl.onResetPosition = { [weak self] in self?.resetPositionToBottomRight() }
            ctrl.onPreviewSound = { [weak self] in
                guard let self = self, self.settings.soundEnabled else { return }
                self.soundEngine.playKey(isSpace: false)
            }
            ctrl.onPreviewSoundProfile = { [weak self] prof in
                guard let self = self, self.settings.soundEnabled else { return }
                self.soundEngine.playKey(code: kVK_ANSI_A, profile: prof)
            }
            ctrl.onLocalAuditionKey = { [weak self] code in
                guard let self = self, !self.inputMonitor.receivesKeyboardEvents,
                      self.settings.soundEnabled, !self.isFullscreenSuppressed else { return }
                self.soundEngine.playKey(code: self.settings.manualPrivacy ? kVK_ANSI_A : code)
            }
            ctrl.onRequestAppExit = { NSApp.terminate(nil) }
            ctrl.onHotkeyRecordingChanged = { [weak self] recording in
                self?.inputMonitor.isRecordingHotkey = recording
            }
            ctrl.onRequestAccessibility = { [weak self] in
                _ = GlobalInputMonitor.checkAccessibility(prompt: true)
                if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility") {
                    NSWorkspace.shared.open(url)
                }
                self?.inputMonitor.start(promptIfNeeded: false)
            }
            settingsController = ctrl
        }
        settingsController?.refreshFromSettings()
        if forUpdate {
            settingsController?.openUpdateTabAndCheck()
        } else {
            settingsController?.showWindow(nil)
            NSApp.activate(ignoringOtherApps: true)
        }
    }

    private func runBackgroundUpdateCheck() {
        UpdateService.checkForUpdates { [weak self] info in
            guard let self = self, info.errorMessage == nil else { return }
            self.latestUpdate = info
            self.settingsController?.setUpdateInfo(info)
            if info.hasUpdate {
                self.rebuildStatusMenu()
                if self.settings.skippedUpdateVersion.lowercased() != info.version.lowercased() {
                    self.canvasView.showBubble("✨ 发现新版本 v\(info.version)，设置页可更新", kind: .reminder)
                }
            }
        }
    }

    private func rebuildStatusMenu() {
        statusItem?.menu = buildMenu()
    }

    private func buildMenu() -> NSMenu {
        let menu = NSMenu()

        let autoItem = NSMenuItem(
            title: String(format: "自动排班 (%02d:%02d / %02d:%02d)", settings.dayStartHour, settings.dayStartMinute, settings.nightStartHour, settings.nightStartMinute),
            action: #selector(menuAutoShift),
            keyEquivalent: ""
        )
        autoItem.target = self
        autoItem.state = (settings.shiftMode == .auto) ? .on : .off
        menu.addItem(autoItem)

        let breedItem = NSMenuItem(title: "切换猫猫品种", action: nil, keyEquivalent: "")
        let breedSub = NSMenu()
        for b in CatVariant.allCases {
            let item = NSMenuItem(title: b.displayName, action: #selector(menuPickBreed(_:)), keyEquivalent: "")
            item.target = self
            item.tag = b.rawValue
            item.state = (settings.shiftMode != .auto && ShiftScheduler.resolveVariant(settings: settings) == b) ? .on : .off
            breedSub.addItem(item)
        }
        breedItem.submenu = breedSub
        menu.addItem(breedItem)

        let previewItem = NSMenuItem(title: "演示换岗动画", action: #selector(menuPreviewHandover), keyEquivalent: "")
        previewItem.target = self
        menu.addItem(previewItem)

        menu.addItem(.separator())

        let bubbleItem = NSMenuItem(title: "显示键鼠气泡", action: #selector(menuToggleBubbles), keyEquivalent: "")
        bubbleItem.target = self
        bubbleItem.state = settings.showBubbles ? .on : .off
        menu.addItem(bubbleItem)

        let soundTitle = settings.muteHotkey.isEmpty ? "开启音效" : "开启音效 (\(settings.muteHotkey.formatDisplay(model: canvasView.keyboard)))"
        let soundItem = NSMenuItem(title: soundTitle, action: #selector(menuToggleSound), keyEquivalent: "")
        soundItem.target = self
        soundItem.state = settings.soundEnabled ? .on : .off
        menu.addItem(soundItem)

        let privTitle = settings.privacyHotkey.isEmpty ? "隐私模式" : "隐私模式 (\(settings.privacyHotkey.formatDisplay(model: canvasView.keyboard)))"
        let privItem = NSMenuItem(title: privTitle, action: #selector(menuTogglePrivacy), keyEquivalent: "")
        privItem.target = self
        privItem.state = settings.manualPrivacy ? .on : .off
        menu.addItem(privItem)

        let lockTitle = settings.lockHotkey.isEmpty ? "锁定位置与鼠标穿透" : "锁定穿透 (\(settings.lockHotkey.formatDisplay(model: canvasView.keyboard)))"
        let lockItem = NSMenuItem(title: lockTitle, action: #selector(menuToggleLock), keyEquivalent: "")
        lockItem.target = self
        lockItem.state = settings.isLockedClickThrough ? .on : .off
        menu.addItem(lockItem)

        menu.addItem(.separator())

        let settingsItem = NSMenuItem(title: "设置...", action: #selector(menuOpenSettings), keyEquivalent: ",")
        settingsItem.target = self
        menu.addItem(settingsItem)

        let updTitle = (latestUpdate?.hasUpdate == true)
            ? "✨ 发现新版本 v\(latestUpdate!.version)..."
            : "检查更新 (v\(AppInfo.version))..."
        let updItem = NSMenuItem(title: updTitle, action: #selector(menuCheckUpdate), keyEquivalent: "")
        updItem.target = self
        menu.addItem(updItem)

        let dockTitle = (dockSide == .none) ? "收进屏幕边缘" : "从边缘唤出"
        let dockAction = (dockSide == .none) ? #selector(menuDockEdge) : #selector(menuUndockEdge)
        let dockItem = NSMenuItem(title: dockTitle, action: dockAction, keyEquivalent: "")
        dockItem.target = self
        menu.addItem(dockItem)

        let resetItem = NSMenuItem(title: "重置到右下角", action: #selector(menuResetPos), keyEquivalent: "")
        resetItem.target = self
        menu.addItem(resetItem)

        menu.addItem(.separator())

        let quitItem = NSMenuItem(title: "退出猫猫敲键盘", action: #selector(menuQuit), keyEquivalent: "q")
        quitItem.target = self
        menu.addItem(quitItem)

        return menu
    }

    @objc private func menuAutoShift() { mutateSettings { $0.shiftMode = .auto } }
    @objc private func menuPickBreed(_ sender: NSMenuItem) {
        let breed = CatVariant(rawValue: sender.tag) ?? .white
        mutateSettings {
            $0.shiftMode = .fixed
            $0.fixedCatVariant = breed
        }
    }
    @objc private func menuPreviewHandover() { previewHandover() }
    @objc private func menuToggleBubbles() { mutateSettings { $0.showBubbles.toggle() } }
    @objc private func menuToggleSound() { toggleSound() }
    @objc private func menuTogglePrivacy() { toggleManualPrivacy() }
    @objc private func menuToggleLock() { toggleLockClickThrough() }
    @objc private func menuDockEdge() { dockNearestEdgeFromMenu() }
    @objc private func menuUndockEdge() { undockFromEdge() }
    @objc private func menuOpenSettings() { openSettingsWindow(forUpdate: false) }
    @objc private func menuCheckUpdate() { openSettingsWindow(forUpdate: true) }
    @objc private func menuResetPos() { resetPositionToBottomRight() }
    @objc private func menuQuit() { NSApp.terminate(nil) }
}
