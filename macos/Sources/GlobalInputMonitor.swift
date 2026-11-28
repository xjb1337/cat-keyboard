import AppKit
import ApplicationServices
import CoreGraphics
import Carbon.HIToolbox

enum MacMouseButton {
    case left
    case right
    case middle
}

final class GlobalInputMonitor {
    private var eventTap: CFMachPort?
    var receivesKeyboardEvents: Bool {
        guard let tap = eventTap else { return false }
        return CGEvent.tapIsEnabled(tap: tap)
    }
    private var runLoopSource: CFRunLoopSource?
    private var mouseMoveMonitor: Any?

    private var privacyGeneration: UInt = 0
    var isPrivacyActive = false {
        didSet {
            if isPrivacyActive && !oldValue { privacyGeneration &+= 1 }
        }
    }
    var isSecureInputActive: () -> Bool = { IsSecureEventInputEnabled() }
    var onKeyDown: ((Int?, CGEventFlags) -> Void)?
    var onKeyUp: ((Int) -> Void)?
    var onMouseDown: ((MacMouseButton) -> Void)?
    var onMouseUp: ((MacMouseButton) -> Void)?
    var onMouseMove: ((Double, Double) -> Void)?
    var onMouseScroll: ((Int) -> Void)?
    var onTogglePrivacyHotkey: (() -> Void)?
    var onToggleLockHotkey: (() -> Void)?
    var onToggleMuteHotkey: (() -> Void)?
    var onNextCatHotkey: (() -> Void)?

    var privacyHotkey: MacHotkeyBinding = .defaultPrivacy
    var lockHotkey: MacHotkeyBinding = .defaultLock
    var muteHotkey: MacHotkeyBinding = .empty
    var nextCatHotkey: MacHotkeyBinding = .empty
    var isRecordingHotkey: Bool = false

    private(set) var isAccessibilityTrusted: Bool = false

    static func checkAccessibility(prompt: Bool) -> Bool {
        let key = kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String
        let opts = [key: prompt] as CFDictionary
        return AXIsProcessTrustedWithOptions(opts)
    }

