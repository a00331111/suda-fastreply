import AppKit
import UniformTypeIdentifiers

/// 单张图片缩略图（带移除按钮）
final class ThumbItemView: NSView {
    private let imageView = NSImageView()
    private let removeButton = NSButton()
    var onRemove: (() -> Void)?

    override var isFlipped: Bool { true }

    override init(frame frameRect: NSRect) {
        super.init(frame: frameRect)
        wantsLayer = true
        layer?.cornerRadius = 8
        layer?.borderWidth = 1
        layer?.borderColor = NSColor.separatorColor.withAlphaComponent(0.7).cgColor

        imageView.imageScaling = .scaleProportionallyUpOrDown
        imageView.wantsLayer = true
        imageView.layer?.cornerRadius = 8
        imageView.layer?.masksToBounds = true
        addSubview(imageView)

        removeButton.isBordered = false
        removeButton.image = NSImage(systemSymbolName: "xmark.circle.fill", accessibilityDescription: "移除图片")
        removeButton.imagePosition = .imageOnly
        removeButton.contentTintColor = .secondaryLabelColor
        removeButton.target = self
        removeButton.action = #selector(removeClicked)
        addSubview(removeButton)
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) 未实现")
    }

    func setImage(_ image: NSImage?) {
        imageView.image = image
    }

    @objc private func removeClicked() {
        onRemove?()
    }

    override func layout() {
        super.layout()
        imageView.frame = NSRect(x: 3, y: 3, width: bounds.width - 6, height: bounds.height - 6)
        removeButton.frame = NSRect(x: bounds.width - 18, y: -3, width: 18, height: 18)
    }
}

/// 新增 / 编辑话术窗口
final class EditWindowController: NSWindowController, NSWindowDelegate {

    var onSaved: (() -> Void)?

    private let item: PhraseItem
    private let isNew: Bool
    private var pending: [String: Data] = [:]
    private var imageNames: [String] = []

    private let questionField = NSTextField()
    private let categoryField = NSTextField()
    private let favoriteCheck = NSButton()
    private let answerText = NSTextView()
    private let answerScroll = NSScrollView()
    private let thumbsScroll = NSScrollView()
    private let thumbStrip = PanelContentView()
    private let addImageButton = NSButton()
    private let pasteImageButton = NSButton()
    private let saveButton = NSButton()
    private let cancelButton = NSButton()
    private let statusLabel = NSTextField(labelWithString: "")
    private let libraryLabel = NSTextField(labelWithString: "")

