import AppKit
import ApplicationServices
import CoreLocation
import CoreWLAN
import ServiceManagement
import SystemConfiguration

private final class GuideDocumentView: NSView {
    override var isFlipped: Bool { true }
}

private final class RuleRowView: NSTableRowView {
    override func drawSelection(in dirtyRect: NSRect) {
        guard isSelected else { return }
        let light = effectiveAppearance.bestMatch(from: [.aqua, .darkAqua]) == .aqua
        paletteColor(light ? 0xEEECE8 : 0x2F4744).setFill()
        bounds.fill()
    }
}

private func paletteColor(_ rgb: UInt32) -> NSColor {
    NSColor(srgbRed: CGFloat((rgb >> 16) & 255) / 255,
            green: CGFloat((rgb >> 8) & 255) / 255,
            blue: CGFloat(rgb & 255) / 255, alpha: 1)
}

private final class PaletteButton: NSButton {
    var primary = false

    override func draw(_ dirtyRect: NSRect) {
        let light = effectiveAppearance.bestMatch(from: [.aqua, .darkAqua]) == .aqua
        let fill: UInt32
        if !isEnabled {
            fill = light ? 0xFFFFFF : 0x292D35
        } else if primary {
            fill = light ? (isHighlighted ? 0xEFB98D : 0xF5C9A6) : (isHighlighted ? 0x78C2AE : 0x92DAC6)
        } else {
            fill = light ? (isHighlighted ? 0xEEECE8 : 0xF4F3F1) : (isHighlighted ? 0x2F4744 : 0x313741)
        }
        let outline = NSBezierPath(roundedRect: bounds.insetBy(dx: 7, dy: 4), xRadius: 5, yRadius: 5)
        paletteColor(fill).setFill()
        outline.fill()
        paletteColor(primary ? fill : (light ? 0xE5E2DD : 0x3C4450)).setStroke()
        outline.stroke()
        let ink: UInt32 = primary ? (light ? 0x472F21 : 0x132823) : (light ? 0x272624 : 0xF1F4F8)
        if let image, imagePosition == .imageOnly {
            let size = image.size
            let rect = NSRect(x: bounds.midX - size.width / 2, y: bounds.midY - size.height / 2,
                              width: size.width, height: size.height)
            let tinted = NSImage(size: size, flipped: false) { imageRect in
                image.draw(in: imageRect)
                paletteColor(ink).setFill()
                imageRect.fill(using: .sourceIn)
                return true
            }
            tinted.draw(in: rect)
            return
        }
        let label = NSAttributedString(string: title, attributes: [
            .font: font ?? NSFont.systemFont(ofSize: NSFont.systemFontSize),
            .foregroundColor: paletteColor(isEnabled ? ink : (light ? 0x625F59 : 0xB7C0CC))
        ])
        let size = label.size()
        label.draw(at: NSPoint(x: bounds.midX - size.width / 2, y: bounds.midY - size.height / 2))
    }
}

final class Guard: NSObject, NSApplicationDelegate, CLLocationManagerDelegate, NSMenuDelegate, NSTableViewDataSource, NSTableViewDelegate {
    private let clashID = "io.github.clash-verge-rev.clash-verge-rev"
    private let location = CLLocationManager()
    private let wifi = CWWiFiClient.shared()
    private let defaults = UserDefaults.standard
    private var rules: [String] {
        get { defaults.stringArray(forKey: "blockedSSIDs") ?? [] }
        set { defaults.set(newValue, forKey: "blockedSSIDs") }
    }
    private var pausedRules: Set<String> {
        get { Set(defaults.stringArray(forKey: "pausedSSIDs") ?? []) }
        set { defaults.set(newValue.sorted(), forKey: "pausedSSIDs") }
    }
    private var status: NSStatusItem!
    private let menu = NSMenu()
    private var settingsWindow: NSWindow?
    private var guideWindow: NSWindow?
    private let settingsStatus = NSTextField(wrappingLabelWithString: "")
    private let wifiPermission = NSTextField(wrappingLabelWithString: "")
    private let controlPermission = NSTextField(wrappingLabelWithString: "")
    private let rulesTable = NSTableView()
    private let emptyRulesLabel = NSTextField(labelWithString: "尚未添加 Wi-Fi 规则")
    private let pauseRuleButton = PaletteButton()
    private let renameRuleButton = PaletteButton()
    private let allowRuleButton = PaletteButton()
    private var preferredRuleSelection: String?
    private let themeButton = PaletteButton()
    private var statusTitle: NSTextField?
    private var statusCard: NSBox?
    private var neutralCards: [NSBox] = []
    private let loginButton = NSButton(checkboxWithTitle: "登录时启动", target: nil, action: nil)
    private var displayedRules: [String]?
    private var displayedPausedRules: Set<String> = []
    private var timer: Timer?
    private var summary = ""
    private var proxyVerification: UUID?

