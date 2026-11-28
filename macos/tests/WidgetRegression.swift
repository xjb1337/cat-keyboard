import AppKit
import AVFoundation
import Carbon.HIToolbox

@MainActor
func verifyWidgetRegressions() throws {
    try verifyActivityStats()
    _ = NSApplication.shared
    verifyHandover()
    verifyPrivacy()
    try verifyWardrobe()
    verifySleepingAndSound()
    try verifySettingsAndHotkeys()
    verifyEdgeDocking()
    verifyAnimationsAndPortraits()
}

@MainActor
private func verifyWardrobe() throws {
    var legacy = AppSettings()
    legacy.accessory = .roundGlasses
    var settings = try JSONDecoder().decode(AppSettings.self, from: JSONEncoder().encode(legacy))
    precondition(CatVariant.allCases.allSatisfy { settings.outfit(for: $0).glasses })
    let canvas = makeCanvas()
    let full = CatOutfit(glasses: true, bow: true, head: .headphones)
    settings.setOutfit(full, for: .orange)
    settings.setOutfit(CatOutfit(), for: .black)
    let loaded = try JSONDecoder().decode(AppSettings.self, from: JSONEncoder().encode(settings))
    precondition(loaded.outfit(for: .orange) == full && loaded.outfit(for: .black) == CatOutfit())
    precondition(loaded.outfit(for: .calico).glasses)
    let partial = try JSONDecoder().decode(CatOutfit.self, from: Data(#"{"glasses":true,"head":99}"#.utf8))
    precondition(partial == CatOutfit(glasses: true))

    var frames = Set<Data>()
    for breed in CatVariant.allCases {
        canvas.setInitialVariant(breed)
        for glasses in [false, true] {
            for bow in [false, true] {
                for head: HeadwearKind in [.none, .headphones, .miniCrown] {
                    let outfit = CatOutfit(glasses: glasses, bow: bow, head: head)
                    canvas.outfitForVariant = { _ in outfit }
                    frames.insert(pixels(of: canvas))
                }
            }
        }
    }
    precondition(frames.count == 60, "Every breed and slot combination must render distinctly")
    var drawn: [CatVariant] = []
    canvas.outfitForVariant = { drawn.append($0); return loaded.outfit(for: $0) }
    canvas.setInitialVariant(.orange)
    canvas.startShiftHandover(to: .black, forceReplay: false)
    _ = pixels(of: canvas)
    for _ in 0..<25 { canvas.update(dt: 0.05) }
    _ = pixels(of: canvas)
    precondition(drawn == [.orange, .black], "Each side of a handover wears its own outfit")
}

@MainActor
private func verifySleepingAndSound() {
    let canvas = makeCanvas()
    for _ in 0..<580 {
        canvas.update(dt: 0.05)
    }
    precondition(canvas.isSleeping)
    for _ in 0..<16 { canvas.update(dt: 0.05) }
    let sleeping = pixels(of: canvas)
    canvas.onMouseMove(normX: 0.02, normY: 0)
    precondition(canvas.isSleeping && pixels(of: canvas) == sleeping, "Tiny jitter should neither move mouse nor wake cat")
    canvas.onMouseScroll(delta: -1)
    precondition(!canvas.isSleeping, "Mouse scroll should wake sleeping cat")
    for _ in 0..<580 {
        canvas.update(dt: 0.05)
    }
    precondition(canvas.isSleeping)
    canvas.onMouseMove(normX: 0.35, normY: 0)
    precondition(!canvas.isSleeping, "Intentional mouse movement should wake sleeping cat")
    for _ in 0..<580 {
        canvas.update(dt: 0.05)
    }
    precondition(canvas.isSleeping)
    canvas.onKeyDown(keyCode: kVK_ANSI_A)
    precondition(!canvas.isSleeping && canvas.keyboard.findKey(kVK_ANSI_A)?.isHeld == true)

    let sound = SoundEngine(preparePlayback: false)
    let keys = [kVK_ANSI_A, kVK_ANSI_S, kVK_ANSI_D, kVK_ANSI_F, kVK_Space, kVK_Return, kVK_ANSI_KeypadEnter, kVK_Delete]
    for profile in SoundProfileKind.allCases {
        let clips = keys.map { code -> Data in
            let clip = sound.keyBuffer(for: code, profile: profile)!
            return Data(bytes: clip.floatChannelData![0], count: Int(clip.frameLength) * MemoryLayout<Float>.size)
        }
        precondition(Set(clips).count == keys.count)
    }
    let gains = (0..<14).map { _ in Double(sound.nextStrikeGain()) }
    precondition(abs(20 * log10(gains.max()! / gains.min()!) - 6) < 0.01)
}

private func verifyActivityStats() throws {
    let dir = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
    let url = dir.appendingPathComponent("stats.json")
    let stats = TypingStatsTracker(statsURL: url)
    stats.update(dt: 10, reminderEnabled: true, reminderMinutes: 10)
    precondition(stats.today.activeSeconds == 0, "Idle startup added activity")
    stats.recordKeyPress()
    stats.flush() // The parent directory does not exist yet.
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    stats.flush()
    precondition(TypingStatsTracker(statsURL: url).today.keyPresses == 1, "Failed save was discarded")
    stats.update(dt: 600, reminderEnabled: true, reminderMinutes: 10)
    precondition(stats.currentWpm == 0 && stats.today.activeSeconds == 12)
    stats.resetToday()
    stats.update(dt: 5, reminderEnabled: true, reminderMinutes: 10)
    precondition(stats.today.activeSeconds == 0)
    for _ in 0..<50 {
        stats.recordMouseClick()
        stats.update(dt: 12, reminderEnabled: false, reminderMinutes: 10)
    }
    precondition(!stats.isReminderPending)
    stats.update(dt: 0.1, reminderEnabled: true, reminderMinutes: 10)
    precondition(stats.isReminderPending, "Due reminder was lost during suppression")
    stats.recordPetInteraction()
    precondition(!stats.isReminderPending, "Petting the cat should acknowledge the reminder")
}

@MainActor
private func makeCanvas() -> CatCanvasView {
    CatCanvasView(frame: NSRect(x: 0, y: 0, width: CatCanvasView.logicalWidth, height: CatCanvasView.logicalHeight))
}

@MainActor
private func verifyHandover() {
    let canvas = makeCanvas()
    var chimes = 0
    canvas.onSoundRequested = { sound in
        if sound == .shiftDay || sound == .shiftNight { chimes += 1 }
    }
    canvas.startShiftHandover(to: .orange, forceReplay: false)
    for frame in 1...150 {
        if frame % 60 == 0 { canvas.startShiftHandover(to: .orange, forceReplay: false) }
        canvas.update(dt: 1.0 / 60)
    }
    precondition(canvas.activeVariant == .orange && chimes == 1, "Schedule tick restarted the handover")
    canvas.startShiftHandover(to: .black, forceReplay: false)
    canvas.startShiftHandover(to: .calico, forceReplay: false)
    precondition(canvas.targetVariant == .calico)
    for _ in 0..<150 { canvas.update(dt: 1.0 / 60) }
    precondition(canvas.activeVariant == .calico && chimes == 2)
    canvas.startShiftHandover(to: .calico, forceReplay: true)
    for _ in 0..<150 { canvas.update(dt: 1.0 / 60) }
    precondition(chimes == 3, "Explicit preview should still replay")
}

@MainActor
private func pixels(of canvas: CatCanvasView) -> Data {
    let width = Int(canvas.bounds.width)
    let height = Int(canvas.bounds.height)
    var data = Data(count: width * height * 4)
    data.withUnsafeMutableBytes { (bytes: UnsafeMutableRawBufferPointer) in
        let context = CGContext(data: bytes.baseAddress, width: width, height: height, bitsPerComponent: 8,
                                bytesPerRow: width * 4, space: CGColorSpaceCreateDeviceRGB(),
                                bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: true)
        canvas.draw(canvas.bounds)
    }
    return data
}

@MainActor
private func verifyPrivacy() {
    let canvas = makeCanvas(), reference = makeCanvas()
    canvas.onKeyDown(keyCode: kVK_ANSI_A)
    canvas.showBubble("A", kind: .input)
    precondition(pixels(of: canvas) != pixels(of: reference))
    canvas.isPrivacyActive = true
    reference.isPrivacyActive = true
    precondition(canvas.keyboard.keys.allSatisfy { !$0.isHeld && $0.glow == 0 })
    precondition(pixels(of: canvas) == pixels(of: reference), "Previous input remained visible")
    canvas.onKeyDown(keyCode: kVK_ANSI_A)
    reference.onKeyDown(keyCode: kVK_ANSI_L)
    precondition(pixels(of: canvas) == pixels(of: reference), "Private paw position depended on the key")
    canvas.isPrivacyActive = false
    canvas.onKeyDown(keyCode: kVK_ANSI_L)
    precondition(canvas.keyboard.findKey(kVK_ANSI_L)?.isHeld == true)

    let monitor = GlobalInputMonitor()
    var downs: [Int?] = [], modifiers: [CGEventFlags] = [], ups: [Int] = []
    monitor.onKeyDown = { code, flags in
        downs.append(code)
        modifiers.append(flags)
    }
    monitor.onKeyUp = { ups.append($0) }
    let event = CGEvent(keyboardEventSource: nil, virtualKey: CGKeyCode(kVK_ANSI_A), keyDown: true)!
    event.flags = .maskShift
    monitor.handleCGEvent(type: .keyDown, event: event)
    monitor.isPrivacyActive = true
    monitor.handleCGEvent(type: .keyDown, event: event)
    monitor.handleCGEvent(type: .keyUp, event: event)
    monitor.isPrivacyActive = false
    monitor.handleCGEvent(type: .keyDown, event: event)
    monitor.handleCGEvent(type: .keyUp, event: event)
    RunLoop.main.run(until: Date(timeIntervalSinceNow: 0.2))
    precondition(downs == [nil, nil, kVK_ANSI_A] && modifiers == [[], [], .maskShift])
    precondition(ups == [kVK_ANSI_A])
}

@MainActor
private func verifySettingsAndHotkeys() throws {
    let legacyData = Data(#"{"scale":1.2,"soundEnabled":false}"#.utf8)
    let migrated = try JSONDecoder().decode(AppSettings.self, from: legacyData)
    precondition(abs(migrated.scale - 1.2) < 0.001 && !migrated.soundEnabled)
    precondition(migrated.autoDockToEdges == true, "Legacy settings should default autoDockToEdges to true")
    precondition(migrated.privacyHotkey == .defaultPrivacy && migrated.lockHotkey == .defaultLock)
    precondition(migrated.muteHotkey.isEmpty && migrated.nextCatHotkey.isEmpty)

    precondition(!MacHotkeyBinding.isValid(modifiers: 0, keyCode: kVK_Shift), "Bare modifier rejected")
    precondition(!MacHotkeyBinding.isValid(modifiers: 0, keyCode: kVK_ANSI_A), "Unmodified letter rejected")
    precondition(MacHotkeyBinding.isValid(modifiers: 0, keyCode: kVK_F8), "F8 allowed")
    let cmdA = MacHotkeyBinding(modifiers: CGEventFlags.maskCommand.rawValue, keyCode: kVK_ANSI_A)
    precondition(!cmdA.isEmpty && cmdA.formatDisplay().contains("A"), "kVK_ANSI_A (0) must not be treated as empty")

    let monitor = GlobalInputMonitor()
    let muteBind = MacHotkeyBinding(modifiers: CGEventFlags([.maskControl, .maskAlternate]).rawValue, keyCode: kVK_ANSI_M)
    let nextBind = MacHotkeyBinding(modifiers: CGEventFlags([.maskControl, .maskAlternate]).rawValue, keyCode: kVK_ANSI_N)
    monitor.muteHotkey = muteBind
    monitor.nextCatHotkey = nextBind
    var muteCount = 0, nextCount = 0
    monitor.onToggleMuteHotkey = { muteCount += 1 }
    monitor.onNextCatHotkey = { nextCount += 1 }
    for code in [kVK_ANSI_M, kVK_ANSI_N] {
        let ev = CGEvent(keyboardEventSource: nil, virtualKey: CGKeyCode(code), keyDown: true)!
        ev.flags = [.maskControl, .maskAlternate]
        for rep: Int64 in [0, 1] {
            ev.setIntegerValueField(.keyboardEventAutorepeat, value: rep)
            monitor.handleCGEvent(type: .keyDown, event: ev)
        }
    }
    RunLoop.main.run(until: Date(timeIntervalSinceNow: 0.2))
    precondition(muteCount == 1 && nextCount == 1, "Custom 4-slot hotkeys must fire once without autorepeat")
}

@MainActor
private func verifyEdgeDocking() {
    let leftScreen = CGRect(x: 0, y: 0, width: 1920, height: 1080)
    let rightScreen = CGRect(x: 1920, y: 0, width: 1920, height: 1080)
    let single = [leftScreen]
    let dual = [leftScreen, rightScreen]

    precondition(EdgeDockHelper.detectEdgeDockTrigger(winLeft: -25, winWidth: 400, visibleLeft: 0, visibleRight: 1920, cursorX: 200, screenBounds: leftScreen, allScreenBounds: single, windowCenterY: 500) == .left)
    precondition(EdgeDockHelper.detectEdgeDockTrigger(winLeft: 1550, winWidth: 400, visibleLeft: 0, visibleRight: 1920, cursorX: 1700, screenBounds: leftScreen, allScreenBounds: single, windowCenterY: 500) == .right)
    precondition(EdgeDockHelper.detectEdgeDockTrigger(winLeft: 0, winWidth: 400, visibleLeft: 0, visibleRight: 1920, cursorX: 200, screenBounds: leftScreen, allScreenBounds: single, windowCenterY: 500) == .none)
    precondition(EdgeDockHelper.detectEdgeDockTrigger(winLeft: 1550, winWidth: 400, visibleLeft: 0, visibleRight: 1920, cursorX: 1919, screenBounds: leftScreen, allScreenBounds: dual, windowCenterY: 500) == .none)
    precondition(EdgeDockHelper.detectEdgeDockTrigger(winLeft: 3450, winWidth: 400, visibleLeft: 1920, visibleRight: 3840, cursorX: 3838, screenBounds: rightScreen, allScreenBounds: dual, windowCenterY: 500) == .right)
    precondition(EdgeDockHelper.computePopOutX(side: .left, visibleLeft: 0, visibleRight: 1920, expandedWidth: 400) == 14)
    precondition(EdgeDockHelper.computePopOutX(side: .right, visibleLeft: 0, visibleRight: 1920, expandedWidth: 400) == 1506)

    let canvas = makeCanvas()
    canvas.dockSide = .right
    canvas.update(dt: 0.05)
    canvas.updatePeekHover(logicalPoint: NSPoint(x: 40, y: 66), inside: true)
    precondition(!canvas.canThrottleFrameRate, "Hovered peeking cat must stay at full frame rate")
    canvas.dockSide = .none
    canvas.triggerPopOutBounce()
    precondition(!canvas.isSleeping)
}

@MainActor
private func verifyAnimationsAndPortraits() {
    let canvas = makeCanvas()
    canvas.onKeyDown(keyCode: kVK_Return)
    canvas.update(dt: 0.05)
    canvas.onKeyUp(keyCode: kVK_Return)
    for _ in 0..<7 { canvas.update(dt: 0.05) }
    _ = pixels(of: canvas)

    // Advance 21.0s into drowsy + yawn phase (not yet asleep)
    for _ in 0..<420 { canvas.update(dt: 0.05) }
    precondition(!canvas.isSleeping, "Cat should still be drowsy/yawning before 25s")
    _ = pixels(of: canvas)

    // Advance to >29s -> settled into sleep with framerate throttling enabled
    for _ in 0..<200 { canvas.update(dt: 0.05) }
    precondition(canvas.isSleeping && canvas.canThrottleFrameRate, "Sleeping springs should settle for frame throttling")

    for breed in CatVariant.allCases {
        let img = canvas.wardrobePortrait(for: breed, outfit: CatOutfit(glasses: true, bow: false, head: .miniCrown))
        precondition(img.size == NSSize(width: 176, height: 151) && img.tiffRepresentation != nil)
    }
}
