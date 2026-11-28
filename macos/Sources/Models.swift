import Foundation
import Carbon.HIToolbox
import CoreGraphics

enum CatVariant: Int, Codable, CaseIterable {
    case white = 0   // 暹罗猫
    case black = 1   // 英短蓝猫
    case orange = 2  // 橘猫
    case tuxedo = 3  // 奶牛猫
    case calico = 4  // 三花猫

    var displayName: String {
        switch self {
        case .white: return "暹罗猫"
        case .black: return "英短蓝猫"
        case .orange: return "橘猫"
        case .tuxedo: return "奶牛猫"
        case .calico: return "三花猫"
        }
    }

    var shortName: String {
        switch self {
        case .white: return "暹罗"
        case .black: return "蓝猫"
        case .orange: return "橘猫"
        case .tuxedo: return "奶牛"
        case .calico: return "三花"
        }
    }

    var isDarkMood: Bool {
        self == .black || self == .tuxedo
    }

    var nextBreed: CatVariant {
        let all = CatVariant.allCases
        return all[(rawValue + 1) % all.count]
    }
}

enum ShiftMode: Int, Codable {
    case auto = 0
    case forceWhite = 1
    case forceBlack = 2
    case fixed = 3
}

enum PrivacyMaskStyle: Int, Codable {
    case maskDots = 0
    case hideCompletely = 1
}

enum KeyboardThemeKind: Int, Codable, CaseIterable {
    case auto = 0
    case warmCream = 1
    case nightAmber = 2
    case sakuraPink = 3
    case matchaGreen = 4
    case cyberDark = 5

    var displayName: String {
        switch self {
        case .auto: return "随猫自动"
        case .warmCream: return "奶油暖白"
        case .nightAmber: return "暗夜琥珀"
        case .sakuraPink: return "樱花粉键"
        case .matchaGreen: return "抹茶奶绿"
        case .cyberDark: return "极客赛博"
        }
    }
}

enum CatAccessoryKind: Int, Codable, CaseIterable {
    case none = 0
    case roundGlasses = 1
    case bowTie = 2
    case headphones = 3
    case miniCrown = 4

    var displayName: String {
        switch self {
        case .none: return "无配饰"
        case .roundGlasses: return "圆框眼镜"
        case .bowTie: return "蝴蝶结"
        case .headphones: return "头戴耳机"
        case .miniCrown: return "迷你皇冠"
        }
    }
}

enum HeadwearKind: Int, Codable {
    case none, headphones, miniCrown
}

struct CatOutfit: Codable, Equatable {
    var glasses = false
    var bow = false
    var head: HeadwearKind = .none

    init(glasses: Bool = false, bow: Bool = false, head: HeadwearKind = .none) {
        self.glasses = glasses
        self.bow = bow
        self.head = head
    }

    init(accessory: CatAccessoryKind) {
        self.init(glasses: accessory == .roundGlasses, bow: accessory == .bowTie,
                  head: accessory == .headphones ? .headphones : (accessory == .miniCrown ? .miniCrown : .none))
    }

    init(from decoder: Decoder) throws {
        let fields = try decoder.container(keyedBy: CodingKeys.self)
        glasses = try fields.decodeIfPresent(Bool.self, forKey: .glasses) ?? false
        bow = try fields.decodeIfPresent(Bool.self, forKey: .bow) ?? false
        let headValue = try fields.decodeIfPresent(Int.self, forKey: .head) ?? 0
        head = HeadwearKind(rawValue: headValue) ?? .none
    }
}

enum BubbleFilterMode: Int, Codable {
    case all = 0
    case shortcutsOnly = 1
}

enum SoundProfileKind: Int, Codable, CaseIterable {
    case thock = 0
    case clicky = 1
    case tactile = 2
    case silent = 3
    case pawSoft = 4

    var displayName: String {
        switch self {
        case .thock: return "麻将音"
        case .clicky: return "清脆青轴"
        case .tactile: return "段落茶轴"
        case .silent: return "静音软垫"
        case .pawSoft: return "猫爪肉垫"
        }
    }
}

enum FullscreenBehavior: Int, Codable {
    case hideAndMute = 0
    case muteOnly = 1
    case doNothing = 2
}

enum StatsOverlayMode: Int, Codable {
    case smartHover = 0
    case always = 1
    case off = 2
}

enum EdgeDockSide: Int, Codable {
    case none = 0
    case left = 1
    case right = 2
}

