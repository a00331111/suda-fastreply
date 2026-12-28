import AppKit

/// 单条话术卡片
final class PhraseRowView: NSTableCellView {
    static let reuseID = NSUserInterfaceItemIdentifier("PhraseRow")

    private let questionLabel = NSTextField(labelWithString: "")
    private let answerLabel = NSTextField(wrappingLabelWithString: "")
    private let categoryLabel = NSTextField(labelWithString: "")
    private let thumbView = NSImageView()
    private let imagesBadge = NSTextField(labelWithString: "")
    private let starButton = NSButton()

    var onToggleFavorite: ((PhraseItem) -> Void)?
    private var item: PhraseItem?

    override init(frame frameRect: NSRect) {
        super.init(frame: frameRect)
        setup()
    }

    required init?(coder: NSCoder) {
        super.init(coder: coder)
        setup()
    }

    private func setup() {
        wantsLayer = true
        layer?.cornerRadius = 10
        layer?.masksToBounds = false

        questionLabel.font = .systemFont(ofSize: 13, weight: .semibold)
        questionLabel.lineBreakMode = .byTruncatingTail
        questionLabel.maximumNumberOfLines = 1

        answerLabel.font = .systemFont(ofSize: 11.5)
        answerLabel.textColor = .secondaryLabelColor
        answerLabel.maximumNumberOfLines = 2
        answerLabel.lineBreakMode = .byTruncatingTail

        categoryLabel.font = .systemFont(ofSize: 10)
        categoryLabel.textColor = .tertiaryLabelColor

        imagesBadge.font = .systemFont(ofSize: 9.5)
        imagesBadge.textColor = .tertiaryLabelColor
        imagesBadge.alignment = .center

        thumbView.imageScaling = .scaleProportionallyUpOrDown
        thumbView.wantsLayer = true
        thumbView.layer?.cornerRadius = 6
        thumbView.layer?.masksToBounds = true

        starButton.isBordered = false
        starButton.imagePosition = .imageOnly
        starButton.target = self
        starButton.action = #selector(starClicked)

        addSubview(questionLabel)
        addSubview(answerLabel)
        addSubview(categoryLabel)
        addSubview(thumbView)
        addSubview(imagesBadge)
        addSubview(starButton)
    }

    @objc private func starClicked() {
        guard let item = item else { return }
        onToggleFavorite?(item)
    }

    func configure(item: PhraseItem, selected: Bool, dark: Bool) {
        self.item = item

        questionLabel.stringValue = item.question.isEmpty ? "（无问题）" : item.question
        answerLabel.stringValue = PhraseItem.shorten(item.oneLineAnswer, 140)
        categoryLabel.stringValue = item.category
        categoryLabel.isHidden = item.category.isEmpty

        let symbol = item.favorite ? "star.fill" : "star"
        starButton.image = NSImage(systemSymbolName: symbol, accessibilityDescription: "收藏")
        starButton.contentTintColor = item.favorite ? .systemYellow : .tertiaryLabelColor

        imagesBadge.stringValue = item.images.count > 1 ? "\(item.images.count) 张" : ""

        if let name = item.images.first,
           let thumb = FkbArchive.thumbnail(library: item.libraryPath, name: name, maxSide: 92) {
            thumbView.image = thumb
        } else {
            thumbView.image = nil
        }

        let color = NSColor.cardFill(selected: selected, dark: dark)
        layer?.backgroundColor = (color.usingColorSpace(.sRGB) ?? color).cgColor

        needsLayout = true
    }

    override func layout() {
        super.layout()

        let w = bounds.width
        let h = bounds.height
        let pad: CGFloat = 12

        starButton.frame = NSRect(x: w - pad - 18, y: 9, width: 18, height: 18)

        let hasThumb = !(item?.images.isEmpty ?? true)
        let contentWidth = (hasThumb ? w - 66 : w - 40) - pad

        questionLabel.frame = NSRect(x: pad, y: 10, width: contentWidth, height: 18)
        categoryLabel.frame = NSRect(x: pad, y: 29, width: contentWidth, height: 13)
        answerLabel.frame = NSRect(x: pad, y: 44, width: contentWidth, height: max(18, h - 52))

        if hasThumb {
            thumbView.isHidden = false
            thumbView.frame = NSRect(x: w - 62, y: 13, width: 46, height: 46)
            imagesBadge.isHidden = (item?.images.count ?? 0) < 2
            imagesBadge.frame = NSRect(x: w - 62, y: h - 14, width: 46, height: 12)
        } else {
            thumbView.isHidden = true
            imagesBadge.isHidden = true
        }
    }
}