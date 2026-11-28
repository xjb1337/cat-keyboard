import AppKit
import Carbon.HIToolbox

private final class SettingsPanel: NSWindow {
    var onLocalKeyDown: ((NSEvent) -> Void)?
    var onInterceptKeyDown: ((NSEvent) -> Bool)?

    override func sendEvent(_ event: NSEvent) {
        if event.type == .keyDown {
            if onInterceptKeyDown?(event) == true { return }
            onLocalKeyDown?(event)
        }
        super.sendEvent(event)
    }

    override func performKeyEquivalent(with event: NSEvent) -> Bool {
        if event.type == .keyDown, onInterceptKeyDown?(event) == true {
            return true
        }
        return super.performKeyEquivalent(with: event)
    }
}

final class SettingsWindowController: NSWindowController, NSWindowDelegate {
    private var getSettings: () -> AppSettings
    private var updateSettings: ((inout AppSettings) -> Void) -> Void
    private let statsTracker: TypingStatsTracker
    private var activeCat: CatVariant

    var onPreviewHandover: (() -> Void)?
    var onResetPosition: (() -> Void)?
    var onPreviewSound: (() -> Void)?
    var onPreviewSoundProfile: ((SoundProfileKind) -> Void)?
    var onLocalAuditionKey: ((Int) -> Void)?
    var onRequestAppExit: (() -> Void)?
    var onRequestAccessibility: (() -> Void)?
    var onHotkeyRecordingChanged: ((Bool) -> Void)?

    private var navButtons: [NSButton] = []
    private var pageViews: [NSView] = []
    private var pageTitleLabel: NSTextField!
    private var sidebarCatLabel: NSTextField!
    private var currentTabIndex: Int = 0

    // Tab 0
    private var shiftModeSeg: NSSegmentedControl!
    private var dayBreedPop: NSPopUpButton!
    private var nightBreedPop: NSPopUpButton!
    private var fixedBreedPop: NSPopUpButton!
    private var dayHourPop: NSPopUpButton!
    private var dayMinPop: NSPopUpButton!
    private var nightHourPop: NSPopUpButton!
    private var nightMinPop: NSPopUpButton!

    // Tab 1
    private var kbThemePop: NSPopUpButton!
    private let portraitRenderer = CatCanvasView(frame: .zero)
    private let outfitPortrait = NSImageView()
    private var wardrobeCat: NSPopUpButton!
    private var glassesSwitch: NSButton!
    private var bowSwitch: NSButton!
    private var headwear: NSSegmentedControl!
    private var scaleSlider: NSSlider!
    private var scaleLabel: NSTextField!
    private var opacitySlider: NSSlider!
    private var opacityLabel: NSTextField!

    // Tab 2
    private var showBubblesSwitch: NSSwitch!
    private var bubbleFilterSeg: NSSegmentedControl!
    private var showScrollSwitch: NSSwitch!
    private var fullscreenSeg: NSSegmentedControl!
    private var privacyStyleSeg: NSSegmentedControl!
    private var manualPrivacySwitch: NSSwitch!

    // Tab 3
    private var soundEnabledSwitch: NSSwitch!
    private var volumeSlider: NSSlider!
    private var volumeLabel: NSTextField!
    private var soundProfilePop: NSPopUpButton!
    private let auditionField = NSTextField()
    var isAuditioning: Bool {
        guard currentTabIndex == 3, window?.isKeyWindow == true, let editor = auditionField.currentEditor() else { return false }
        return window?.firstResponder === editor
    }
    private var soundTypingSwitch: NSSwitch!
    private var soundInteractSwitch: NSSwitch!

    // Tab 4
    private var statKeysLabel: NSTextField!
    private var statClicksLabel: NSTextField!
    private var statWpmLabel: NSTextField!
    private var statPetsLabel: NSTextField!
    private var chartContainer: NSStackView!
    private var statsOverlaySeg: NSSegmentedControl!
    private var restReminderSwitch: NSSwitch!
    private var restMinutesSeg: NSSegmentedControl!
    private let restMinuteChoices = [25, 45, 60, 90]

    // Tab 5
    private var snapEdgesSwitch: NSSwitch!
    private var autoDockSwitch: NSSwitch!
    private var lockSwitch: NSSwitch!
    private var altDragSwitch: NSSwitch!
    private var autoStartSwitch: NSSwitch!
    private var hotkeyButtons: [NSButton] = []
    private var recordingSlot: Int?
    private let hotkeyModel = FullKeyboardModel()
    private var autoUpdateSwitch: NSSwitch!
    private var updateStatusLabel: NSTextField!
    private var updateNotesLabel: NSTextField!
    private var checkUpdateButton: NSButton!
    private var installUpdateButton: NSButton!
    private var cachedRelease: UpdateReleaseInfo?
    private var statsTimer: Timer?