    func start(promptIfNeeded: Bool = false) {
        stop()
        isAccessibilityTrusted = GlobalInputMonitor.checkAccessibility(prompt: promptIfNeeded)

        let mask: CGEventMask =
            (1 << CGEventType.keyDown.rawValue) |
            (1 << CGEventType.keyUp.rawValue) |
            (1 << CGEventType.flagsChanged.rawValue) |
            (1 << CGEventType.leftMouseDown.rawValue) |
            (1 << CGEventType.leftMouseUp.rawValue) |
            (1 << CGEventType.rightMouseDown.rawValue) |
            (1 << CGEventType.rightMouseUp.rawValue) |
            (1 << CGEventType.otherMouseDown.rawValue) |
            (1 << CGEventType.otherMouseUp.rawValue) |
            (1 << CGEventType.mouseMoved.rawValue) |
            (1 << CGEventType.leftMouseDragged.rawValue) |
            (1 << CGEventType.scrollWheel.rawValue)

        let refcon = Unmanaged.passUnretained(self).toOpaque()
        let callback: CGEventTapCallBack = { _, type, event, userInfo in
            guard let userInfo = userInfo else { return Unmanaged.passUnretained(event) }
            let monitor = Unmanaged<GlobalInputMonitor>.fromOpaque(userInfo).takeUnretainedValue()
            monitor.handleCGEvent(type: type, event: event)
            return Unmanaged.passUnretained(event)
        }

        if let tap = CGEvent.tapCreate(
            tap: .cgSessionEventTap,
            place: .headInsertEventTap,
            options: .listenOnly,
            eventsOfInterest: mask,
            callback: callback,
            userInfo: refcon
        ) {
            self.eventTap = tap
            let source = CFMachPortCreateRunLoopSource(kCFAllocatorDefault, tap, 0)
            self.runLoopSource = source
            CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes)
            CGEvent.tapEnable(tap: tap, enable: true)
            isAccessibilityTrusted = true
        } else {
            // Fallback lightweight mouse-move observer when Accessibility permission is not yet granted
            mouseMoveMonitor = NSEvent.addGlobalMonitorForEvents(matching: [.mouseMoved, .leftMouseDragged]) { [weak self] _ in
                self?.emitNormalizedMouseFromAppKit()
            }
        }
    }

    func stop() {
        if let source = runLoopSource {
            CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes)
            runLoopSource = nil
        }
        if let tap = eventTap {
            CFMachPortInvalidate(tap)
            eventTap = nil
        }
        if let mon = mouseMoveMonitor {
            NSEvent.removeMonitor(mon)
            mouseMoveMonitor = nil
        }
    }

    private func enqueueKey(_ code: Int, flags: CGEventFlags, isDown: Bool) {
        let protected = isPrivacyActive || isSecureInputActive()
        let visibleCode: Int? = protected ? nil : code
        let visibleFlags: CGEventFlags = protected ? [] : flags
        // Entering privacy invalidates queued keys even if it is switched off before delivery.
        let generation = privacyGeneration
        DispatchQueue.main.async { [weak self] in
            guard let self = self else { return }
            let keyCode = generation == self.privacyGeneration ? visibleCode : nil
            if isDown {
                self.onKeyDown?(keyCode, keyCode == nil ? [] : visibleFlags)
            } else if let keyCode = keyCode {
                self.onKeyUp?(keyCode)
            }
        }
    }

    func handleCGEvent(type: CGEventType, event: CGEvent) {
        if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
            if let tap = eventTap {
                CGEvent.tapEnable(tap: tap, enable: true)
            }
            return
        }

        switch type {
        case .keyDown:
            let keyCode = Int(event.getIntegerValueField(.keyboardEventKeycode))
            let flags = event.flags
            if !isRecordingHotkey {
                if privacyHotkey.matches(keyCode: keyCode, flags: flags) {
                    guard event.getIntegerValueField(.keyboardEventAutorepeat) == 0 else { return }
                    DispatchQueue.main.async { [weak self] in self?.onTogglePrivacyHotkey?() }
                    return
                }
                if lockHotkey.matches(keyCode: keyCode, flags: flags) {
                    guard event.getIntegerValueField(.keyboardEventAutorepeat) == 0 else { return }
                    DispatchQueue.main.async { [weak self] in self?.onToggleLockHotkey?() }
                    return
                }
                if muteHotkey.matches(keyCode: keyCode, flags: flags) {
                    guard event.getIntegerValueField(.keyboardEventAutorepeat) == 0 else { return }
                    DispatchQueue.main.async { [weak self] in self?.onToggleMuteHotkey?() }
                    return
                }
                if nextCatHotkey.matches(keyCode: keyCode, flags: flags) {
                    guard event.getIntegerValueField(.keyboardEventAutorepeat) == 0 else { return }
                    DispatchQueue.main.async { [weak self] in self?.onNextCatHotkey?() }
                    return
                }
            }
            enqueueKey(keyCode, flags: flags, isDown: true)

        case .keyUp:
            let keyCode = Int(event.getIntegerValueField(.keyboardEventKeycode))
            enqueueKey(keyCode, flags: [], isDown: false)

        case .flagsChanged:
            let keyCode = Int(event.getIntegerValueField(.keyboardEventKeycode))
            let flags = event.flags
            let isPressed = Self.modifierIsDown(keyCode: keyCode, flags: flags)
            enqueueKey(keyCode, flags: flags, isDown: isPressed)

        case .leftMouseDown:
            DispatchQueue.main.async { [weak self] in self?.onMouseDown?(.left) }
        case .leftMouseUp:
            DispatchQueue.main.async { [weak self] in self?.onMouseUp?(.left) }
        case .rightMouseDown:
            DispatchQueue.main.async { [weak self] in self?.onMouseDown?(.right) }
        case .rightMouseUp:
            DispatchQueue.main.async { [weak self] in self?.onMouseUp?(.right) }
        case .otherMouseDown:
            DispatchQueue.main.async { [weak self] in self?.onMouseDown?(.middle) }
        case .otherMouseUp:
            DispatchQueue.main.async { [weak self] in self?.onMouseUp?(.middle) }
        case .mouseMoved, .leftMouseDragged:
            let (nx, ny) = Self.normalizedCoordinates(forCGPoint: event.location)
            DispatchQueue.main.async { [weak self] in self?.onMouseMove?(nx, ny) }
        case .scrollWheel:
            let delta = Int(event.getIntegerValueField(.scrollWheelEventDeltaAxis1))
            if delta != 0 {
                DispatchQueue.main.async { [weak self] in self?.onMouseScroll?(delta) }
            }
        default:
            break
        }
    }

    static func modifierIsDown(keyCode: Int, flags: CGEventFlags) -> Bool {
        if keyCode == kVK_CapsLock { return flags.contains(.maskAlphaShift) }

        // Device-dependent NX modifier bits in the event snapshot (ev_keymap.h).
        let side: UInt64
        let pair: UInt64
        switch keyCode {
        case kVK_Shift, kVK_RightShift:     (side, pair) = (keyCode == kVK_Shift ? 0x02 : 0x04, 0x06)
        case kVK_Command, kVK_RightCommand: (side, pair) = (keyCode == kVK_Command ? 0x08 : 0x10, 0x18)
        case kVK_Option, kVK_RightOption:   (side, pair) = (keyCode == kVK_Option ? 0x20 : 0x40, 0x60)
        case kVK_Control, kVK_RightControl: (side, pair) = (keyCode == kVK_Control ? 0x01 : 0x2000, 0x2001)
        default: return false
        }
        if flags.rawValue & pair != 0 { return flags.rawValue & side != 0 }
        if flags.intersection([.maskShift, .maskCommand, .maskAlternate, .maskControl]).isEmpty { return false }
        return CGEventSource.keyState(.combinedSessionState, key: CGKeyCode(keyCode))
    }

    private static func normalizedCoordinates(forCGPoint loc: CGPoint) -> (Double, Double) {
        var displayId = CGMainDisplayID()
        var matchedId: CGDirectDisplayID = 0
        var count: UInt32 = 0
        if CGGetDisplaysWithPoint(loc, 1, &matchedId, &count) == .success && count > 0 {
            displayId = matchedId
        }
        let bounds = CGDisplayBounds(displayId)
        let nx = bounds.width > 1 ? max(-1.0, min(1.0, (Double(loc.x - bounds.minX) / Double(bounds.width)) * 2.0 - 1.0)) : 0.0
        let ny = bounds.height > 1 ? max(-1.0, min(1.0, (Double(loc.y - bounds.minY) / Double(bounds.height)) * 2.0 - 1.0)) : 0.0
        return (nx, ny)
    }

    private func emitNormalizedMouseFromAppKit() {
        let loc = NSEvent.mouseLocation
        guard let screen = NSScreen.screens.first(where: { $0.frame.contains(loc) }) ?? NSScreen.main else { return }
        let frame = screen.frame
        let nx = frame.width > 1 ? max(-1.0, min(1.0, (Double(loc.x - frame.minX) / Double(frame.width)) * 2.0 - 1.0)) : 0.0
        let ny = frame.height > 1 ? max(-1.0, min(1.0, 1.0 - (Double(loc.y - frame.minY) / Double(frame.height)) * 2.0)) : 0.0
        onMouseMove?(nx, ny)
    }

    deinit {
        stop()
    }
}