enum EdgeDockHelper {
    static let overdragThreshold: CGFloat = 22.0
    static let popOutMargin: CGFloat = 14.0
    static let bezelCursorMargin: CGFloat = 4.0

    static func hasAdjacentScreen(
        currentBounds: CGRect,
        allScreenBounds: [CGRect],
        side: EdgeDockSide,
        windowCenterY: CGFloat
    ) -> Bool {
        guard side != .none else { return false }
        for other in allScreenBounds {
            if other == currentBounds { continue }
            let verticalMatch = windowCenterY >= other.minY - 24.0 &&
                                windowCenterY <= other.maxY + 24.0
            if !verticalMatch { continue }
            if side == .left && abs(other.maxX - currentBounds.minX) <= 4.0 {
                return true
            }
            if side == .right && abs(other.minX - currentBounds.maxX) <= 4.0 {
                return true
            }
        }
        return false
    }

    static func detectEdgeDockTrigger(
        winLeft: CGFloat,
        winWidth: CGFloat,
        visibleLeft: CGFloat,
        visibleRight: CGFloat,
        cursorX: CGFloat,
        screenBounds: CGRect,
        allScreenBounds: [CGRect],
        windowCenterY: CGFloat
    ) -> EdgeDockSide {
        let leftHit = (winLeft <= visibleLeft - overdragThreshold) ||
                      (cursorX <= screenBounds.minX + bezelCursorMargin)
        if leftHit && !hasAdjacentScreen(currentBounds: screenBounds, allScreenBounds: allScreenBounds, side: .left, windowCenterY: windowCenterY) {
            return .left
        }

        let rightHit = (winLeft + winWidth >= visibleRight + overdragThreshold) ||
                       (cursorX >= screenBounds.maxX - 1.0 - bezelCursorMargin)
        if rightHit && !hasAdjacentScreen(currentBounds: screenBounds, allScreenBounds: allScreenBounds, side: .right, windowCenterY: windowCenterY) {
            return .right
        }

        return .none
    }

    static func computePopOutX(
        side: EdgeDockSide,
        visibleLeft: CGFloat,
        visibleRight: CGFloat,
        expandedWidth: CGFloat
    ) -> CGFloat {
        let maxLeft = max(visibleLeft, visibleRight - expandedWidth)
        let targetLeft: CGFloat
        if side == .left {
            targetLeft = visibleLeft + popOutMargin
        } else {
            targetLeft = visibleRight - expandedWidth - popOutMargin
        }
        return min(max(targetLeft, visibleLeft), maxLeft)
    }
}

struct MacHotkeyBinding: Codable, Equatable {
    static let modifierMask: CGEventFlags = [.maskControl, .maskAlternate, .maskShift, .maskCommand]
    static let empty = MacHotkeyBinding(modifiers: 0, keyCode: -1)
    static let defaultPrivacy = MacHotkeyBinding(modifiers: CGEventFlags([.maskControl, .maskAlternate]).rawValue, keyCode: kVK_ANSI_P)
    static let defaultLock = MacHotkeyBinding(modifiers: CGEventFlags([.maskControl, .maskAlternate]).rawValue, keyCode: kVK_ANSI_L)

    var modifiers: UInt64
    var keyCode: Int

    var isEmpty: Bool { keyCode < 0 }

    static func isValid(modifiers: UInt64, keyCode: Int) -> Bool {
        if keyCode < 0 { return true }
        if MacKeyFormatter.isModifierKeyCode(keyCode) { return false }
        if (modifiers & modifierMask.rawValue) != 0 { return true }
        return MacKeyFormatter.isFunctionKeyCode(keyCode)
    }

    func matches(keyCode: Int, flags: CGEventFlags) -> Bool {
        guard !isEmpty, self.keyCode == keyCode else { return false }
        let normalizedPressed = flags.intersection(Self.modifierMask).rawValue
        let normalizedTarget = modifiers & Self.modifierMask.rawValue
        return normalizedPressed == normalizedTarget
    }

    func formatDisplay(model: FullKeyboardModel = FullKeyboardModel()) -> String {
        if isEmpty { return "未设置" }
        let flags = CGEventFlags(rawValue: modifiers)
        var prefix = ""
        if flags.contains(.maskControl) { prefix += "⌃" }
        if flags.contains(.maskAlternate) { prefix += "⌥" }
        if flags.contains(.maskShift) { prefix += "⇧" }
        if flags.contains(.maskCommand) { prefix += "⌘" }
        let label = MacKeyFormatter.keyLabel(for: keyCode, model: model)
        return prefix.isEmpty ? label : (prefix + " " + label)
    }
}