    func applicationDidFinishLaunching(_ notification: Notification) {
        applySavedAppearance()
        status = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        status.button?.title = "Clash Mate"
        menu.delegate = self
        status.menu = menu
        location.delegate = self
        check()
        let timer = Timer(timeInterval: 2, repeats: true) { [weak self] _ in self?.check() }
        RunLoop.main.add(timer, forMode: .common)
        self.timer = timer
        openSettings()
        if !rules.isEmpty, location.authorizationStatus == .notDetermined {
            location.requestWhenInUseAuthorization()
        }
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows: Bool) -> Bool {
        openSettings()
        return false
    }

    @objc private func openSettings() {
        if settingsWindow == nil {
            let window = NSWindow(
                contentRect: NSRect(x: 0, y: 0, width: 680, height: 650),
                styleMask: [.titled, .closable, .miniaturizable], backing: .buffered, defer: false
            )
            window.title = "Clash Mate"
            window.collectionBehavior = [.moveToActiveSpace, .fullScreenAuxiliary]
            window.isReleasedWhenClosed = false
            window.minSize = NSSize(width: 620, height: 570)

            let appIcon = NSImageView()
            appIcon.image = NSApp.applicationIconImage
            appIcon.imageScaling = .scaleProportionallyUpOrDown
            appIcon.translatesAutoresizingMaskIntoConstraints = false
            NSLayoutConstraint.activate([
                appIcon.widthAnchor.constraint(equalToConstant: 58),
                appIcon.heightAnchor.constraint(equalToConstant: 58)
            ])
            let title = NSTextField(labelWithString: "Clash Mate")
            title.font = .systemFont(ofSize: 27, weight: .semibold)
            let subtitle = NSTextField(labelWithString: "按 Wi-Fi 自动关闭 Clash 系统代理")
            subtitle.identifier = NSUserInterfaceItemIdentifier("muted")
            let titleStack = NSStackView(views: [title, subtitle])
            titleStack.orientation = .vertical
            titleStack.alignment = .leading
            titleStack.spacing = 3
            themeButton.imagePosition = .imageOnly
            themeButton.translatesAutoresizingMaskIntoConstraints = false
            NSLayoutConstraint.activate([
                themeButton.widthAnchor.constraint(equalToConstant: 48),
                themeButton.heightAnchor.constraint(equalToConstant: 42)
            ])
            themeButton.bezelStyle = .texturedRounded
            themeButton.target = self
            themeButton.action = #selector(toggleTheme)
            let guideButton = PaletteButton()
            guideButton.imagePosition = .imageOnly
            guideButton.image = NSImage(systemSymbolName: "book", accessibilityDescription: "说明书")?
                .withSymbolConfiguration(.init(pointSize: 17, weight: .medium))
            guideButton.toolTip = "说明书"
            guideButton.setAccessibilityLabel("说明书")
            guideButton.target = self
            guideButton.action = #selector(openGuide)
            guideButton.translatesAutoresizingMaskIntoConstraints = false
            NSLayoutConstraint.activate([
                guideButton.widthAnchor.constraint(equalToConstant: 48),
                guideButton.heightAnchor.constraint(equalToConstant: 42)
            ])
            let headerActions = NSStackView(views: [guideButton, themeButton])
            headerActions.spacing = 4
            let header = NSStackView(views: [appIcon, titleStack, NSView(), headerActions])
            header.orientation = .horizontal
            header.alignment = .centerY
            header.spacing = 14

            let statusTitle = sectionLabel("当前状态")
            settingsStatus.font = .systemFont(ofSize: 15, weight: .medium)
            let statusCard = card(containing: [statusTitle, settingsStatus])
            self.statusTitle = statusTitle
            self.statusCard = statusCard

            let buttons = [
                PaletteButton(title: "添加当前 Wi-Fi", target: self, action: #selector(addCurrent)),
                PaletteButton(title: "手动添加 Wi-Fi", target: self, action: #selector(addManual))
            ]
            for button in buttons {
                button.setContentHuggingPriority(.required, for: .horizontal)
                button.setContentCompressionResistancePriority(.required, for: .horizontal)
            }
            buttons[0].bezelStyle = .rounded
            buttons[0].primary = true
            let rulesTitle = sectionLabel("Wi-Fi 规则")
            let rulesScroll = NSScrollView()
            rulesScroll.hasVerticalScroller = true
            rulesScroll.autohidesScrollers = true
            rulesScroll.drawsBackground = false
            rulesTable.frame = rulesScroll.contentView.bounds
            rulesTable.autoresizingMask = [.width]
            rulesTable.headerView = nil
            rulesTable.style = .plain
            rulesTable.backgroundColor = .clear
            rulesTable.rowHeight = 28
            rulesTable.columnAutoresizingStyle = .firstColumnOnlyAutoresizingStyle
            rulesTable.setAccessibilityLabel("Wi-Fi 规则")
            let nameColumn = NSTableColumn(identifier: NSUserInterfaceItemIdentifier("name"))
            nameColumn.resizingMask = .autoresizingMask
            let stateColumn = NSTableColumn(identifier: NSUserInterfaceItemIdentifier("state"))
            stateColumn.width = 82
            stateColumn.resizingMask = []
            rulesTable.addTableColumn(nameColumn)
            rulesTable.addTableColumn(stateColumn)
            rulesTable.delegate = self
            rulesTable.dataSource = self
            rulesScroll.documentView = rulesTable
            let ruleActions: [(PaletteButton, String, Selector)] = [
                (pauseRuleButton, "暂停规则", #selector(pauseSelectedRule)),
                (renameRuleButton, "修改 Wi-Fi 名称", #selector(renameSelectedRule)),
                (allowRuleButton, "允许 Clash", #selector(allowSelectedRule))
            ]
            for (button, title, action) in ruleActions {
                button.bezelStyle = .rounded
                button.title = title
                button.target = self
                button.action = action
            }
            let actions = NSStackView(views: ruleActions.map { $0.0 as NSView } + [NSView()])
            actions.orientation = .horizontal
            actions.spacing = 8
            let addButtons = NSStackView(views: Array(buttons.suffix(2)))
            addButtons.orientation = .horizontal
            addButtons.spacing = 8
            let rulesHeader = NSStackView(views: [rulesTitle, NSView(), addButtons])
            rulesHeader.orientation = .horizontal
            rulesHeader.alignment = .centerY
            let rulesList = NSView()
            emptyRulesLabel.identifier = NSUserInterfaceItemIdentifier("muted")
            rulesScroll.translatesAutoresizingMaskIntoConstraints = false
            emptyRulesLabel.translatesAutoresizingMaskIntoConstraints = false
            rulesList.addSubview(rulesScroll)
            rulesList.addSubview(emptyRulesLabel)
            NSLayoutConstraint.activate([
                rulesScroll.leadingAnchor.constraint(equalTo: rulesList.leadingAnchor),
                rulesScroll.trailingAnchor.constraint(equalTo: rulesList.trailingAnchor),
                rulesScroll.topAnchor.constraint(equalTo: rulesList.topAnchor),
                rulesScroll.bottomAnchor.constraint(equalTo: rulesList.bottomAnchor),
                emptyRulesLabel.centerXAnchor.constraint(equalTo: rulesList.centerXAnchor),
                emptyRulesLabel.centerYAnchor.constraint(equalTo: rulesList.centerYAnchor)
            ])
            let rulesCard = card(containing: [rulesHeader, rulesList, actions])

            let wifiHeading = sectionLabel("Wi-Fi 读取")
            let controlHeading = sectionLabel("Clash 开关控制")
            let grid = NSGridView(views: [
                [wifiHeading, controlHeading],
                [wifiPermission, controlPermission],
                [PaletteButton(title: "定位设置", target: self, action: #selector(openLocationSettings)),
                 PaletteButton(title: "重新检查", target: self, action: #selector(authorizeControl))]
            ])
            grid.columnSpacing = 20
            grid.rowSpacing = 8
            grid.xPlacement = .leading
            grid.yPlacement = .top
            grid.rowAlignment = .none
            for column in 0..<2 {
                grid.cell(atColumnIndex: column, rowIndex: 0).xPlacement = .fill
                grid.cell(atColumnIndex: column, rowIndex: 1).xPlacement = .fill
            }
            wifiHeading.widthAnchor.constraint(equalTo: controlHeading.widthAnchor).isActive = true
            let diagnostics = card(containing: [grid])
            neutralCards = [diagnostics, rulesCard]

            loginButton.target = self
            loginButton.action = #selector(toggleLogin)
            let footer = NSStackView(views: [loginButton, NSView()])
            footer.orientation = .horizontal

            let stack = NSStackView(views: [header, statusCard, diagnostics, rulesCard, footer])
            stack.orientation = .vertical
            stack.alignment = .leading
            stack.spacing = 12
            stack.translatesAutoresizingMaskIntoConstraints = false
            if let content = window.contentView {
                content.addSubview(stack)
                NSLayoutConstraint.activate([
                    stack.leadingAnchor.constraint(equalTo: content.leadingAnchor, constant: 24),
                    stack.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -24),
                    stack.topAnchor.constraint(equalTo: content.topAnchor, constant: 20),
                    stack.bottomAnchor.constraint(equalTo: content.bottomAnchor, constant: -20),
                    header.widthAnchor.constraint(equalTo: stack.widthAnchor),
                    statusCard.widthAnchor.constraint(equalTo: stack.widthAnchor),
                    diagnostics.widthAnchor.constraint(equalTo: stack.widthAnchor),
                    rulesCard.widthAnchor.constraint(equalTo: stack.widthAnchor),
                    footer.widthAnchor.constraint(equalTo: stack.widthAnchor),
                    rulesScroll.heightAnchor.constraint(greaterThanOrEqualToConstant: 190)
                ])
            }
            window.center()
            settingsWindow = window
            displayedRules = nil
            applySavedAppearance()
        }
        check()
        if settingsWindow?.isMiniaturized == true { settingsWindow?.deminiaturize(nil) }
        settingsWindow?.makeKeyAndOrderFront(nil)
        settingsWindow?.orderFrontRegardless()
        NSApp.activate(ignoringOtherApps: true)
    }

    @objc private func openGuide() {
        if let guideWindow {
            guideWindow.makeKeyAndOrderFront(nil)
            return
        }
        let sections: [(String, [(String, String)])] = [
            ("Wi‑Fi 读取", [
                ("已授权", "已获得定位权限"),
                ("待授权", "等待定位授权，点击「定位设置」后选择「允许」"),
                ("不可用", "定位权限不可用，请在「定位服务」中启用 Clash Mate")
            ]),
            ("Clash 开关控制", [
                ("已授权", "已获得辅助功能权限"),
                ("待授权", "等待辅助功能授权，请在「辅助功能」中启用 Clash Mate，若已启用仍无效，请从「应用程序」中重新添加")
            ]),
            ("当前状态", [
                ("等待定位授权", "尚未选择是否允许使用定位"),
                ("定位权限不可用", "定位权限已被拒绝或受限"),
                ("无法读取 Wi‑Fi 名称", "未连接 Wi‑Fi，或定位已授权但仍读不到名称，请确认 Wi‑Fi 已连接"),
                ("未匹配到自动关闭规则", "当前 Wi‑Fi 没有对应规则"),
                ("自动关闭规则已暂停", "当前 Wi‑Fi 的规则已暂停"),
                ("Clash 未运行", "Clash 未运行"),
                ("等待辅助功能授权", "尚未获得辅助功能权限"),
                ("找不到系统代理开关", "无法找到唯一且可读取的系统代理开关，请打开 Clash 首页，确保「系统代理」开关可见"),
                ("未能操作系统代理开关", "已找到开关，但无法处理其状态或点击失败"),
                ("系统代理已关闭", "系统代理开关已关闭"),
                ("系统代理仍开启", "核验发现仍有系统代理开启"),
                ("核验失败", "无法读取系统代理配置")
            ])
        ]
        let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 680, height: 590),
                              styleMask: [.titled, .closable], backing: .buffered, defer: false)
        window.title = "Clash Mate 显示说明书"
        window.isReleasedWhenClosed = false
        window.backgroundColor = settingsWindow?.backgroundColor ?? .windowBackgroundColor
        let scroll = NSScrollView()
        scroll.hasVerticalScroller = true
        scroll.autohidesScrollers = true
        scroll.drawsBackground = false
        window.contentView = scroll
        let document = GuideDocumentView()
        document.translatesAutoresizingMaskIntoConstraints = false
        scroll.documentView = document
        let stack = NSStackView()
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 7
        stack.translatesAutoresizingMaskIntoConstraints = false
        document.addSubview(stack)
        NSLayoutConstraint.activate([
            document.widthAnchor.constraint(equalTo: scroll.contentView.widthAnchor),
            stack.leadingAnchor.constraint(equalTo: document.leadingAnchor, constant: 24),
            stack.trailingAnchor.constraint(equalTo: document.trailingAnchor, constant: -24),
            stack.topAnchor.constraint(equalTo: document.topAnchor, constant: 20),
            stack.bottomAnchor.constraint(equalTo: document.bottomAnchor, constant: -20)
        ])
        for (sectionIndex, section) in sections.enumerated() {
            let (heading, entries) = section
            let title = sectionLabel(heading)
            title.font = .systemFont(ofSize: 15, weight: .semibold)
            stack.addArrangedSubview(title)
            stack.setCustomSpacing(13, after: title)
            for (index, entry) in entries.enumerated() {
                if index > 0 {
                    let separator = NSBox()
                    separator.boxType = .separator
                    stack.addArrangedSubview(separator)
                    separator.widthAnchor.constraint(equalTo: stack.widthAnchor).isActive = true
                }
                let row = guideRow(entry.0, entry.1)
                stack.addArrangedSubview(row)
                row.widthAnchor.constraint(equalTo: stack.widthAnchor).isActive = true
                if index == entries.count - 1 && sectionIndex < sections.count - 1 {
                    stack.setCustomSpacing(27, after: row)
                }
            }
        }
        guideWindow = window
        applyGuideAppearance(light: defaults.bool(forKey: "lightTheme"))
        window.center()
        window.makeKeyAndOrderFront(nil)
    }

    private func guideRow(_ status: String, _ detail: String) -> NSStackView {
        let left = NSTextField(labelWithString: status)
        let right = NSTextField(wrappingLabelWithString: detail)
        left.font = .systemFont(ofSize: 13, weight: .medium)
        right.font = .systemFont(ofSize: 13, weight: .regular)
        right.identifier = NSUserInterfaceItemIdentifier("muted")
        right.preferredMaxLayoutWidth = 450
        right.setContentHuggingPriority(.defaultLow, for: .horizontal)
        let row = NSStackView(views: [left, right])
        row.alignment = .top
        row.spacing = 18
        left.widthAnchor.constraint(equalToConstant: 148).isActive = true
        return row
    }

    private func applyGuideAppearance(light: Bool) {
        guard let guideWindow,
              let scroll = guideWindow.contentView as? NSScrollView,
              let document = scroll.documentView else { return }
        guideWindow.backgroundColor = settingsWindow?.backgroundColor ?? .windowBackgroundColor
        recolorText(in: document, light: light)
    }

    private func sectionLabel(_ text: String) -> NSTextField {
        let label = NSTextField(labelWithString: text)
        label.font = .systemFont(ofSize: NSFont.systemFontSize, weight: .semibold)
        return label
    }

    private func card(containing views: [NSView]) -> NSBox {
        let box = NSBox()
        box.boxType = .custom
        box.cornerRadius = 11
        box.borderWidth = 1
        box.borderColor = .separatorColor
        box.fillColor = .controlBackgroundColor
        box.contentViewMargins = NSSize(width: 16, height: 13)
        let stack = NSStackView(views: views)
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 9
        stack.translatesAutoresizingMaskIntoConstraints = false
        if let content = box.contentView {
            content.addSubview(stack)
            NSLayoutConstraint.activate([
                stack.leadingAnchor.constraint(equalTo: content.leadingAnchor),
                stack.trailingAnchor.constraint(equalTo: content.trailingAnchor),
                stack.topAnchor.constraint(equalTo: content.topAnchor),
                stack.bottomAnchor.constraint(equalTo: content.bottomAnchor)
            ])
            for view in views {
                view.widthAnchor.constraint(equalTo: stack.widthAnchor).isActive = true
            }
        }
        return box
    }

    private func check() {
        proxyVerification = nil
        let apps = NSRunningApplication.runningApplications(withBundleIdentifier: clashID)

        guard let ssid = wifi.interface()?.ssid() else {
            switch location.authorizationStatus {
            case .notDetermined:
                summary = "等待定位授权"
            case .denied, .restricted:
                summary = "定位权限不可用"
            default:
                summary = "无法读取 Wi‑Fi 名称"
            }
            updateStatus()
            return
        }
        guard rules.contains(ssid) else {
            summary = "\(ssid) · 未匹配到自动关闭规则"
            updateStatus()
            return
        }
        guard !pausedRules.contains(ssid) else {
            summary = "\(ssid) · 自动关闭规则已暂停"
            updateStatus()
            return
        }

        if let app = apps.first {
            summary = "\(ssid) · " + closeProxy(for: app, on: ssid)
        } else {
            summary = "\(ssid) · Clash 未运行"
        }
        updateStatus()
    }

    @objc private func authorizeControl() {
        let options = ["AXTrustedCheckOptionPrompt": true] as CFDictionary
        _ = AXIsProcessTrustedWithOptions(options)
        openPrivacySettings("Accessibility")
        check()
    }

    @objc private func openLocationSettings() {
        if location.authorizationStatus == .notDetermined {
            location.requestWhenInUseAuthorization()
        } else {
            openPrivacySettings("LocationServices")
        }
    }

    private func openPrivacySettings(_ pane: String) {
        if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_\(pane)") {
            NSWorkspace.shared.open(url)
        }
    }

    private func closeProxy(for app: NSRunningApplication, on ssid: String) -> String {
        guard AXIsProcessTrusted() else { return "等待辅助功能授权" }
        let root = AXUIElementCreateApplication(app.processIdentifier)
        AXUIElementSetMessagingTimeout(root, 0.15)
        let labels: Set<String> = ["系统代理", "系統代理", "System Proxy"]
        let nodes = descendants(of: root)
        var switches: [AXUIElement] = []
        for label in nodes where role(of: label) == "AXStaticText" {
            guard let title = attribute(label, kAXValueAttribute) as? String, labels.contains(title) else { continue }
            var row = label
            for _ in 0..<2 {
                guard let parent = attribute(row, kAXParentAttribute),
                      CFGetTypeID(parent) == AXUIElementGetTypeID() else { break }
                row = parent as! AXUIElement
                let controls = descendants(of: row).filter { ["AXCheckBox", "AXSwitch"].contains(role(of: $0)) }
                if controls.count == 1, let control = controls.first {
                    if !switches.contains(where: { CFEqual($0, control) }) { switches.append(control) }
                    break
                }
            }
        }
        guard switches.count == 1, let control = switches.first,
              let value = attribute(control, kAXValueAttribute) as? NSNumber else {
            return "找不到系统代理开关"
        }
        if value.intValue == 0 {
            verifySystemProxy(on: ssid, settlingDelay: 0)
            let prefix = "\(ssid) · "
            if summary == prefix + "系统代理仍开启" {
                return "系统代理仍开启"
            }
            if summary == prefix + "核验失败" {
                return "核验失败"
            }
            return "系统代理已关闭"
        }
        guard value.intValue == 1, AXUIElementPerformAction(control, kAXPressAction as CFString) == .success else {
            return "未能操作系统代理开关"
        }
        verifySystemProxy(on: ssid, settlingDelay: 0.4)
        return "系统代理已关闭"
    }

    private func verifySystemProxy(on ssid: String, settlingDelay: TimeInterval) {
        let request = UUID()
        proxyVerification = request
        DispatchQueue.global(qos: .utility).asyncAfter(deadline: .now() + settlingDelay) { [weak self] in
            let settings = SCDynamicStoreCopyProxies(nil) as? [String: Any]
            let keys = ["HTTPEnable", "HTTPSEnable", "SOCKSEnable", "FTPEnable",
                        "RTSPEnable", "GopherEnable", "ProxyAutoConfigEnable", "ProxyAutoDiscoveryEnable"]
            let enabled = settings.map { config in
                keys.contains { (config[$0] as? NSNumber)?.boolValue == true }
            }
            DispatchQueue.main.async { [weak self] in
                guard let self, self.proxyVerification == request,
                      self.rules.contains(ssid), !self.pausedRules.contains(ssid),
                      self.wifi.interface()?.ssid() == ssid else { return }
                let result: String
                switch enabled {
                case true?: result = "系统代理仍开启"
                case false?: result = "系统代理已关闭"
                case nil: result = "核验失败"
                }
                let verifiedSummary = "\(ssid) · " + result
                guard self.summary != verifiedSummary else { return }
                self.summary = verifiedSummary
                self.updateStatus()
            }
        }
    }

    private func attribute(_ node: AXUIElement, _ key: String) -> CFTypeRef? {
        var value: CFTypeRef?
        return AXUIElementCopyAttributeValue(node, key as CFString, &value) == .success ? value : nil
    }

    private func role(of node: AXUIElement) -> String {
        attribute(node, kAXRoleAttribute) as? String ?? ""
    }

    private func descendants(of root: AXUIElement) -> [AXUIElement] {
        var nodes = [root]
        var index = 0
        while index < nodes.count && nodes.count < 600 {
            let children = attribute(nodes[index], kAXChildrenAttribute) as? [AXUIElement] ?? []
            nodes.append(contentsOf: children.prefix(600 - nodes.count))
            index += 1
        }
        return nodes
    }

    private func updateStatus() {
        settingsStatus.stringValue = summary
        switch location.authorizationStatus {
        case .authorizedAlways, .authorizedWhenInUse:
            wifiPermission.stringValue = "Wi‑Fi 读取 · 已授权"
        case .notDetermined:
            wifiPermission.stringValue = "Wi‑Fi 读取 · 待授权"
        default:
            wifiPermission.stringValue = "Wi‑Fi 读取 · 不可用"
        }
        controlPermission.stringValue = AXIsProcessTrusted()
            ? "辅助功能控制 · 已授权"
            : "辅助功能控制 · 待授权"
        rebuildRulesList()
        updateLoginButton()
        status?.button?.toolTip = summary
        menu.items.first?.title = summary
    }

    private func applySavedAppearance() {
        let light = defaults.bool(forKey: "lightTheme")
        NSApp.appearance = NSAppearance(named: light ? .aqua : .darkAqua)
        let themeAction = light ? "切换到暗色" : "切换到浅色"
        themeButton.image = NSImage(systemSymbolName: light ? "sun.max" : "moon",
                                    accessibilityDescription: themeAction)?
            .withSymbolConfiguration(.init(pointSize: 17, weight: .medium))
        themeButton.toolTip = themeAction
        themeButton.setAccessibilityLabel(themeAction)
        // Match Windows/WindowPalette.cs.
        settingsWindow?.backgroundColor = paletteColor(light ? 0xF7F6F4 : 0x20232A)
        applyGuideAppearance(light: light)
        for card in neutralCards {
            card.fillColor = paletteColor(light ? 0xFFFFFF : 0x292D35)
        }
        for card in neutralCards + [statusCard].compactMap({ $0 }) {
            card.borderColor = paletteColor(light ? 0xE5E2DD : 0x3C4450)
        }
        statusCard?.fillColor = paletteColor(light ? 0xF1F0ED : 0x263939)
        if let content = settingsWindow?.contentView { recolorText(in: content, light: light) }
        statusTitle?.textColor = paletteColor(light ? 0x56514A : 0x92DAC6)
        rulesTable.reloadData(forRowIndexes: IndexSet(integersIn: 0..<rulesTable.numberOfRows),
                              columnIndexes: IndexSet(integersIn: 0..<rulesTable.numberOfColumns))
    }

    private func recolorText(in view: NSView, light: Bool) {
        if let label = view as? NSTextField {
            let muted = label === wifiPermission || label === controlPermission || label.identifier?.rawValue == "muted"
            label.textColor = paletteColor(muted ? (light ? 0x625F59 : 0xB7C0CC) : (light ? 0x272624 : 0xF1F4F8))
        }
        view.needsDisplay = true
        for child in view.subviews { recolorText(in: child, light: light) }
    }

    @objc private func toggleTheme() {
        let light = !defaults.bool(forKey: "lightTheme")
        defaults.set(light, forKey: "lightTheme")
        applySavedAppearance()
    }

    private func updateLoginButton() {
        guard #available(macOS 13.0, *) else {
            loginButton.isHidden = true
            return
        }
        let login = SMAppService.mainApp.status
        loginButton.state = login == .enabled ? .on : .off
        loginButton.title = login == .requiresApproval ? "在系统设置中批准登录启动" : "登录时启动"
    }

    private var visibleRules: [String] { displayedRules ?? [] }

    private var selectedRule: String? {
        let row = rulesTable.selectedRow
        return visibleRules.indices.contains(row) ? visibleRules[row] : nil
    }

    private func rebuildRulesList() {
        guard settingsWindow != nil else { return }
        let updated = rules
        let paused = pausedRules
        guard displayedRules != updated || displayedPausedRules != paused else { return }
        let selection = preferredRuleSelection ?? selectedRule
        let previousRow = rulesTable.selectedRow
        preferredRuleSelection = nil
        displayedRules = updated
        displayedPausedRules = paused
        emptyRulesLabel.isHidden = !updated.isEmpty
        rulesTable.reloadData()
        if !updated.isEmpty {
            let row = selection.flatMap { updated.firstIndex(of: $0) }
                ?? min(max(previousRow, 0), updated.count - 1)
            rulesTable.selectRowIndexes(IndexSet(integer: row), byExtendingSelection: false)
            rulesTable.scrollRowToVisible(row)
        }
        updateRuleActions()
    }

    func numberOfRows(in tableView: NSTableView) -> Int { visibleRules.count }

    func tableView(_ tableView: NSTableView, shouldSelectRow row: Int) -> Bool {
        visibleRules.indices.contains(row)
    }

    func tableView(_ tableView: NSTableView, rowViewForRow row: Int) -> NSTableRowView? {
        RuleRowView()
    }

    func tableView(_ tableView: NSTableView, viewFor tableColumn: NSTableColumn?, row: Int) -> NSView? {
        let isState = tableColumn?.identifier.rawValue == "state"
        guard visibleRules.indices.contains(row) else { return nil }
        let ssid = visibleRules[row]
        let paused = displayedPausedRules.contains(ssid)
        let title = isState ? (paused ? "已暂停" : "已启用") : ssid
        let label = NSTextField(labelWithString: title)
        label.lineBreakMode = .byTruncatingMiddle
        label.toolTip = isState ? nil : ssid
        let light = defaults.bool(forKey: "lightTheme")
        label.textColor = paletteColor(isState
            ? (light ? 0x56514A : (paused ? 0xB7C0CC : 0x92DAC6))
            : (light ? 0x272624 : 0xF1F4F8))
        let cell = NSView()
        label.translatesAutoresizingMaskIntoConstraints = false
        cell.addSubview(label)
        NSLayoutConstraint.activate([
            label.leadingAnchor.constraint(equalTo: cell.leadingAnchor, constant: isState ? 9 : 0),
            label.trailingAnchor.constraint(equalTo: cell.trailingAnchor, constant: -9),
            label.centerYAnchor.constraint(equalTo: cell.centerYAnchor)
        ])
        if isState { label.alignment = .right }
        return cell
    }

    func tableViewSelectionDidChange(_ notification: Notification) {
        updateRuleActions()
    }

    private func updateRuleActions() {
        let selection = selectedRule
        pauseRuleButton.title = selection.map { displayedPausedRules.contains($0) } == true ? "恢复规则" : "暂停规则"
        for button in [pauseRuleButton, renameRuleButton, allowRuleButton] {
            button.isEnabled = selection != nil
            button.needsDisplay = true
        }
    }

    @objc private func pauseSelectedRule() { togglePause(selectedRule) }
    @objc private func renameSelectedRule() {
        if let selectedRule { edit(selectedRule) }
    }
    @objc private func allowSelectedRule() { remove(selectedRule) }

    func menuNeedsUpdate(_ menu: NSMenu) {
        check()
        menu.removeAllItems()
        menu.addItem(withTitle: summary, action: nil, keyEquivalent: "")
        add("打开设置窗口", #selector(openSettings))
        add("授权读取 Wi-Fi 名称", #selector(authorize))
        add("授权控制系统代理开关", #selector(authorizeControl))
        menu.addItem(.separator())
        add("添加当前 Wi-Fi", #selector(addCurrent)).isEnabled = wifi.interface()?.ssid() != nil
        add("手动添加 Wi-Fi…", #selector(addManual))
        for ssid in rules {
            let item = NSMenuItem(title: ssid, action: nil, keyEquivalent: "")
            let submenu = NSMenu()
            let pauseTitle = pausedRules.contains(ssid) ? "恢复规则" : "暂停规则"
            for (title, action) in [(pauseTitle, #selector(togglePauseFromMenu(_:))), ("修改名称…", #selector(renameRule(_:))), ("允许 Clash", #selector(removeRule(_:)))] {
                let command = submenu.addItem(withTitle: title, action: action, keyEquivalent: "")
                command.target = self
                command.representedObject = ssid
            }
            item.submenu = submenu
            menu.addItem(item)
        }
        menu.addItem(.separator())
        if #available(macOS 13.0, *) {
            let login = SMAppService.mainApp.status
            add(login == .requiresApproval ? "在系统设置中批准登录启动" : "登录时启动", #selector(toggleLogin))
                .state = login == .enabled ? .on : .off
        }
        add("退出 Clash Mate", #selector(quit))
    }

    @discardableResult
    private func add(_ title: String, _ action: Selector) -> NSMenuItem {
        let item = menu.addItem(withTitle: title, action: action, keyEquivalent: "")
        item.target = self
        return item
    }

    @objc private func authorize() {
        if location.authorizationStatus == .notDetermined {
            location.requestWhenInUseAuthorization()
        } else {
            let alert = NSAlert()
            alert.messageText = "读取 Wi-Fi 名称"
            alert.informativeText = "如菜单仍显示无法读取，请在系统设置 → 隐私与安全性 → 定位服务中开启 Clash Mate 的权限，并确认 Wi-Fi 已连接。"
            show(alert)
        }
    }

    func locationManagerDidChangeAuthorization(_ manager: CLLocationManager) { check() }

    @objc private func addCurrent() {
        guard let ssid = wifi.interface()?.ssid(), !rules.contains(ssid) else { return }
        rules.append(ssid)
        preferredRuleSelection = ssid
        check()
    }

    @objc private func addManual() { edit(nil) }
    @objc private func renameRule(_ item: NSMenuItem) { edit(item.representedObject as? String) }
    @objc private func removeRule(_ item: NSMenuItem) {
        remove(item.representedObject as? String)
    }
    @objc private func togglePauseFromMenu(_ item: NSMenuItem) { togglePause(item.representedObject as? String) }
    private func togglePause(_ value: String?) {
        guard let ssid = value, rules.contains(ssid) else { return }
        var paused = pausedRules
        if paused.remove(ssid) == nil { paused.insert(ssid) }
        pausedRules = paused
        check()
    }

    private func remove(_ value: String?) {
        guard let ssid = value else { return }
        rules.removeAll { $0 == ssid }
        pausedRules.remove(ssid)
        check()
    }

    private func edit(_ old: String?) {
        let alert = NSAlert()
        alert.messageText = old == nil ? "添加 Wi-Fi" : "修改 Wi-Fi 名称"
        alert.informativeText = "请输入完整的 Wi‑Fi 名称（区分大小写）"
        let field = NSTextField(frame: NSRect(x: 0, y: 0, width: 300, height: 24))
        field.stringValue = old ?? ""
        alert.accessoryView = field
        alert.window.initialFirstResponder = field
        alert.addButton(withTitle: "保存")
        alert.addButton(withTitle: "取消")
        guard show(alert) == .alertFirstButtonReturn else { return }
        let ssid = field.stringValue
        guard !ssid.isEmpty, ssid.utf8.count <= 32 else {
            let error = NSAlert()
            error.messageText = ssid.isEmpty
                ? "请输入 Wi‑Fi 名称"
                : "Wi‑Fi 名称过长，最多 32 字节"
            error.addButton(withTitle: "确定")
            show(error)
            return
        }
        guard ssid != old, !rules.contains(ssid) else { return }
        if let old, let index = rules.firstIndex(of: old) {
            rules[index] = ssid
            if pausedRules.remove(old) != nil { pausedRules.insert(ssid) }
        }
        else { rules.append(ssid) }
        preferredRuleSelection = ssid
        check()
    }

    @discardableResult private func show(_ alert: NSAlert) -> NSApplication.ModalResponse {
        NSApp.activate(ignoringOtherApps: true)
        return alert.runModal()
    }

    @objc private func toggleLogin() {
        if #available(macOS 13.0, *) {
            let service = SMAppService.mainApp
            do {
                switch service.status {
                case .enabled: try service.unregister()
                case .requiresApproval: SMAppService.openSystemSettingsLoginItems()
                default: try service.register()
                }
            } catch {
                let alert = NSAlert(error: error)
                show(alert)
            }
            updateLoginButton()
        }
    }

    @objc private func quit() { NSApp.terminate(nil) }
}

let app = NSApplication.shared
let delegate = Guard()
app.delegate = delegate
app.setActivationPolicy(.regular)
app.run()