    init(
        getSettings: @escaping () -> AppSettings,
        updateSettings: @escaping ((inout AppSettings) -> Void) -> Void,
        statsTracker: TypingStatsTracker,
        activeCat: CatVariant,
        initialRelease: UpdateReleaseInfo?
    ) {
        self.getSettings = getSettings
        self.updateSettings = updateSettings
        self.statsTracker = statsTracker
        self.activeCat = activeCat
        self.cachedRelease = initialRelease

        let win = SettingsPanel(
            contentRect: NSRect(x: 0, y: 0, width: 700, height: 530),
            styleMask: [.titled, .closable, .miniaturizable],
            backing: .buffered,
            defer: false
        )
        win.title = "猫猫敲键盘 · 设置"
        win.center()
        win.isReleasedWhenClosed = false
        win.level = .floating
        super.init(window: win)
        win.delegate = self

        win.onInterceptKeyDown = { [weak self] event in
            self?.handleHotkeyIntercept(event) ?? false
        }
        win.onLocalKeyDown = { [weak self] event in
            guard let self = self, self.isAuditioning else { return }
            self.onLocalAuditionKey?(Int(event.keyCode))
        }
        buildUI()
        syncActiveCat(activeCat)
        refreshFromSettings()
        if let rel = cachedRelease { applyUpdateInfo(rel) }
        selectTab(getSettings().lastSettingsTab, persist: false)

        statsTimer = Timer.scheduledTimer(withTimeInterval: 2.0, repeats: true) { [weak self] _ in
            guard let self = self, self.currentTabIndex == 4 else { return }
            self.refreshStats()
        }
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) has not been implemented")
    }

    deinit {
        statsTimer?.invalidate()
    }

    func syncActiveCat(_ cat: CatVariant) {
        activeCat = cat
        window?.appearance = NSAppearance(named: cat.isDarkMood ? .darkAqua : .aqua)
        sidebarCatLabel?.stringValue = "当前当班 · \(cat.displayName)"
    }

    func setUpdateInfo(_ info: UpdateReleaseInfo) {
        cachedRelease = info
        applyUpdateInfo(info)
    }

    func openUpdateTabAndCheck() {
        showWindow(nil)
        NSApp.activate(ignoringOtherApps: true)
        selectTab(5, persist: true)
        if cachedRelease == nil || cachedRelease?.hasUpdate == false {
            startCheckUpdate()
        }
    }

    // MARK: - Layout

    private func buildUI() {
        guard let content = window?.contentView else { return }

        let root = NSView(frame: content.bounds)
        root.autoresizingMask = [.width, .height]
        content.addSubview(root)

        let sidebarW: CGFloat = 176
        let sidebar = NSVisualEffectView(frame: NSRect(x: 0, y: 0, width: sidebarW, height: content.bounds.height))
        sidebar.autoresizingMask = [.height]
        sidebar.material = .sidebar
        sidebar.blendingMode = .behindWindow
        root.addSubview(sidebar)

        let appTitle = makeLabel("猫猫敲键盘", size: 15, bold: true)
        appTitle.frame = NSRect(x: 18, y: content.bounds.height - 44, width: 140, height: 22)
        appTitle.autoresizingMask = [.minYMargin]
        sidebar.addSubview(appTitle)

        sidebarCatLabel = makeLabel("当前当班", size: 11.5, bold: false, secondary: true)
        sidebarCatLabel.frame = NSRect(x: 18, y: content.bounds.height - 64, width: 144, height: 18)
        sidebarCatLabel.autoresizingMask = [.minYMargin]
        sidebar.addSubview(sidebarCatLabel)

        let tabs = ["猫咪排班", "外观与装扮", "气泡与场景", "音效与轴体", "统计与陪伴", "窗口与系统"]
        for (idx, title) in tabs.enumerated() {
            let btn = NSButton(title: title, target: self, action: #selector(onNavClicked(_:)))
            btn.tag = idx
            btn.bezelStyle = .recessed
            btn.isBordered = true
            btn.setButtonType(.pushOnPushOff)
            btn.alignment = .left
            btn.font = NSFont.systemFont(ofSize: 13, weight: .medium)
            btn.frame = NSRect(x: 12, y: content.bounds.height - 108 - CGFloat(idx) * 34, width: sidebarW - 24, height: 28)
            btn.autoresizingMask = [.minYMargin]
            sidebar.addSubview(btn)
            navButtons.append(btn)
        }

        let verLabel = makeLabel("macOS v\(AppInfo.version)", size: 11, bold: false, secondary: true)
        verLabel.frame = NSRect(x: 18, y: 14, width: 140, height: 16)
        sidebar.addSubview(verLabel)

        // Right detail area
        let rightFrame = NSRect(x: sidebarW, y: 0, width: content.bounds.width - sidebarW, height: content.bounds.height)
        let rightHost = NSView(frame: rightFrame)
        rightHost.autoresizingMask = [.width, .height]
        root.addSubview(rightHost)

        pageTitleLabel = makeLabel("猫咪排班", size: 18, bold: true)
        pageTitleLabel.frame = NSRect(x: 24, y: rightFrame.height - 46, width: 320, height: 26)
        pageTitleLabel.autoresizingMask = [.minYMargin]
        rightHost.addSubview(pageTitleLabel)

        let pageContainer = NSRect(x: 20, y: 14, width: rightFrame.width - 40, height: rightFrame.height - 72)
        let builders: [() -> NSView] = [
            buildCatShiftPage,
            buildAppearancePage,
            buildBubblesPage,
            buildSoundPage,
            buildStatsPage,
            buildSystemPage
        ]

        for builder in builders {
            let scroll = NSScrollView(frame: pageContainer)
            scroll.autoresizingMask = [.width, .height]
            scroll.hasVerticalScroller = true
            scroll.drawsBackground = false
            scroll.borderType = .noBorder
            let doc = builder()
            doc.frame = NSRect(x: 0, y: 0, width: pageContainer.width - 14, height: max(pageContainer.height, doc.fittingSize.height + 16))
            scroll.documentView = doc
            scroll.isHidden = true
            rightHost.addSubview(scroll)
            pageViews.append(scroll)
        }
    }

    @objc private func onNavClicked(_ sender: NSButton) {
        selectTab(sender.tag, persist: true)
    }

    private func selectTab(_ index: Int, persist: Bool) {
        stopHotkeyRecording()
        let idx = max(0, min(5, index))
        currentTabIndex = idx
        let headers = ["猫咪排班", "外观与装扮", "气泡与场景", "音效与轴体", "统计与陪伴", "窗口与系统"]
        pageTitleLabel.stringValue = headers[idx]
        for (i, b) in navButtons.enumerated() { b.state = (i == idx) ? .on : .off }
        for (i, p) in pageViews.enumerated() { p.isHidden = (i != idx) }
        if idx == 4 { refreshStats() }
        if persist {
            updateSettings { $0.lastSettingsTab = idx }
        }
    }

    // MARK: - Pages

    private func buildCatShiftPage() -> NSView {
        let stack = makePageStack()

        let shortcuts = NSStackView(views: [
            NSButton(title: "猫咪衣橱", target: self, action: #selector(openWardrobe)),
            NSButton(title: "试敲音效", target: self, action: #selector(openAudition))
        ])
        shortcuts.spacing = 8
        stack.addArrangedSubview(shortcuts)

        shiftModeSeg = NSSegmentedControl(labels: ["昼夜自动换岗", "固定单只猫猫"], trackingMode: .selectOne, target: self, action: #selector(onShiftModeChanged))
        stack.addArrangedSubview(makeRow("换岗模式", control: shiftModeSeg))

        dayBreedPop = makeBreedPopup(action: #selector(onBreedChanged))
        stack.addArrangedSubview(makeRow("日班猫猫", control: dayBreedPop))

        dayHourPop = makeNumberPopup(count: 24, action: #selector(onTimeChanged))
        dayMinPop = makeNumberPopup(count: 60, action: #selector(onTimeChanged))
        stack.addArrangedSubview(makeRow("日班上岗时间", control: makeTimePair(dayHourPop, dayMinPop)))

        nightBreedPop = makeBreedPopup(action: #selector(onBreedChanged))
        stack.addArrangedSubview(makeRow("夜班猫猫", control: nightBreedPop))

        nightHourPop = makeNumberPopup(count: 24, action: #selector(onTimeChanged))
        nightMinPop = makeNumberPopup(count: 60, action: #selector(onTimeChanged))
        stack.addArrangedSubview(makeRow("夜班接班时间", control: makeTimePair(nightHourPop, nightMinPop)))

        fixedBreedPop = makeBreedPopup(action: #selector(onBreedChanged))
        stack.addArrangedSubview(makeRow("固定当班猫猫", control: fixedBreedPop))

        let previewBtn = NSButton(title: "演示挥爪换岗动画", target: self, action: #selector(onPreviewHandoverClick))
        previewBtn.bezelStyle = .rounded
        stack.addArrangedSubview(previewBtn)
        return stack
    }

    private func buildAppearancePage() -> NSView {
        let stack = makePageStack()
        stack.addArrangedSubview(makeSectionHeader("猫咪衣橱"))
        wardrobeCat = makeBreedPopup(action: #selector(refreshWardrobe))
        wardrobeCat.selectItem(at: activeCat.rawValue)
        wardrobeCat.setAccessibilityLabel("试穿猫咪")
        stack.addArrangedSubview(makeRow("试穿猫咪", control: wardrobeCat))

        let choices = NSStackView()
        choices.orientation = .vertical
        choices.alignment = .leading
        choices.spacing = 10
        glassesSwitch = NSButton(checkboxWithTitle: "圆框眼镜", target: self, action: #selector(onOutfitChanged))
        bowSwitch = NSButton(checkboxWithTitle: "蝴蝶结", target: self, action: #selector(onOutfitChanged))
        choices.addArrangedSubview(NSStackView(views: [glassesSwitch, bowSwitch]))
        choices.addArrangedSubview(makeLabel("头饰", size: 12, bold: false, secondary: true))
        headwear = NSSegmentedControl(labels: ["不戴", "耳机", "皇冠"], trackingMode: .selectOne,
                                     target: self, action: #selector(onOutfitChanged))
        headwear.setAccessibilityLabel("头饰")
        choices.addArrangedSubview(headwear)
        outfitPortrait.imageScaling = .scaleProportionallyUpOrDown
        outfitPortrait.widthAnchor.constraint(equalToConstant: 142).isActive = true
        outfitPortrait.heightAnchor.constraint(equalToConstant: 122).isActive = true
        let fitting = NSStackView(views: [outfitPortrait, choices])
        fitting.spacing = 24
        stack.addArrangedSubview(fitting)

        kbThemePop = NSPopUpButton()
        for t in KeyboardThemeKind.allCases { kbThemePop.addItem(withTitle: t.displayName) }
        kbThemePop.target = self; kbThemePop.action = #selector(onAppearanceChanged)
        stack.addArrangedSubview(makeRow("键盘配色", control: kbThemePop))

        scaleSlider = NSSlider(value: 1.0, minValue: 0.5, maxValue: 2.0, target: self, action: #selector(onSliderChanged))
        scaleLabel = makeLabel("100%", size: 12, bold: true)
        stack.addArrangedSubview(makeRow("挂件尺寸", control: makeSliderRow(scaleSlider, scaleLabel)))

        opacitySlider = NSSlider(value: 1.0, minValue: 0.3, maxValue: 1.0, target: self, action: #selector(onSliderChanged))
        opacityLabel = makeLabel("100%", size: 12, bold: true)
        stack.addArrangedSubview(makeRow("不透明度", control: makeSliderRow(opacitySlider, opacityLabel)))
        return stack
    }

    private func buildBubblesPage() -> NSView {
        let stack = makePageStack()

        showBubblesSwitch = makeSwitch(action: #selector(onBubblesChanged))
        stack.addArrangedSubview(makeRow("显示键鼠气泡", control: showBubblesSwitch))

        bubbleFilterSeg = NSSegmentedControl(labels: ["全部键鼠", "仅组合快捷键"], trackingMode: .selectOne, target: self, action: #selector(onBubblesChanged))
        stack.addArrangedSubview(makeRow("气泡过滤", control: bubbleFilterSeg))

        showScrollSwitch = makeSwitch(action: #selector(onBubblesChanged))
        stack.addArrangedSubview(makeRow("显示滚轮气泡", control: showScrollSwitch))

        fullscreenSeg = NSSegmentedControl(labels: ["隐藏并静音", "仅静音", "不干预"], trackingMode: .selectOne, target: self, action: #selector(onBubblesChanged))
        stack.addArrangedSubview(makeRow("同屏全屏应用时", control: fullscreenSeg))

        manualPrivacySwitch = makeSwitch(action: #selector(onBubblesChanged))
        stack.addArrangedSubview(makeRow("手动隐私模式", control: manualPrivacySwitch))

        privacyStyleSeg = NSSegmentedControl(labels: ["脱敏 •••", "隐藏气泡"], trackingMode: .selectOne, target: self, action: #selector(onBubblesChanged))
        stack.addArrangedSubview(makeRow("隐私保护方式", control: privacyStyleSeg))
        return stack
    }

    private func buildSoundPage() -> NSView {
        let stack = makePageStack()

        soundEnabledSwitch = makeSwitch(action: #selector(onSoundChanged))
        stack.addArrangedSubview(makeRow("开启音效", control: soundEnabledSwitch))

        volumeSlider = NSSlider(value: 0.55, minValue: 0.05, maxValue: 1.0, target: self, action: #selector(onVolumeChanged))
        volumeLabel = makeLabel("55%", size: 12, bold: true)
        stack.addArrangedSubview(makeRow("主音量", control: makeSliderRow(volumeSlider, volumeLabel)))

        soundProfilePop = NSPopUpButton()
        for p in SoundProfileKind.allCases { soundProfilePop.addItem(withTitle: p.displayName) }
        soundProfilePop.target = self; soundProfilePop.action = #selector(onSoundProfileChanged)
        stack.addArrangedSubview(makeRow("键盘轴体音色", control: soundProfilePop))
        auditionField.placeholderString = "在这里试敲"
        auditionField.setAccessibilityLabel("试敲区")
        auditionField.widthAnchor.constraint(equalToConstant: 222).isActive = true
        stack.addArrangedSubview(makeRow("试敲区", control: auditionField))

        soundTypingSwitch = makeSwitch(action: #selector(onSoundChanged))
        stack.addArrangedSubview(makeRow("键鼠敲击音效", control: soundTypingSwitch))

        soundInteractSwitch = makeSwitch(action: #selector(onSoundChanged))
        stack.addArrangedSubview(makeRow("猫猫互动与换岗音效", control: soundInteractSwitch))
        return stack
    }

    private func buildStatsPage() -> NSView {
        let stack = makePageStack()

        let metricsRow = NSStackView()
        metricsRow.orientation = .horizontal
        metricsRow.distribution = .fillEqually
        metricsRow.spacing = 10
        statKeysLabel = addMetricBox(to: metricsRow, title: "今日敲击")
        statClicksLabel = addMetricBox(to: metricsRow, title: "鼠标点击")
        statWpmLabel = addMetricBox(to: metricsRow, title: "峰值 WPM")
        statPetsLabel = addMetricBox(to: metricsRow, title: "摸猫次数")
        stack.addArrangedSubview(metricsRow)

        let chartHeader = NSStackView()
        chartHeader.orientation = .horizontal
        let chartTitle = makeLabel("近 7 天敲击趋势", size: 12.5, bold: true, secondary: true)
        let resetBtn = NSButton(title: "清空今日", target: self, action: #selector(onResetTodayStats))
        resetBtn.bezelStyle = .rounded
        chartHeader.addArrangedSubview(chartTitle)
        chartHeader.addArrangedSubview(NSView())
        chartHeader.addArrangedSubview(resetBtn)
        stack.addArrangedSubview(chartHeader)

        chartContainer = NSStackView()
        chartContainer.orientation = .horizontal
        chartContainer.distribution = .fillEqually
        chartContainer.alignment = .bottom
        chartContainer.spacing = 8
        chartContainer.heightAnchor.constraint(equalToConstant: 82).isActive = true
        stack.addArrangedSubview(chartContainer)

        statsOverlaySeg = NSSegmentedControl(labels: ["悬停/打字", "常驻", "关闭"], trackingMode: .selectOne, target: self, action: #selector(onStatsSettingChanged))
        stack.addArrangedSubview(makeRow("桌面统计胶囊", control: statsOverlaySeg))

        restReminderSwitch = makeSwitch(action: #selector(onStatsSettingChanged))
        stack.addArrangedSubview(makeRow("久坐休息提醒", control: restReminderSwitch))

        restMinutesSeg = NSSegmentedControl(labels: ["25 分", "45 分", "60 分", "90 分"], trackingMode: .selectOne, target: self, action: #selector(onStatsSettingChanged))
        stack.addArrangedSubview(makeRow("连续活跃阈值", control: restMinutesSeg))
        return stack
    }

    private func buildSystemPage() -> NSView {
        let stack = makePageStack()

        snapEdgesSwitch = makeSwitch(action: #selector(onSystemChanged))
        stack.addArrangedSubview(makeRow("拖拽贴边自动吸附", control: snapEdgesSwitch))

        autoDockSwitch = makeSwitch(action: #selector(onSystemChanged))
        stack.addArrangedSubview(makeRow("拖到屏幕边缘自动收进边框", control: autoDockSwitch))

        lockSwitch = makeSwitch(action: #selector(onSystemChanged))
        stack.addArrangedSubview(makeRow("锁定位置与鼠标穿透", control: lockSwitch))

        altDragSwitch = makeSwitch(action: #selector(onSystemChanged))
        stack.addArrangedSubview(makeRow("锁定时按住 ⌥ Option 临时拖拽", control: altDragSwitch))

        autoStartSwitch = makeSwitch(action: #selector(onAutoStartChanged))
        stack.addArrangedSubview(makeRow("登录 macOS 时自动启动", control: autoStartSwitch))

        // Global Hotkeys section
        stack.addArrangedSubview(makeSectionHeader("全局快捷键 · 点击按钮录制"))
        let slotLabels = ["隐私模式", "锁定位置与穿透", "静音切换", "切换猫猫"]
        hotkeyButtons.removeAll()
        for (idx, title) in slotLabels.enumerated() {
            let recBtn = NSButton(title: "未设置", target: self, action: #selector(onHotkeyButtonClick(_:)))
            recBtn.tag = idx
            recBtn.bezelStyle = .rounded
            recBtn.widthAnchor.constraint(equalToConstant: 136).isActive = true

            let clrBtn = NSButton(title: "清除", target: self, action: #selector(onClearHotkeyClick(_:)))
            clrBtn.tag = idx
            clrBtn.bezelStyle = .rounded

            let pair = NSStackView(views: [recBtn, clrBtn])
            pair.orientation = .horizontal
            pair.spacing = 6
            stack.addArrangedSubview(makeRow(title, control: pair))
            hotkeyButtons.append(recBtn)
        }

        // Online Update section
        stack.addArrangedSubview(makeSectionHeader("在线更新 · GitHub"))
        updateStatusLabel = makeLabel("当前版本 v\(AppInfo.version) · 未检查", size: 12.5, bold: false)
        checkUpdateButton = NSButton(title: "检查更新", target: self, action: #selector(onCheckUpdateClick))
        checkUpdateButton.bezelStyle = .rounded
        stack.addArrangedSubview(makeRow("", control: makePair(updateStatusLabel, checkUpdateButton)))

        autoUpdateSwitch = makeSwitch(action: #selector(onSystemChanged))
        stack.addArrangedSubview(makeRow("启动时自动检查更新", control: autoUpdateSwitch))

        updateNotesLabel = makeLabel("", size: 11.5, bold: false, secondary: true)
        updateNotesLabel.maximumNumberOfLines = 3
        updateNotesLabel.isHidden = true
        stack.addArrangedSubview(updateNotesLabel)

        let updBtnRow = NSStackView()
        updBtnRow.orientation = .horizontal
        updBtnRow.spacing = 8
        installUpdateButton = NSButton(title: "下载并安装更新", target: self, action: #selector(onInstallUpdateClick))
        installUpdateButton.bezelStyle = .rounded
        installUpdateButton.isHidden = true
        let openRelBtn = NSButton(title: "GitHub 发布页", target: self, action: #selector(onOpenReleasesPage))
        openRelBtn.bezelStyle = .rounded
        updBtnRow.addArrangedSubview(installUpdateButton)
        updBtnRow.addArrangedSubview(openRelBtn)
        stack.addArrangedSubview(updBtnRow)

        // Persistence & Permissions section
        stack.addArrangedSubview(makeSectionHeader("配置记忆与权限"))
        let actionRow = NSStackView()
        actionRow.orientation = .horizontal
        actionRow.spacing = 8
        let resetPosBtn = NSButton(title: "重置位置", target: self, action: #selector(onResetPosClick))
        resetPosBtn.bezelStyle = .rounded
        let openCfgBtn = NSButton(title: "打开配置目录", target: self, action: #selector(onOpenConfigDirClick))
        openCfgBtn.bezelStyle = .rounded
        let axBtn = NSButton(title: "辅助功能权限", target: self, action: #selector(onAccessibilityClick))
        axBtn.bezelStyle = .rounded
        let resetAllBtn = NSButton(title: "恢复默认", target: self, action: #selector(onResetAllClick))
        resetAllBtn.bezelStyle = .rounded
        actionRow.addArrangedSubview(resetPosBtn)
        actionRow.addArrangedSubview(openCfgBtn)
        actionRow.addArrangedSubview(axBtn)
        actionRow.addArrangedSubview(resetAllBtn)
        stack.addArrangedSubview(actionRow)

        return stack
    }

    // MARK: - Bind & Refresh

    func refreshFromSettings() {
        let s = getSettings()
        shiftModeSeg.selectedSegment = (s.shiftMode == .auto) ? 0 : 1
        dayBreedPop.selectItem(at: s.dayCatVariant.rawValue)
        nightBreedPop.selectItem(at: s.nightCatVariant.rawValue)
        fixedBreedPop.selectItem(at: s.fixedCatVariant.rawValue)
        dayHourPop.selectItem(at: s.dayStartHour)
        dayMinPop.selectItem(at: s.dayStartMinute)
        nightHourPop.selectItem(at: s.nightStartHour)
        nightMinPop.selectItem(at: s.nightStartMinute)

        kbThemePop.selectItem(at: s.keyboardTheme.rawValue)
        refreshWardrobe()
        scaleSlider.doubleValue = s.scale
        scaleLabel.stringValue = "\(Int(round(s.scale * 100)))%"
        opacitySlider.doubleValue = s.opacity
        opacityLabel.stringValue = "\(Int(round(s.opacity * 100)))%"

        showBubblesSwitch.state = s.showBubbles ? .on : .off
        bubbleFilterSeg.selectedSegment = s.bubbleFilter.rawValue
        showScrollSwitch.state = s.showScrollBubbles ? .on : .off
        fullscreenSeg.selectedSegment = s.fullscreenBehavior.rawValue
        manualPrivacySwitch.state = s.manualPrivacy ? .on : .off
        privacyStyleSeg.selectedSegment = s.privacyMaskStyle.rawValue

        soundEnabledSwitch.state = s.soundEnabled ? .on : .off
        auditionField.isEnabled = s.soundEnabled
        volumeSlider.doubleValue = s.soundVolume
        volumeLabel.stringValue = "\(Int(round(s.soundVolume * 100)))%"
        soundProfilePop.selectItem(at: s.soundProfile.rawValue)
        soundTypingSwitch.state = s.soundTyping ? .on : .off
        soundInteractSwitch.state = s.soundInteract ? .on : .off

        statsOverlaySeg.selectedSegment = s.statsOverlayMode.rawValue
        restReminderSwitch.state = s.restReminderEnabled ? .on : .off
        if let idx = restMinuteChoices.firstIndex(of: s.restReminderMinutes) {
            restMinutesSeg.selectedSegment = idx
        } else {
            restMinutesSeg.selectedSegment = 1
        }

        snapEdgesSwitch.state = s.snapToEdges ? .on : .off
        autoDockSwitch.state = s.autoDockToEdges ? .on : .off
        lockSwitch.state = s.isLockedClickThrough ? .on : .off
        altDragSwitch.state = s.altDragWhenLocked ? .on : .off
        autoStartSwitch.state = StartupManager.isAutoStartEnabled() ? .on : .off
        autoUpdateSwitch.state = s.autoCheckUpdates ? .on : .off
        refreshHotkeyButtons()
        refreshStats()
    }

    func refreshStats() {
        let t = statsTracker.today
        statKeysLabel?.stringValue = "\(t.keyPresses)"
        statClicksLabel?.stringValue = "\(t.mouseClicks)"
        statWpmLabel?.stringValue = "\(t.peakWpm)"
        statPetsLabel?.stringValue = "\(t.petCount)"

        guard let container = chartContainer else { return }
        for v in container.arrangedSubviews {
            container.removeArrangedSubview(v)
            v.removeFromSuperview()
        }
        let days = statsTracker.getLast7Days()
        let maxKeys = max(100, days.map { $0.keyPresses }.max() ?? 100)
        for (i, d) in days.enumerated() {
            let isToday = (i == days.count - 1)
            let col = NSStackView()
            col.orientation = .vertical
            col.alignment = .centerX
            col.spacing = 4

            let barH = max(5.0, Double(d.keyPresses) / Double(maxKeys) * 56.0)
            let bar = NSView()
            bar.wantsLayer = true
            bar.layer?.cornerRadius = 4
            bar.layer?.backgroundColor = (isToday ? NSColor(srgbRed: 0.80, green: 0.47, blue: 0.36, alpha: 1) : NSColor.tertiaryLabelColor).cgColor
            bar.translatesAutoresizingMaskIntoConstraints = false
            bar.widthAnchor.constraint(equalToConstant: 20).isActive = true
            bar.heightAnchor.constraint(equalToConstant: CGFloat(barH)).isActive = true

            let shortDate = d.dateKey.count >= 10 ? String(d.dateKey.suffix(5)) : d.dateKey
            let lbl = makeLabel(isToday ? "今天" : shortDate, size: 10, bold: isToday, secondary: !isToday)
            col.addArrangedSubview(bar)
            col.addArrangedSubview(lbl)
            container.addArrangedSubview(col)
        }
    }

    // MARK: - Actions

    @objc private func onShiftModeChanged() {
        updateSettings { $0.shiftMode = (self.shiftModeSeg.selectedSegment == 0) ? .auto : .fixed }
    }

    @objc private func onBreedChanged() {
        updateSettings {
            $0.dayCatVariant = CatVariant(rawValue: self.dayBreedPop.indexOfSelectedItem) ?? .white
            $0.nightCatVariant = CatVariant(rawValue: self.nightBreedPop.indexOfSelectedItem) ?? .black
            $0.fixedCatVariant = CatVariant(rawValue: self.fixedBreedPop.indexOfSelectedItem) ?? .white
        }
    }

    @objc private func onTimeChanged() {
        updateSettings {
            $0.dayStartHour = max(0, self.dayHourPop.indexOfSelectedItem)
            $0.dayStartMinute = max(0, self.dayMinPop.indexOfSelectedItem)
            $0.nightStartHour = max(0, self.nightHourPop.indexOfSelectedItem)
            $0.nightStartMinute = max(0, self.nightMinPop.indexOfSelectedItem)
        }
    }

    @objc private func onPreviewHandoverClick() { onPreviewHandover?() }

    @objc private func openWardrobe() { selectTab(1, persist: true) }

    @objc private func openAudition() {
        selectTab(3, persist: true)
        if auditionField.isEnabled { window?.makeFirstResponder(auditionField) }
    }

    private var fittingCat: CatVariant {
        CatVariant(rawValue: wardrobeCat.indexOfSelectedItem) ?? activeCat
    }

    @objc private func refreshWardrobe() {
        let cat = fittingCat
        let outfit = getSettings().outfit(for: cat)
        glassesSwitch.state = outfit.glasses ? .on : .off
        bowSwitch.state = outfit.bow ? .on : .off
        headwear.selectedSegment = outfit.head.rawValue
        outfitPortrait.image = portraitRenderer.wardrobePortrait(for: cat, outfit: outfit)
        outfitPortrait.setAccessibilityLabel(cat.displayName + "试穿预览")
    }

    @objc private func onOutfitChanged() {
        let outfit = CatOutfit(glasses: glassesSwitch.state == .on, bow: bowSwitch.state == .on,
                              head: HeadwearKind(rawValue: headwear.selectedSegment) ?? .none)
        let cat = fittingCat
        updateSettings { $0.setOutfit(outfit, for: cat) }
        refreshWardrobe()
    }

    @objc private func onAppearanceChanged() {
        updateSettings {
            $0.keyboardTheme = KeyboardThemeKind(rawValue: self.kbThemePop.indexOfSelectedItem) ?? .auto
        }
    }

    @objc private func onSliderChanged() {
        let sc = (scaleSlider.doubleValue * 20.0).rounded() / 20.0
        let op = (opacitySlider.doubleValue * 20.0).rounded() / 20.0
        scaleLabel.stringValue = "\(Int(round(sc * 100)))%"
        opacityLabel.stringValue = "\(Int(round(op * 100)))%"
        updateSettings {
            $0.scale = sc
            $0.opacity = op
        }
    }

    @objc private func onBubblesChanged() {
        updateSettings {
            $0.showBubbles = (self.showBubblesSwitch.state == .on)
            $0.bubbleFilter = BubbleFilterMode(rawValue: self.bubbleFilterSeg.selectedSegment) ?? .all
            $0.showScrollBubbles = (self.showScrollSwitch.state == .on)
            $0.fullscreenBehavior = FullscreenBehavior(rawValue: self.fullscreenSeg.selectedSegment) ?? .hideAndMute
            $0.manualPrivacy = (self.manualPrivacySwitch.state == .on)
            $0.privacyMaskStyle = PrivacyMaskStyle(rawValue: self.privacyStyleSeg.selectedSegment) ?? .maskDots
        }
    }

    @objc private func onSoundChanged() {
        auditionField.isEnabled = soundEnabledSwitch.state == .on
        updateSettings {
            $0.soundEnabled = (self.soundEnabledSwitch.state == .on)
            $0.soundTyping = (self.soundTypingSwitch.state == .on)
            $0.soundInteract = (self.soundInteractSwitch.state == .on)
        }
    }

    @objc private func onVolumeChanged() {
        let v = (volumeSlider.doubleValue * 20.0).rounded() / 20.0
        volumeLabel.stringValue = "\(Int(round(v * 100)))%"
        updateSettings { $0.soundVolume = v }
        onPreviewSound?()
    }

    @objc private func onSoundProfileChanged() {
        let prof = SoundProfileKind(rawValue: soundProfilePop.indexOfSelectedItem) ?? .thock
        updateSettings { $0.soundProfile = prof }
        onPreviewSoundProfile?(prof)
    }

    @objc private func onResetTodayStats() {
        statsTracker.resetToday()
        refreshStats()
    }

    @objc private func onStatsSettingChanged() {
        let mins = restMinuteChoices[max(0, min(restMinuteChoices.count - 1, restMinutesSeg.selectedSegment))]
        updateSettings {
            $0.statsOverlayMode = StatsOverlayMode(rawValue: self.statsOverlaySeg.selectedSegment) ?? .smartHover
            $0.restReminderEnabled = (self.restReminderSwitch.state == .on)
            $0.restReminderMinutes = mins
        }
    }

    @objc private func onSystemChanged() {
        updateSettings {
            $0.snapToEdges = (self.snapEdgesSwitch.state == .on)
            $0.autoDockToEdges = (self.autoDockSwitch.state == .on)
            $0.isLockedClickThrough = (self.lockSwitch.state == .on)
            $0.altDragWhenLocked = (self.altDragSwitch.state == .on)
            $0.autoCheckUpdates = (self.autoUpdateSwitch.state == .on)
        }
    }

    func windowWillClose(_ notification: Notification) {
        stopHotkeyRecording()
    }

    private func bindingForSlot(_ slot: Int, in settings: AppSettings) -> MacHotkeyBinding {
        switch slot {
        case 0: return settings.privacyHotkey
        case 1: return settings.lockHotkey
        case 2: return settings.muteHotkey
        default: return settings.nextCatHotkey
        }
    }

    private func setBinding(_ binding: MacHotkeyBinding, forSlot slot: Int, in settings: inout AppSettings) {
        switch slot {
        case 0: settings.privacyHotkey = binding
        case 1: settings.lockHotkey = binding
        case 2: settings.muteHotkey = binding
        default: settings.nextCatHotkey = binding
        }
    }

    private func refreshHotkeyButtons() {
        let s = getSettings()
        for (idx, btn) in hotkeyButtons.enumerated() {
            if recordingSlot == idx {
                btn.title = "请按下组合键..."
            } else {
                btn.title = bindingForSlot(idx, in: s).formatDisplay(model: hotkeyModel)
            }
        }
    }

    private func stopHotkeyRecording() {
        guard recordingSlot != nil else { return }
        recordingSlot = nil
        onHotkeyRecordingChanged?(false)
        refreshHotkeyButtons()
    }

    @objc private func onHotkeyButtonClick(_ sender: NSButton) {
        if recordingSlot == sender.tag {
            stopHotkeyRecording()
            return
        }
        recordingSlot = sender.tag
        onHotkeyRecordingChanged?(true)
        refreshHotkeyButtons()
    }

    @objc private func onClearHotkeyClick(_ sender: NSButton) {
        let slot = sender.tag
        if recordingSlot == slot {
            recordingSlot = nil
            onHotkeyRecordingChanged?(false)
        }
        updateSettings { s in
            self.setBinding(.empty, forSlot: slot, in: &s)
        }
        refreshHotkeyButtons()
    }

    private func handleHotkeyIntercept(_ event: NSEvent) -> Bool {
        guard let slot = recordingSlot else { return false }
        let code = Int(event.keyCode)
        if MacKeyFormatter.isModifierKeyCode(code) { return true }
        if code == kVK_Escape {
            stopHotkeyRecording()
            return true
        }
        var cgFlags: CGEventFlags = []
        if event.modifierFlags.contains(.control) { cgFlags.insert(.maskControl) }
        if event.modifierFlags.contains(.option) { cgFlags.insert(.maskAlternate) }
        if event.modifierFlags.contains(.shift) { cgFlags.insert(.maskShift) }
        if event.modifierFlags.contains(.command) { cgFlags.insert(.maskCommand) }
        if cgFlags.isEmpty && (code == kVK_Delete || code == kVK_ForwardDelete) {
            recordingSlot = nil
            onHotkeyRecordingChanged?(false)
            updateSettings { s in
                self.setBinding(.empty, forSlot: slot, in: &s)
            }
            refreshHotkeyButtons()
            return true
        }
        guard MacHotkeyBinding.isValid(modifiers: cgFlags.rawValue, keyCode: code) else {
            return true
        }
        let binding = MacHotkeyBinding(modifiers: cgFlags.rawValue, keyCode: code)
        recordingSlot = nil
        onHotkeyRecordingChanged?(false)
        updateSettings { s in
            for other in 0..<4 where other != slot {
                if self.bindingForSlot(other, in: s) == binding {
                    self.setBinding(.empty, forSlot: other, in: &s)
                }
            }
            self.setBinding(binding, forSlot: slot, in: &s)
        }
        refreshHotkeyButtons()
        return true
    }

    @objc private func onAutoStartChanged() {
        let desired = (autoStartSwitch.state == .on)
        StartupManager.setAutoStart(desired)
        let actual = StartupManager.isAutoStartEnabled()
        autoStartSwitch.state = actual ? .on : .off
        updateSettings { $0.autoStart = actual }
    }

    @objc private func onCheckUpdateClick() { startCheckUpdate() }

    private func startCheckUpdate() {
        checkUpdateButton.isEnabled = false
        updateStatusLabel.stringValue = "当前版本 v\(AppInfo.version) · 正在检查..."
        UpdateService.checkForUpdates { [weak self] info in
            guard let self = self else { return }
            self.checkUpdateButton.isEnabled = true
            self.cachedRelease = info
            self.applyUpdateInfo(info)
        }
    }

    private func applyUpdateInfo(_ info: UpdateReleaseInfo) {
        if let err = info.errorMessage {
            updateStatusLabel.stringValue = "v\(AppInfo.version) · \(err)"
            updateNotesLabel.isHidden = true
            installUpdateButton.isHidden = true
            return
        }
        if info.hasUpdate {
            updateStatusLabel.stringValue = "v\(AppInfo.version) · 发现新版本 v\(info.version)"
            let notes = info.releaseNotes.replacingOccurrences(of: "\n", with: " ").trimmingCharacters(in: .whitespacesAndNewlines)
            updateNotesLabel.stringValue = notes.isEmpty ? "GitHub 已发布 v\(info.version)" : String(notes.prefix(150))
            updateNotesLabel.isHidden = false
            installUpdateButton.isHidden = (info.downloadURL == nil)
        } else {
            updateStatusLabel.stringValue = "当前版本 v\(AppInfo.version) · 已是最新版本"
            updateNotesLabel.isHidden = true
            installUpdateButton.isHidden = true
        }
    }

    @objc private func onInstallUpdateClick() {
        guard let rel = cachedRelease else { return }
        installUpdateButton.isEnabled = false
        checkUpdateButton.isEnabled = false
        UpdateService.downloadAndInstall(
            release: rel,
            onStatus: { [weak self] msg in
                self?.updateStatusLabel.stringValue = msg
            },
            onFinished: { [weak self] shouldExit, message in
                guard let self = self else { return }
                self.checkUpdateButton.isEnabled = true
                if let message = message {
                    self.updateStatusLabel.stringValue = message
                }
                if shouldExit {
                    self.onRequestAppExit?()
                } else {
                    self.installUpdateButton.isEnabled = true
                }
            }
        )
    }

    @objc private func onOpenReleasesPage() {
        let url = cachedRelease?.htmlURL ?? AppInfo.releasesPageURL
        NSWorkspace.shared.open(url)
    }

    @objc private func onResetPosClick() { onResetPosition?() }

    @objc private func onOpenConfigDirClick() {
        NSWorkspace.shared.open(AppSettings.supportDirectory)
    }

    @objc private func onAccessibilityClick() {
        onRequestAccessibility?()
    }

    @objc private func onResetAllClick() {
        let alert = NSAlert()
        alert.messageText = "恢复默认设置"
        alert.informativeText = "将所有外观、音效与交互选项恢复为默认值（保留当前窗口位置）？"
        alert.addButton(withTitle: "恢复默认")
        alert.addButton(withTitle: "取消")
        if alert.runModal() == .alertFirstButtonReturn {
            updateSettings { $0.resetToDefaults(preserveWindowPosition: true) }
            refreshFromSettings()
        }
    }

    // MARK: - Helpers

    private func makePageStack() -> NSStackView {
        let s = NSStackView()
        s.orientation = .vertical
        s.alignment = .leading
        s.spacing = 12
        s.edgeInsets = NSEdgeInsets(top: 6, left: 4, bottom: 16, right: 10)
        return s
    }

    private func makeLabel(_ text: String, size: CGFloat, bold: Bool, secondary: Bool = false) -> NSTextField {
        let tf = NSTextField(labelWithString: text)
        tf.font = NSFont.systemFont(ofSize: size, weight: bold ? .semibold : .regular)
        tf.textColor = secondary ? .secondaryLabelColor : .labelColor
        return tf
    }

    private func makeSectionHeader(_ text: String) -> NSTextField {
        let tf = makeLabel(text, size: 12.5, bold: true, secondary: true)
        return tf
    }

    private func makeRow(_ title: String, control: NSView) -> NSView {
        let row = NSStackView()
        row.orientation = .horizontal
        row.alignment = .centerY
        row.spacing = 12
        row.translatesAutoresizingMaskIntoConstraints = false
        row.widthAnchor.constraint(equalToConstant: 462).isActive = true
        if !title.isEmpty {
            let lbl = makeLabel(title, size: 13, bold: false)
            row.addArrangedSubview(lbl)
            row.addArrangedSubview(NSView())
        }
        row.addArrangedSubview(control)
        return row
    }

    private func makeSwitch(action: Selector) -> NSSwitch {
        let sw = NSSwitch()
        sw.target = self
        sw.action = action
        return sw
    }

    private func makeBreedPopup(action: Selector) -> NSPopUpButton {
        let pop = NSPopUpButton()
        for b in CatVariant.allCases { pop.addItem(withTitle: b.displayName) }
        pop.target = self; pop.action = action
        return pop
    }

    private func makeNumberPopup(count: Int, action: Selector) -> NSPopUpButton {
        let pop = NSPopUpButton()
        for i in 0..<count { pop.addItem(withTitle: String(format: "%02d", i)) }
        pop.target = self; pop.action = action
        return pop
    }

    private func makeTimePair(_ h: NSPopUpButton, _ m: NSPopUpButton) -> NSStackView {
        let sp = NSStackView(views: [h, makeLabel(":", size: 13, bold: true), m])
        sp.orientation = .horizontal
        sp.spacing = 4
        return sp
    }

    private func makeSliderRow(_ slider: NSSlider, _ label: NSTextField) -> NSStackView {
        slider.widthAnchor.constraint(equalToConstant: 150).isActive = true
        label.widthAnchor.constraint(equalToConstant: 44).isActive = true
        label.alignment = .right
        let sp = NSStackView(views: [slider, label])
        sp.orientation = .horizontal
        sp.spacing = 8
        return sp
    }

    private func makePair(_ left: NSView, _ right: NSView) -> NSStackView {
        let sp = NSStackView(views: [left, NSView(), right])
        sp.orientation = .horizontal
        sp.widthAnchor.constraint(equalToConstant: 460).isActive = true
        return sp
    }

    private func addMetricBox(to parent: NSStackView, title: String) -> NSTextField {
        let box = NSBox()
        box.boxType = .custom
        box.cornerRadius = 8
        box.borderWidth = 1
        box.borderColor = NSColor.separatorColor
        box.fillColor = NSColor.controlBackgroundColor
        box.contentViewMargins = NSSize(width: 8, height: 8)

        let val = makeLabel("0", size: 17, bold: true)
        let lbl = makeLabel(title, size: 11, bold: false, secondary: true)
        let sp = NSStackView(views: [val, lbl])
        sp.orientation = .vertical
        sp.alignment = .leading
        sp.spacing = 2
        box.contentView = sp
        parent.addArrangedSubview(box)
        return val
    }
}