struct AppSettings: Codable {
    var scale: Double = 1.0
    var opacity: Double = 1.0
    var windowX: Double? = nil
    var windowY: Double? = nil
    var isLockedClickThrough: Bool = false

    var shiftMode: ShiftMode = .auto
    var dayStartHour: Int = 6
    var dayStartMinute: Int = 0
    var nightStartHour: Int = 18
    var nightStartMinute: Int = 0

    var dayCatVariant: CatVariant = .white
    var nightCatVariant: CatVariant = .black
    var fixedCatVariant: CatVariant = .white

    var keyboardTheme: KeyboardThemeKind = .auto
    var accessory: CatAccessoryKind = .none
    private var outfits: [Int: CatOutfit]?

    func outfit(for cat: CatVariant) -> CatOutfit {
        outfits?[cat.rawValue] ?? CatOutfit(accessory: accessory)
    }

    mutating func setOutfit(_ outfit: CatOutfit, for cat: CatVariant) {
        if outfits == nil { outfits = [:] }
        outfits?[cat.rawValue] = outfit
    }

    var showBubbles: Bool = true
    var bubbleFilter: BubbleFilterMode = .all
    var showScrollBubbles: Bool = true
    var fullscreenBehavior: FullscreenBehavior = .hideAndMute

    var privacyMaskStyle: PrivacyMaskStyle = .maskDots
    var manualPrivacy: Bool = false

    var soundEnabled: Bool = true
    var soundTyping: Bool = true
    var soundInteract: Bool = true
    var soundVolume: Double = 0.55
    var soundProfile: SoundProfileKind = .thock

    var statsOverlayMode: StatsOverlayMode = .smartHover
    var restReminderEnabled: Bool = true
    var restReminderMinutes: Int = 45

    var snapToEdges: Bool = true
    var autoDockToEdges: Bool = true
    var altDragWhenLocked: Bool = true
    var autoStart: Bool = false
    var autoCheckUpdates: Bool = true
    var skippedUpdateVersion: String = ""
    var lastSettingsTab: Int = 0

    var privacyHotkey: MacHotkeyBinding = .defaultPrivacy
    var lockHotkey: MacHotkeyBinding = .defaultLock
    var muteHotkey: MacHotkeyBinding = .empty
    var nextCatHotkey: MacHotkeyBinding = .empty

    init() {}

    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        let d = AppSettings()
        scale = try c.decodeIfPresent(Double.self, forKey: .scale) ?? d.scale
        opacity = try c.decodeIfPresent(Double.self, forKey: .opacity) ?? d.opacity
        windowX = try c.decodeIfPresent(Double.self, forKey: .windowX)
        windowY = try c.decodeIfPresent(Double.self, forKey: .windowY)
        isLockedClickThrough = try c.decodeIfPresent(Bool.self, forKey: .isLockedClickThrough) ?? d.isLockedClickThrough

        shiftMode = try c.decodeIfPresent(ShiftMode.self, forKey: .shiftMode) ?? d.shiftMode
        dayStartHour = try c.decodeIfPresent(Int.self, forKey: .dayStartHour) ?? d.dayStartHour
        dayStartMinute = try c.decodeIfPresent(Int.self, forKey: .dayStartMinute) ?? d.dayStartMinute
        nightStartHour = try c.decodeIfPresent(Int.self, forKey: .nightStartHour) ?? d.nightStartHour
        nightStartMinute = try c.decodeIfPresent(Int.self, forKey: .nightStartMinute) ?? d.nightStartMinute

        dayCatVariant = try c.decodeIfPresent(CatVariant.self, forKey: .dayCatVariant) ?? d.dayCatVariant
        nightCatVariant = try c.decodeIfPresent(CatVariant.self, forKey: .nightCatVariant) ?? d.nightCatVariant
        fixedCatVariant = try c.decodeIfPresent(CatVariant.self, forKey: .fixedCatVariant) ?? d.fixedCatVariant

        keyboardTheme = try c.decodeIfPresent(KeyboardThemeKind.self, forKey: .keyboardTheme) ?? d.keyboardTheme
        accessory = try c.decodeIfPresent(CatAccessoryKind.self, forKey: .accessory) ?? d.accessory
        outfits = try c.decodeIfPresent([Int: CatOutfit].self, forKey: .outfits)

