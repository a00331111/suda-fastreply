import AppKit

/// 无边框悬浮面板：允许成为 key window，Esc 自动隐藏
final class FloatingPanel: NSWindow {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { true }

    override func cancelOperation(_ sender: Any?) {
        orderOut(nil)
    }
}

/// 翻转坐标容器，布局变化时回调
final class PanelContentView: NSView {
    var onLayout: (() -> Void)?

    override var isFlipped: Bool { true }

    override func layout() {
        super.layout()
        onLayout?()
    }
}

final class MainWindowController: NSWindowController, NSWindowDelegate,
                                  NSSearchFieldDelegate, NSTableViewDataSource, NSTableViewDelegate {

    static let rowHeight: CGFloat = 82

    private let store = LibraryStore.shared
    private var config = AppConfig.load()

    private let searchField = NSSearchField()
    private let tableView = NSTableView()
    private let scrollView = NSScrollView()
    private let statusLabel = NSTextField(labelWithString: "")
    private let libraryPopup = NSPopUpButton()
    private let bottomBar = PanelContentView()
    private let addButton = NSButton()
    private let editButton = NSButton()
    private let deleteButton = NSButton()
    private let folderButton = NSButton()
    private let pinButton = NSButton()
    private let closeButton = NSButton()

    private var rows: [PhraseItem] = []
    private var keyMonitor: Any?
    private var frameSaveWork: DispatchWorkItem?
    private var editController: EditWindowController?
    private var isReloading = false

    init() {
        let cfg = AppConfig.load()
        let rect = NSRect(x: 0, y: 0, width: 460, height: 540)
        let panel = FloatingPanel(contentRect: rect, styleMask: [.borderless],
                                  backing: .buffered, defer: false)
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.hasShadow = true
        panel.isMovableByWindowBackground = true
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        panel.level = cfg.alwaysOnTop ? .floating : .normal

        super.init(window: panel)

        config = cfg
        panel.delegate = self
        buildUI(panel)
        restoreFrame()
        installKeyMonitor()
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) 未实现")
    }

    deinit {
        if let monitor = keyMonitor {
            NSEvent.removeMonitor(monitor)
        }
    }

    // MARK: - UI

    private func buildUI(_ panel: NSWindow) {
        let content = PanelContentView(frame: panel.frame)
        content.wantsLayer = true
        content.layer?.cornerRadius = 14
        content.layer?.masksToBounds = true
        content.layer?.borderWidth = 1
        content.layer?.borderColor = NSColor.separatorColor.withAlphaComponent(0.55).cgColor
        let bg = NSColor.windowBackgroundColor.withAlphaComponent(0.98)
        content.layer?.backgroundColor = (bg.usingColorSpace(.sRGB) ?? bg).cgColor
        content.autoresizingMask = [.width, .height]
        content.onLayout = { [weak self] in self?.layoutContent() }
        panel.contentView = content

        searchField.placeholderString = "搜索问题 / 答案 / 分类，支持拼音首字母，空格分词"
        searchField.font = .systemFont(ofSize: 13)
        searchField.delegate = self
        searchField.target = self
        searchField.action = #selector(searchCommitted)
        searchField.sendsWholeSearchString = false

        let column = NSTableColumn(identifier: NSUserInterfaceItemIdentifier("phrase"))
        column.resizingMask = .autoresizingMask
        tableView.addTableColumn(column)
        tableView.headerView = nil
        tableView.rowHeight = MainWindowController.rowHeight
        tableView.intercellSpacing = NSSize(width: 0, height: 4)
        tableView.backgroundColor = .clear
        tableView.selectionHighlightStyle = .none
        tableView.allowsEmptySelection = true
        tableView.allowsMultipleSelection = false
        tableView.dataSource = self
        tableView.delegate = self
        tableView.target = self
        tableView.action = #selector(rowSingleClicked)
        tableView.doubleAction = #selector(rowDoubleClicked)
        tableView.columnAutoresizingStyle = .uniformColumnAutoresizingStyle

        scrollView.documentView = tableView
        scrollView.hasVerticalScroller = true
        scrollView.drawsBackground = false
        scrollView.autohidesScrollers = true
        scrollView.borderType = .noBorder

        statusLabel.font = .systemFont(ofSize: 10.5)
        statusLabel.textColor = .tertiaryLabelColor
        statusLabel.alignment = .right
        statusLabel.lineBreakMode = .byTruncatingMiddle

        libraryPopup.target = self
        libraryPopup.action = #selector(libraryChanged)
        libraryPopup.controlSize = .small
        libraryPopup.font = .systemFont(ofSize: 11.5)

        configureSymbolButton(addButton, "plus", "新建话术（⌘N）", #selector(addPhraseAction))
        configureSymbolButton(editButton, "square.and.pencil", "编辑话术（⌘E）", #selector(editPhraseAction))
        configureSymbolButton(deleteButton, "trash", "删除话术", #selector(deletePhraseAction))
        configureSymbolButton(folderButton, "folder", "打开话术库目录", #selector(openFolderAction))
        configureSymbolButton(pinButton, "pin", "窗口置顶", #selector(togglePinAction))
        configureSymbolButton(closeButton, "xmark.circle.fill", "隐藏窗口（Esc）", #selector(closeAction))

        content.addSubview(searchField)
        content.addSubview(closeButton)
        content.addSubview(scrollView)
        content.addSubview(bottomBar)

        bottomBar.onLayout = nil
        bottomBar.addSubview(libraryPopup)
        bottomBar.addSubview(statusLabel)
        bottomBar.addSubview(addButton)
        bottomBar.addSubview(editButton)
        bottomBar.addSubview(deleteButton)
        bottomBar.addSubview(folderButton)
        bottomBar.addSubview(pinButton)
    }

    private func configureSymbolButton(_ button: NSButton, _ symbol: String,
                                      _ tip: String, _ action: Selector) {
        button.isBordered = false
        button.image = NSImage(systemSymbolName: symbol, accessibilityDescription: tip)
        button.imagePosition = .imageOnly
        button.contentTintColor = .secondaryLabelColor
        button.toolTip = tip
        button.target = self
        button.action = action
    }

    private func layoutContent() {
        guard let content = window?.contentView else { return }
        let w = content.bounds.width
        let h = content.bounds.height
        let pad: CGFloat = 12

        let topY: CGFloat = 10
        let searchHeight: CGFloat = 30
        closeButton.frame = NSRect(x: w - pad - 16, y: topY + 7, width: 16, height: 16)
        searchField.frame = NSRect(x: pad, y: topY, width: w - pad * 2 - 24, height: searchHeight)

        let barHeight: CGFloat = 34
        bottomBar.frame = NSRect(x: 0, y: h - barHeight, width: w, height: barHeight)

        let listTop = topY + searchHeight + 8
        scrollView.frame = NSRect(x: pad - 2, y: listTop,
                                  width: w - (pad - 2) * 2,
                                  height: max(60, h - barHeight - listTop - 2))

        layoutBottomBar(width: w, height: barHeight, pad: pad)
    }

    private func layoutBottomBar(width: CGFloat, height: CGFloat, pad: CGFloat) {
        let btn: CGFloat = 24
        let by = (height - btn) / 2

        var rx = width - pad - btn
        for button in [pinButton, folderButton, deleteButton, editButton, addButton] {
            button.frame = NSRect(x: rx, y: by, width: btn, height: btn)
            rx -= btn + 4
        }

        let popupWidth: CGFloat = min(150, max(90, rx - pad - 60))
        libraryPopup.frame = NSRect(x: pad, y: (height - 22) / 2, width: popupWidth, height: 22)
        statusLabel.frame = NSRect(x: pad + popupWidth + 8, y: (height - 14) / 2,
                                   width: max(40, rx - pad - popupWidth - 16), height: 14)
    }

    // MARK: - 显示 / 隐藏

    func showPanel() {
        store.reload(selecting: config.currentLibrary)
        config.currentLibrary = store.currentLibrary
        config.save()

        rebuildLibraryPopup()
        searchField.stringValue = ""
        rows = store.filtered("")
        tableView.reloadData()
        selectFirstRow()
        updateStatus()
        updatePinButton()

        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
        window?.makeFirstResponder(searchField)
    }

    func hidePanel() {
        window?.orderOut(nil)
    }

    func togglePanel() {
        if window?.isVisible == true {
            hidePanel()
        } else {
            showPanel()
        }
    }

    @objc private func closeAction() {
        hidePanel()
    }

    // MARK: - 状态

    private func rebuildLibraryPopup() {
        libraryPopup.removeAllItems()
        libraryPopup.addItem(withTitle: LibraryStore.collectionName)
        for path in store.files {
            libraryPopup.addItem(withTitle: LibraryStore.displayName(path))
        }
        if store.isCollection {
            libraryPopup.selectItem(at: 0)
        } else if let index = store.files.firstIndex(of: store.currentLibrary) {
            libraryPopup.selectItem(at: index + 1)
        }

        libraryPopup.menu?.addItem(NSMenuItem.separator())
        let createItem = NSMenuItem(title: "新建话术库…", action: #selector(createLibraryAction), keyEquivalent: "")
        createItem.target = self
        libraryPopup.menu?.addItem(createItem)
    }

    private func updateStatus() {
        statusLabel.stringValue = "\(rows.count)/\(store.items.count) 条 · \(store.currentTitle)"
        let collection = store.isCollection
        addButton.isEnabled = !collection
        editButton.isEnabled = !collection
        deleteButton.isEnabled = !collection
        addButton.alphaValue = collection ? 0.35 : 1
        editButton.alphaValue = collection ? 0.35 : 1
        deleteButton.alphaValue = collection ? 0.35 : 1
    }

    private func updatePinButton() {
        let onTop = (window?.level ?? .normal) != .normal
        pinButton.image = NSImage(systemSymbolName: onTop ? "pin.fill" : "pin",
                                  accessibilityDescription: "置顶")
        pinButton.contentTintColor = onTop ? .controlAccentColor : .secondaryLabelColor
    }

    private func selectFirstRow() {
        guard !rows.isEmpty else { return }
        isReloading = true
        tableView.selectRowIndexes(IndexSet(integer: 0), byExtendingSelection: false)
        isReloading = false
        tableView.scrollRowToVisible(0)
    }

    private func showAlert(_ message: String, info: String = "") {
        let alert = NSAlert()
        alert.messageText = message
        alert.informativeText = info
        alert.addButton(withTitle: "好")
        NSApp.activate(ignoringOtherApps: true)
        alert.runModal()
    }

    // MARK: - 键盘

    private func installKeyMonitor() {
        keyMonitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [weak self] event in
            guard let self = self,
                  let window = self.window,
                  window.isVisible,
                  window.isKeyWindow else {
                return event
            }
            return self.handle(event)
        }
    }

    private func handle(_ event: NSEvent) -> NSEvent? {
        let flags = event.modifierFlags.intersection(.deviceIndependentFlagsMask)
        let command = flags.contains(.command)

        switch event.keyCode {
        case 53:
            hidePanel()
            return nil
        case 36, 76:
            if command { return event }
            copySelected()
            return nil
        case 125:
            moveSelection(1)
            return nil
        case 126:
            moveSelection(-1)
            return nil
        case 51:
            if command {
                deleteSelected()
                return nil
            }
            return event
        default:
            break
        }

        if command, let key = event.charactersIgnoringModifiers?.lowercased() {
            switch key {
            case "n":
                addPhrase()
                return nil
            case "e":
                editSelected()
                return nil
            case "w":
                hidePanel()
                return nil
            case "d":
                toggleFavoriteOfSelection()
                return nil
            default:
                break
            }
        }
        return event
    }

    private func moveSelection(_ delta: Int) {
        guard !rows.isEmpty else { return }
        let current = tableView.selectedRow
        let next = min(max(0, current < 0 ? 0 : current + delta), rows.count - 1)
        tableView.selectRowIndexes(IndexSet(integer: next), byExtendingSelection: false)
        tableView.scrollRowToVisible(next)
    }

    // MARK: - 动作

    @objc private func searchCommitted() {
        copySelected()
    }

    func controlTextDidChange(_ obj: Notification) {
        rows = store.filtered(searchField.stringValue)
        tableView.reloadData()
        selectFirstRow()
        updateStatus()
    }

    @objc private func rowSingleClicked() {
        let row = tableView.clickedRow
        guard row >= 0, row < rows.count else { return }
        isReloading = true
        tableView.selectRowIndexes(IndexSet(integer: row), byExtendingSelection: false)
        isReloading = false
        copy(rows[row])
    }

    @objc private func rowDoubleClicked() {
        editSelected()
    }

    private func copySelected() {
        let row = tableView.selectedRow
        guard row >= 0, row < rows.count else {
            if !rows.isEmpty { copy(rows[0]) }
            return
        }
        copy(rows[row])
    }

    private func copy(_ item: PhraseItem) {
        let text = item.answer.isEmpty ? item.question : item.answer
        if !text.isEmpty {
            let pasteboard = NSPasteboard.general
            pasteboard.clearContents()
            pasteboard.setString(text, forType: .string)
        }
        hidePanel()
    }

    @objc private func addPhraseAction() {
        addPhrase()
    }

    @objc private func editPhraseAction() {
        editSelected()
    }

    @objc private func deletePhraseAction() {
        deleteSelected()
    }

    @objc private func openFolderAction() {
        NSWorkspace.shared.open(AppPaths.libraries)
    }

    @objc private func togglePinAction() {
        let onTop = (window?.level ?? .normal) == .normal
        window?.level = onTop ? .floating : .normal
        config.alwaysOnTop = onTop
        config.save()
        updatePinButton()
        (NSApp.delegate as? AppDelegate)?.refreshMenuStates()
    }

    @objc private func libraryChanged() {
        let index = libraryPopup.indexOfSelectedItem
        if index <= 0 {
            store.selectCollection()
        } else if index - 1 < store.files.count {
            store.select(library: store.files[index - 1])
        }
        config.currentLibrary = store.currentLibrary
        config.save()
        rows = store.filtered(searchField.stringValue)
        tableView.reloadData()
        selectFirstRow()
        updateStatus()
        (NSApp.delegate as? AppDelegate)?.refreshMenuStates()
    }

    @objc private func createLibraryAction() {
        let alert = NSAlert()
        alert.messageText = "新建话术库"
        alert.informativeText = "输入库名称，会创建对应的 .fkb 文件。"
        alert.addButton(withTitle: "创建")
        alert.addButton(withTitle: "取消")
        let field = NSTextField(frame: NSRect(x: 0, y: 0, width: 240, height: 24))
        field.placeholderString = "例如：售后话术"
        alert.accessoryView = field
        NSApp.activate(ignoringOtherApps: true)
        guard alert.runModal() == .alertFirstButtonReturn else { return }
        guard let path = store.createLibrary(named: field.stringValue) else {
            showAlert("创建失败", info: "名称可能为空或已存在同名库。")
            return
        }
        store.reload(selecting: path)
        config.currentLibrary = store.currentLibrary
        config.save()
        rebuildLibraryPopup()
        rows = store.filtered(searchField.stringValue)
        tableView.reloadData()
        selectFirstRow()
        updateStatus()
        (NSApp.delegate as? AppDelegate)?.refreshMenuStates()
    }

    // MARK: - 增删改

    private func addPhrase() {
        guard !store.isCollection else {
            showAlert("合集模式下不能新增话术", info: "请先在底部切换到一个具体的话术库。")
            return
        }
        let item = PhraseItem(libraryPath: store.currentLibrary)
        presentEditor(item: item, isNew: true)
    }

    private func editSelected() {
        guard !store.isCollection else {
            showAlert("合集模式下不能编辑话术", info: "请先在底部切换到一个具体的话术库。")
            return
        }
        let row = tableView.selectedRow
        guard row >= 0, row < rows.count else { return }
        presentEditor(item: rows[row], isNew: false)
    }

    private func deleteSelected() {
        guard !store.isCollection else {
            showAlert("合集模式下不能删除话术", info: "请先在底部切换到一个具体的话术库。")
            return
        }
        let row = tableView.selectedRow
        guard row >= 0, row < rows.count else { return }
        let item = rows[row]

        let alert = NSAlert()
        alert.alertStyle = .warning
        alert.messageText = "删除这条话术？"
        alert.informativeText = PhraseItem.shorten(item.question.isEmpty ? item.oneLineAnswer : item.oneLineQuestion, 80)
        alert.addButton(withTitle: "删除")
        alert.addButton(withTitle: "取消")
        NSApp.activate(ignoringOtherApps: true)
        guard alert.runModal() == .alertFirstButtonReturn else { return }

        if !store.remove(item) {
            showAlert("保存失败", info: "话术库写入失败，请检查目录权限。")
        }
        rows = store.filtered(searchField.stringValue)
        tableView.reloadData()
        selectFirstRow()
        updateStatus()
    }

    private func toggleFavoriteOfSelection() {
        let row = tableView.selectedRow
        guard row >= 0, row < rows.count else { return }
        toggleFavorite(rows[row])
    }

    private func toggleFavorite(_ item: PhraseItem) {
        item.favorite.toggle()
        if !store.persist(item) {
            item.favorite.toggle()
            showAlert("保存失败", info: "话术库写入失败，请检查目录权限。")
            return
        }
        let keep = tableView.selectedRow
        rows = store.filtered(searchField.stringValue)
        tableView.reloadData()
        if keep >= 0 && keep < rows.count {
            isReloading = true
            tableView.selectRowIndexes(IndexSet(integer: keep), byExtendingSelection: false)
            isReloading = false
        }
        updateStatus()
    }

    private func presentEditor(item: PhraseItem, isNew: Bool) {
        editController?.window?.close()
        let controller = EditWindowController(item: item, isNew: isNew)
        controller.onSaved = { [weak self] in
            guard let self = self else { return }
            self.rows = self.store.filtered(self.searchField.stringValue)
            self.tableView.reloadData()
            self.updateStatus()
        }
        editController = controller
        controller.showWindow(nil)
        NSApp.activate(ignoringOtherApps: true)
        controller.window?.makeKeyAndOrderFront(nil)
    }

    // MARK: - 表格

    func numberOfRows(in tableView: NSTableView) -> Int {
        rows.count
    }

    func tableView(_ tableView: NSTableView, viewFor tableColumn: NSTableColumn?, row: Int) -> NSView? {
        guard row < rows.count else { return nil }
        let view: PhraseRowView
        if let reused = tableView.makeView(withIdentifier: PhraseRowView.reuseID, owner: self) as? PhraseRowView {
            view = reused
        } else {
            view = PhraseRowView(frame: NSRect(x: 0, y: 0, width: tableView.bounds.width, height: MainWindowController.rowHeight))
            view.identifier = PhraseRowView.reuseID
        }
        let item = rows[row]
        view.configure(item: item,
                       selected: tableView.selectedRow == row,
                       dark: isDarkAppearance(tableView))
        view.onToggleFavorite = { [weak self] target in
            self?.toggleFavorite(target)
        }
        return view
    }

    func tableViewSelectionDidChange(_ notification: Notification) {
        guard !isReloading else { return }
        tableView.reloadData()
    }

    // MARK: - 窗口位置尺寸

    private func restoreFrame() {
        guard let window = window else { return }
        var frame = NSRect(x: 0, y: 0,
                           width: max(360, config.windowWidth),
                           height: max(320, config.windowHeight))
        if config.hasWindowFrame {
            frame.origin = NSPoint(x: config.windowX, y: config.windowY)
        } else if let screen = NSScreen.main {
            let visible = screen.visibleFrame
            frame.origin = NSPoint(x: visible.midX - frame.width / 2,
                                   y: visible.maxY - frame.height - 100)
        }
        window.setFrame(frame, display: false)
    }

    private func scheduleFrameSave() {
        frameSaveWork?.cancel()
        let work = DispatchWorkItem { [weak self] in
            self?.saveFrame()
        }
        frameSaveWork = work
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.4, execute: work)
    }

    private func saveFrame() {
        guard let frame = window?.frame else { return }
        config.windowX = Double(frame.origin.x)
        config.windowY = Double(frame.origin.y)
        config.windowWidth = Double(frame.width)
        config.windowHeight = Double(frame.height)
        config.hasWindowFrame = true
        config.save()
    }

    func windowDidMove(_ notification: Notification) {
        scheduleFrameSave()
    }

    func windowDidResize(_ notification: Notification) {
        scheduleFrameSave()
    }

    // MARK: - 外部入口

    var isAlwaysOnTop: Bool {
        (window?.level ?? .normal) != .normal
    }

    func setAlwaysOnTop(_ on: Bool) {
        window?.level = on ? .floating : .normal
        config.alwaysOnTop = on
        config.save()
        updatePinButton()
    }

    func switchLibrary(_ path: String) {
        if path == LibraryStore.collectionName {
            store.selectCollection()
        } else {
            store.select(library: path)
        }
        config.currentLibrary = store.currentLibrary
        config.save()
        rebuildLibraryPopup()
        rows = store.filtered(searchField.stringValue)
        tableView.reloadData()
        selectFirstRow()
        updateStatus()
    }
}