    init(item: PhraseItem, isNew: Bool) {
        self.item = item
        self.isNew = isNew
        self.imageNames = item.images

        let rect = NSRect(x: 0, y: 0, width: 560, height: 560)
        let window = NSWindow(contentRect: rect,
                              styleMask: [.titled, .closable],
                              backing: .buffered, defer: false)
        window.title = isNew ? "新建话术" : "编辑话术"
        super.init(window: window)
        window.delegate = self
        buildUI(window)
        loadFields()
        window.center()
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) 未实现")
    }

    // MARK: - UI

    private func buildUI(_ window: NSWindow) {
        let root = PanelContentView(frame: NSRect(x: 0, y: 0, width: 560, height: 560))
        window.contentView = root

        func label(_ text: String) -> NSTextField {
            let field = NSTextField(labelWithString: text)
            field.font = .systemFont(ofSize: 11.5, weight: .medium)
            field.textColor = .secondaryLabelColor
            return field
        }

        root.addSubview(label("问题"))
        questionField.frame = NSRect(x: 20, y: 34, width: 520, height: 24)
        questionField.font = .systemFont(ofSize: 13)
        questionField.placeholderString = "一句话概括这条话术"
        root.addSubview(questionField)

        root.addSubview(label("分类"))
        categoryField.frame = NSRect(x: 20, y: 86, width: 260, height: 24)
        categoryField.font = .systemFont(ofSize: 13)
        categoryField.placeholderString = "可留空"
        root.addSubview(categoryField)

        favoriteCheck.setButtonType(.switch)
        favoriteCheck.title = "收藏"
        favoriteCheck.frame = NSRect(x: 300, y: 88, width: 90, height: 20)
        favoriteCheck.font = .systemFont(ofSize: 12.5)
        root.addSubview(favoriteCheck)

        libraryLabel.font = .systemFont(ofSize: 10.5)
        libraryLabel.textColor = .tertiaryLabelColor
        libraryLabel.frame = NSRect(x: 400, y: 90, width: 140, height: 16)
        libraryLabel.alignment = .right
        root.addSubview(libraryLabel)

        root.addSubview(label("答案"))
        answerScroll.frame = NSRect(x: 20, y: 140, width: 520, height: 236)
        answerScroll.hasVerticalScroller = true
        answerScroll.borderType = .bezelBorder
        answerScroll.autohidesScrollers = true

        answerText.isRichText = false
        answerText.font = .systemFont(ofSize: 13)
        answerText.isAutomaticQuoteSubstitutionEnabled = false
        answerText.isAutomaticDashSubstitutionEnabled = false
        answerText.isAutomaticSpellingCorrectionEnabled = false
        answerText.textContainerInset = NSSize(width: 6, height: 6)
        answerText.isVerticallyResizable = true
        answerText.isHorizontallyResizable = false
        answerText.autoresizingMask = [.width]
        answerText.minSize = NSSize(width: 0, height: 0)
        answerText.maxSize = NSSize(width: CGFloat.greatestFiniteMagnitude, height: CGFloat.greatestFiniteMagnitude)
        answerText.textContainer?.widthTracksTextView = true
        answerText.textContainer?.containerSize = NSSize(width: 500, height: CGFloat.greatestFiniteMagnitude)
        answerScroll.documentView = answerText
        root.addSubview(answerScroll)

        root.addSubview(label("图片（自动转 PNG，长边≤2400）"))
        thumbsScroll.frame = NSRect(x: 20, y: 408, width: 420, height: 76)
        thumbsScroll.hasHorizontalScroller = true
        thumbsScroll.borderType = .bezelBorder
        thumbsScroll.drawsBackground = false
        thumbStrip.frame = NSRect(x: 0, y: 0, width: 1, height: 76)
        thumbsScroll.documentView = thumbStrip
        root.addSubview(thumbsScroll)

        addImageButton.title = "添加图片…"
        addImageButton.bezelStyle = .rounded
        addImageButton.font = .systemFont(ofSize: 11.5)
        addImageButton.frame = NSRect(x: 448, y: 406, width: 92, height: 26)
        addImageButton.target = self
        addImageButton.action = #selector(addImagesFromFiles)
        root.addSubview(addImageButton)

        pasteImageButton.title = "粘贴图片"
        pasteImageButton.bezelStyle = .rounded
        pasteImageButton.font = .systemFont(ofSize: 11.5)
        pasteImageButton.frame = NSRect(x: 448, y: 436, width: 92, height: 26)
        pasteImageButton.target = self
        pasteImageButton.action = #selector(pasteImage)
        root.addSubview(pasteImageButton)

        statusLabel.font = .systemFont(ofSize: 11)
        statusLabel.textColor = .systemRed
        statusLabel.frame = NSRect(x: 20, y: 492, width: 320, height: 16)
        root.addSubview(statusLabel)

        cancelButton.title = "取消"
        cancelButton.bezelStyle = .rounded
        cancelButton.frame = NSRect(x: 358, y: 486, width: 84, height: 28)
        cancelButton.target = self
        cancelButton.action = #selector(cancelClicked)
        root.addSubview(cancelButton)

        saveButton.title = isNew ? "添加" : "保存"
        saveButton.bezelStyle = .rounded
        saveButton.keyEquivalent = "\r"
        saveButton.frame = NSRect(x: 448, y: 486, width: 92, height: 28)
        saveButton.target = self
        saveButton.action = #selector(saveClicked)
        root.addSubview(saveButton)
    }

    private func loadFields() {
        questionField.stringValue = item.question
        categoryField.stringValue = item.category
        favoriteCheck.state = item.favorite ? .on : .off
        answerText.string = item.answer
        libraryLabel.stringValue = LibraryStore.displayName(item.libraryPath)
        rebuildThumbs()
    }

    private func rebuildThumbs() {
        for subview in thumbStrip.subviews {
            subview.removeFromSuperview()
        }

        let size: CGFloat = 68
        let gap: CGFloat = 8
        var x: CGFloat = 4

        for name in imageNames {
            let thumb = ThumbItemView(frame: NSRect(x: x, y: 4, width: size, height: size))
            if let blob = pending[name] {
                let pic = NSImage(data: blob)
                thumb.setImage(pic)
            } else {
                thumb.setImage(FkbArchive.thumbnail(library: item.libraryPath, name: name, maxSide: 140))
            }
            thumb.onRemove = { [weak self] in
                self?.removeImage(named: name)
            }
            thumbStrip.addSubview(thumb)
            x += size + gap
        }

        thumbStrip.frame = NSRect(x: 0, y: 0, width: max(x, 40), height: 76)
        thumbsScroll.documentView = thumbStrip
    }

    private func removeImage(named name: String) {
        imageNames.removeAll { $0 == name }
        pending.removeValue(forKey: name)
        rebuildThumbs()
    }

    private func appendImage(_ image: NSImage) {
        guard let png = FkbArchive.pngData(from: image) else {
            statusLabel.stringValue = "图片转换失败"
            return
        }
        let name = FkbArchive.newImageName()
        pending[name] = png
        imageNames.append(name)
        statusLabel.stringValue = ""
        rebuildThumbs()
    }

    // MARK: - 图片

    @objc private func addImagesFromFiles() {
        let panel = NSOpenPanel()
        panel.allowsMultipleSelection = true
        panel.canChooseDirectories = false
        panel.canChooseFiles = true
        panel.allowedContentTypes = [.png, .jpeg, .tiff, .gif, .bmp, .heic, .webP]
        panel.message = "选择要加入这条话术的图片"

        guard panel.runModal() == .OK else { return }

        var failed = 0
        for url in panel.urls {
            guard let data = try? Data(contentsOf: url),
                  let image = NSImage(data: data) else {
                failed += 1
                continue
            }
            appendImage(image)
        }
        if failed > 0 {
            statusLabel.stringValue = "\(failed) 张图片读取失败"
        }
    }

    @objc private func pasteImage() {
        guard let image = NSImage(pasteboard: NSPasteboard.general) else {
            statusLabel.stringValue = "剪贴板中没有图片"
            return
        }
        appendImage(image)
    }

    // MARK: - 保存

    @objc private func saveClicked() {
        let question = questionField.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        let answer = answerText.string.trimmingCharacters(in: .whitespacesAndNewlines)

        guard !question.isEmpty || !answer.isEmpty else {
            statusLabel.stringValue = "问题和答案至少填写一项"
            return
        }

        item.question = question
        item.answer = answer
        item.category = categoryField.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        item.favorite = favoriteCheck.state == .on
        item.images = imageNames

        var effective: [String: Data] = [:]
        for (name, data) in pending where imageNames.contains(name) {
            effective[name] = data
        }

        let store = LibraryStore.shared
        let ok: Bool
        if isNew {
            ok = store.append(item, pending: effective)
        } else {
            ok = store.saveLibrary(path: item.libraryPath, pending: effective)
        }

        guard ok else {
            statusLabel.stringValue = "保存失败，请检查话术库目录权限"
            return
        }

        onSaved?()
        window?.close()
    }

    @objc private func cancelClicked() {
        window?.close()
    }

    func windowWillClose(_ notification: Notification) {
        thumbStrip.subviews.forEach { $0.removeFromSuperview() }
    }
}