        showBubbles = try c.decodeIfPresent(Bool.self, forKey: .showBubbles) ?? d.showBubbles
        bubbleFilter = try c.decodeIfPresent(BubbleFilterMode.self, forKey: .bubbleFilter) ?? d.bubbleFilter
        showScrollBubbles = try c.decodeIfPresent(Bool.self, forKey: .showScrollBubbles) ?? d.showScrollBubbles
        fullscreenBehavior = try c.decodeIfPresent(FullscreenBehavior.self, forKey: .fullscreenBehavior) ?? d.fullscreenBehavior

        privacyMaskStyle = try c.decodeIfPresent(PrivacyMaskStyle.self, forKey: .privacyMaskStyle) ?? d.privacyMaskStyle
        manualPrivacy = try c.decodeIfPresent(Bool.self, forKey: .manualPrivacy) ?? d.manualPrivacy

        soundEnabled = try c.decodeIfPresent(Bool.self, forKey: .soundEnabled) ?? d.soundEnabled
        soundTyping = try c.decodeIfPresent(Bool.self, forKey: .soundTyping) ?? d.soundTyping
        soundInteract = try c.decodeIfPresent(Bool.self, forKey: .soundInteract) ?? d.soundInteract
        soundVolume = try c.decodeIfPresent(Double.self, forKey: .soundVolume) ?? d.soundVolume
        soundProfile = try c.decodeIfPresent(SoundProfileKind.self, forKey: .soundProfile) ?? d.soundProfile

        statsOverlayMode = try c.decodeIfPresent(StatsOverlayMode.self, forKey: .statsOverlayMode) ?? d.statsOverlayMode
        restReminderEnabled = try c.decodeIfPresent(Bool.self, forKey: .restReminderEnabled) ?? d.restReminderEnabled
        restReminderMinutes = try c.decodeIfPresent(Int.self, forKey: .restReminderMinutes) ?? d.restReminderMinutes

        snapToEdges = try c.decodeIfPresent(Bool.self, forKey: .snapToEdges) ?? d.snapToEdges
        autoDockToEdges = try c.decodeIfPresent(Bool.self, forKey: .autoDockToEdges) ?? d.autoDockToEdges
        altDragWhenLocked = try c.decodeIfPresent(Bool.self, forKey: .altDragWhenLocked) ?? d.altDragWhenLocked
        autoStart = try c.decodeIfPresent(Bool.self, forKey: .autoStart) ?? d.autoStart
        autoCheckUpdates = try c.decodeIfPresent(Bool.self, forKey: .autoCheckUpdates) ?? d.autoCheckUpdates
        skippedUpdateVersion = try c.decodeIfPresent(String.self, forKey: .skippedUpdateVersion) ?? d.skippedUpdateVersion
        lastSettingsTab = try c.decodeIfPresent(Int.self, forKey: .lastSettingsTab) ?? d.lastSettingsTab

        privacyHotkey = try c.decodeIfPresent(MacHotkeyBinding.self, forKey: .privacyHotkey) ?? d.privacyHotkey
        lockHotkey = try c.decodeIfPresent(MacHotkeyBinding.self, forKey: .lockHotkey) ?? d.lockHotkey
        muteHotkey = try c.decodeIfPresent(MacHotkeyBinding.self, forKey: .muteHotkey) ?? d.muteHotkey
        nextCatHotkey = try c.decodeIfPresent(MacHotkeyBinding.self, forKey: .nextCatHotkey) ?? d.nextCatHotkey
    }

    mutating func clamp() {
        scale = min(max(scale, 0.5), 2.0)
        opacity = min(max(opacity, 0.3), 1.0)
        dayStartHour = (0...23).contains(dayStartHour) ? dayStartHour : 6
        dayStartMinute = (0...59).contains(dayStartMinute) ? dayStartMinute : 0
        nightStartHour = (0...23).contains(nightStartHour) ? nightStartHour : 18
        nightStartMinute = (0...59).contains(nightStartMinute) ? nightStartMinute : 0
        soundVolume = min(max(soundVolume, 0.05), 1.0)
        restReminderMinutes = min(max(restReminderMinutes, 10), 180)
        if !(0...5).contains(lastSettingsTab) { lastSettingsTab = 0 }
    }

    mutating func resetToDefaults(preserveWindowPosition: Bool) {
        let sx = preserveWindowPosition ? windowX : nil
        let sy = preserveWindowPosition ? windowY : nil
        let savedAutoStart = autoStart
        self = AppSettings()
        self.windowX = sx
        self.windowY = sy
        self.autoStart = savedAutoStart
    }

    static var supportDirectory: URL {
        let fm = FileManager.default
        let base = fm.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
            ?? fm.homeDirectoryForCurrentUser.appendingPathComponent("Library/Application Support")
        let dir = base.appendingPathComponent("CatKeyboard", isDirectory: true)
        if !fm.fileExists(atPath: dir.path) {
            try? fm.createDirectory(at: dir, withIntermediateDirectories: true)
        }
        return dir
    }

    static var settingsURL: URL {
        supportDirectory.appendingPathComponent("settings.json")
    }

    static var backupURL: URL {
        supportDirectory.appendingPathComponent("settings.json.bak")
    }

    private static let ioQueue = DispatchQueue(label: "com.catkeyboard.settings.io")

    static func load() -> AppSettings {
        if var loaded = tryDecode(from: settingsURL) {
            loaded.clamp()
            return loaded
        }
        if var healed = tryDecode(from: backupURL) {
            healed.clamp()
            healed.save(preservingBackup: true)
            return healed
        }
        return AppSettings()
    }

    private static func tryDecode(from url: URL) -> AppSettings? {
        guard let data = try? Data(contentsOf: url), !data.isEmpty else { return nil }
        return try? JSONDecoder().decode(AppSettings.self, from: data)
    }

    func save(preservingBackup: Bool = false) {
        var copy = self
        copy.clamp()
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys]
        guard let data = try? encoder.encode(copy) else { return }

        AppSettings.ioQueue.sync {
            let fm = FileManager.default
            let url = AppSettings.settingsURL
            let bak = AppSettings.backupURL
            let tmp = AppSettings.supportDirectory.appendingPathComponent("settings.\(UUID().uuidString).tmp")
            do {
                try data.write(to: tmp, options: .atomic)
                if fm.fileExists(atPath: url.path) {
                    if !preservingBackup {
                        let previous = try Data(contentsOf: url)
                        try previous.write(to: bak, options: .atomic)
                    }
                    _ = try fm.replaceItemAt(url, withItemAt: tmp)
                } else {
                    try fm.moveItem(at: tmp, to: url)
                }
            } catch {
                try? fm.removeItem(at: tmp)
                try? data.write(to: url, options: .atomic)
            }
        }
    }
}

enum ShiftScheduler {
    static func isDayWindow(settings: AppSettings, now: Date = Date()) -> Bool {
        let cal = Calendar.current
        let comps = cal.dateComponents([.hour, .minute], from: now)
        let nowMin = (comps.hour ?? 12) * 60 + (comps.minute ?? 0)
        let dayMin = settings.dayStartHour * 60 + settings.dayStartMinute
        let nightMin = settings.nightStartHour * 60 + settings.nightStartMinute
        if dayMin == nightMin { return true }
        if dayMin < nightMin {
            return nowMin >= dayMin && nowMin < nightMin
        } else {
            return nowMin >= dayMin || nowMin < nightMin
        }
    }

    static func resolveVariant(settings: AppSettings, now: Date = Date()) -> CatVariant {
        switch settings.shiftMode {
        case .forceWhite: return .white
        case .forceBlack: return .black
        case .fixed: return settings.fixedCatVariant
        case .auto:
            return isDayWindow(settings: settings, now: now) ? settings.dayCatVariant : settings.nightCatVariant
        }
    }
}

struct DailyStatEntry: Codable {
    var dateKey: String
    var keyPresses: Int = 0
    var mouseClicks: Int = 0
    var peakWpm: Int = 0
    var petCount: Int = 0
    var activeSeconds: Double = 0
}

final class TypingStatsTracker {
    private static let activeWindow: TimeInterval = 12
    private static let idleReset: TimeInterval = 300
    private let statsURL: URL
    private let dayFormatter: DateFormatter = {
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.timeZone = .autoupdatingCurrent
        formatter.dateFormat = "yyyy-MM-dd"
        return formatter
    }()

    private var entries: [DailyStatEntry] = []
    private var recentPressTimestamps: [TimeInterval] = []
    private var elapsed: TimeInterval = 0
    private var idleSeconds = TypingStatsTracker.idleReset
    private var activeSessionSeconds: TimeInterval = 0
    private var saveTimer: TimeInterval = 0
    private var dirty = false
    private(set) var currentWpm: Int = 0
    private(set) var isReminderPending: Bool = false

    var onRestReminderTriggered: ((Int) -> Void)?

    init(statsURL: URL = AppSettings.supportDirectory.appendingPathComponent("stats.json")) {
        self.statsURL = statsURL
        load()
    }

    private func dateKey(for date: Date) -> String {
        dayFormatter.string(from: date)
    }

    var today: DailyStatEntry {
        let key = dateKey(for: Date())
        if let found = entries.first(where: { $0.dateKey == key }) {
            return found
        }
        return DailyStatEntry(dateKey: key)
    }

    private func mutateToday(_ block: (inout DailyStatEntry) -> Void) {
        let key = dateKey(for: Date())
        if let idx = entries.firstIndex(where: { $0.dateKey == key }) {
            block(&entries[idx])
        } else {
            var entry = DailyStatEntry(dateKey: key)
            block(&entry)
            entries.append(entry)
            prune()
        }
        dirty = true
    }

    func recordKeyPress() {
        idleSeconds = 0
        recentPressTimestamps.append(elapsed)
        recomputeWpm()
        mutateToday { entry in
            entry.keyPresses += 1
            if currentWpm > entry.peakWpm {
                entry.peakWpm = currentWpm
            }
        }
    }

    func recordMouseClick() {
        idleSeconds = 0
        mutateToday { $0.mouseClicks += 1 }
    }

    func recordPetInteraction() {
        idleSeconds = 0
        if isReminderPending { acknowledgeRestReminder() }
        mutateToday { $0.petCount += 1 }
    }

    func resetToday() {
        let key = dateKey(for: Date())
        entries.removeAll { $0.dateKey == key }
        entries.append(DailyStatEntry(dateKey: key))
        recentPressTimestamps.removeAll()
        currentWpm = 0
        idleSeconds = Self.idleReset
        activeSessionSeconds = 0
        isReminderPending = false
        dirty = true
        flush()
    }

    func acknowledgeRestReminder() {
        isReminderPending = false
        activeSessionSeconds = 0
    }

    func getLast7Days() -> [DailyStatEntry] {
        let cal = Calendar.current
        let now = Date()
        var result: [DailyStatEntry] = []
        for offset in stride(from: -6, through: 0, by: 1) {
            let d = cal.date(byAdding: .day, value: offset, to: now) ?? now
            let key = dateKey(for: d)
            if let existing = entries.first(where: { $0.dateKey == key }) {
                result.append(existing)
            } else {
                result.append(DailyStatEntry(dateKey: key))
            }
        }
        return result
    }

    func update(dt: TimeInterval, reminderEnabled: Bool, reminderMinutes: Int) {
        guard dt.isFinite && dt > 0 else { return }
        let activeTime = min(dt, max(0, Self.activeWindow - idleSeconds))
        elapsed += dt
        idleSeconds += dt
        recomputeWpm()

        if activeTime > 0 {
            activeSessionSeconds += activeTime
            mutateToday { $0.activeSeconds += activeTime }
        }
        if idleSeconds >= Self.idleReset {
            activeSessionSeconds = 0
            isReminderPending = false
        }

        if reminderEnabled && !isReminderPending && activeSessionSeconds >= Double(reminderMinutes * 60) {
            isReminderPending = true
            onRestReminderTriggered?(reminderMinutes)
        }

        saveTimer += dt
        if dirty && saveTimer >= 15.0 {
            flush()
        }
    }

    private func recomputeWpm() {
        let cutoff = elapsed - 12.0
        while let first = recentPressTimestamps.first, first < cutoff {
            recentPressTimestamps.removeFirst()
        }
        // Standard 5 chars per word over 12s window -> count * 5 / 5 = count
        currentWpm = recentPressTimestamps.count
    }

    private func prune() {
        entries.sort { $0.dateKey < $1.dateKey }
        if entries.count > 14 {
            entries = Array(entries.suffix(14))
        }
    }

    private func load() {
        guard let data = try? Data(contentsOf: statsURL),
              let decoded = try? JSONDecoder().decode([DailyStatEntry].self, from: data) else {
            return
        }
        entries = decoded
        prune()
    }

    func flush() {
        saveTimer = 0
        guard dirty else { return }
        prune()
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted]
        do {
            try encoder.encode(entries).write(to: statsURL, options: .atomic)
            dirty = false
        } catch {
            // Keep the pending changes for the next flush.
        }
    }
}
