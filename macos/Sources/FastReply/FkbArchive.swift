import Foundation
import AppKit

enum FkbError: LocalizedError {
    case toolFailed(tool: String, code: Int32, message: String)
    case packFailed(String)

    var errorDescription: String? {
        switch self {
        case let .toolFailed(tool, code, message):
            return "\(tool) 执行失败（退出码 \(code)）：\(message)"
        case let .packFailed(message):
            return "打包失败：\(message)"
        }
    }
}

/// .fkb 容器读写（ZIP：book.xml + Images/*.png）与旧 .xml 库兼容。
/// macOS 无内置 ZIP 写能力，统一调用系统 /usr/bin/unzip 与 /usr/bin/zip -X，
/// -X 抑制扩展属性，配合目录清理保证容器内无 __MACOSX / .DS_Store。
enum FkbArchive {

    static func isFkb(_ url: URL) -> Bool {
        url.pathExtension.lowercased() == kFkbExt
    }

    // MARK: - 读取

    /// 读取话术库（.fkb 或旧 .xml），失败时退回按行纯文本解析
    static func readLibrary(_ url: URL) -> [PhraseItem] {
        var data: Data?
        if isFkb(url) {
            data = entryData(url, name: kBookEntry)
        } else {
            data = try? Data(contentsOf: url)
        }

        guard var payload = data else {
            return fallbackLines(url)
        }

        if payload.starts(with: [0xEF, 0xBB, 0xBF]) {
            payload = Data(payload.dropFirst(3))
        }

        let parser = BookParser(libraryPath: url.path)
        let xml = XMLParser(data: payload)
        xml.shouldProcessNamespaces = false
        xml.shouldReportNamespacePrefixes = false
        xml.delegate = parser

        if xml.parse() {
            return parser.items
        }
        return fallbackLines(url)
    }

    /// 兜底：无法解析 XML 时按行读取纯文本，每行作为一条话术
    private static func fallbackLines(_ url: URL) -> [PhraseItem] {
        guard let raw = try? String(contentsOf: url, encoding: .utf8) else { return [] }
        var out: [PhraseItem] = []
        for line in raw.split(separator: "\n", omittingEmptySubsequences: true) {
            let text = line.trimmingCharacters(in: .whitespacesAndNewlines)
            if text.isEmpty { continue }
            out.append(PhraseItem(question: "", answer: text, libraryPath: url.path))
        }
        return out
    }

    /// 读取容器内单个条目（unzip -p 输出到标准输出）
    static func entryData(_ archive: URL, name: String) -> Data? {
        guard let result = try? Shell.run("/usr/bin/unzip", ["-p", archive.path, name]),
              result.status == 0, !result.stdout.isEmpty else { return nil }
        return result.stdout
    }

    // MARK: - 写入

    static func writeLibrary(to url: URL, items: [PhraseItem], pending: [String: Data] = [:]) throws {
        let bookData = buildBookXML(items)
        if isFkb(url) {
            try writeFkb(url, bookData: bookData, items: items, pending: pending)
        } else {
            let tmp = url.deletingLastPathComponent()
                .appendingPathComponent(".\(url.lastPathComponent).tmp-\(shortToken())")
            try bookData.write(to: tmp)
            try replace(url, with: tmp)
        }
    }

    private static func writeFkb(_ url: URL, bookData: Data,
                                items: [PhraseItem], pending: [String: Data]) throws {
        let fm = FileManager.default
        let work = fm.temporaryDirectory.appendingPathComponent("FastReply-\(UUID().uuidString)", isDirectory: true)
        try fm.createDirectory(at: work, withIntermediateDirectories: true)
        defer { try? fm.removeItem(at: work) }

        if fm.fileExists(atPath: url.path) {
            _ = try? Shell.run("/usr/bin/unzip", ["-o", "-q", url.path, "-d", work.path])
        }

        // 仅保留仍被引用的图片，其余条目（含 __MACOSX、.DS_Store）全部清掉
        let keep = Set(items.flatMap { $0.images })
        let imagesDir = work.appendingPathComponent(kImagesDir, isDirectory: true)
        try? fm.createDirectory(at: imagesDir, withIntermediateDirectories: true)

        if let entries = try? fm.contentsOfDirectory(atPath: work.path) {
            for name in entries where name != kImagesDir {
                try? fm.removeItem(at: work.appendingPathComponent(name))
            }
        }
        if let images = try? fm.contentsOfDirectory(atPath: imagesDir.path) {
            for name in images where !keep.contains("\(kImagesDir)/\(name)") {
                try? fm.removeItem(at: imagesDir.appendingPathComponent(name))
            }
        }

        for (name, data) in pending where !name.isEmpty {
            let dest = work.appendingPathComponent(name)
            try? fm.createDirectory(at: dest.deletingLastPathComponent(), withIntermediateDirectories: true)
            try? data.write(to: dest)
        }

        try bookData.write(to: work.appendingPathComponent(kBookEntry))

        let tmp = url.deletingLastPathComponent()
            .appendingPathComponent(".\(url.lastPathComponent).tmp-\(shortToken())")
        try pack(dir: work, to: tmp)

        let built = fm.fileExists(atPath: tmp.path)
        let size = ((try? fm.attributesOfItem(atPath: tmp.path))?[.size] as? NSNumber)?.intValue ?? 0
        if !built || size == 0 {
            try? fm.removeItem(at: tmp)
            throw FkbError.packFailed("压缩包未生成")
        }

        try replace(url, with: tmp)
    }

    private static func pack(dir: URL, to destination: URL) throws {
        let fm = FileManager.default
        try? fm.removeItem(at: destination)

        var args = ["-X", "-q", "-r", destination.path, kBookEntry]
        let imagesDir = dir.appendingPathComponent(kImagesDir, isDirectory: true)
        if let names = try? fm.contentsOfDirectory(atPath: imagesDir.path), !names.isEmpty {
            args.append(kImagesDir)
        }

        let result = try Shell.run("/usr/bin/zip", args, cwd: dir)
        if result.status != 0 {
            throw FkbError.toolFailed(tool: "zip", code: result.status, message: result.stderr)
        }
    }

    private static func replace(_ destination: URL, with tmp: URL) throws {
        let fm = FileManager.default
        if fm.fileExists(atPath: destination.path) {
            _ = try? fm.removeItem(at: destination)
        }
        try fm.moveItem(at: tmp, to: destination)
    }

    private static func shortToken() -> String {
        String(UUID().uuidString.prefix(8))
    }

    // MARK: - book.xml

    /// 生成 book.xml（UTF-8 无 BOM，缩进 2 空格，Answer 用 CDATA）
    static func buildBookXML(_ items: [PhraseItem]) -> Data {
        var xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n"
        xml += "<PhraseBook Version=\"3\">\n"
        xml += "  <Phrases>\n"

        for item in items {
            xml += "    <Item"
            if !item.category.isEmpty {
                xml += " Category=\"\(escapeAttribute(item.category))\""
            }
            if item.favorite {
                xml += " Favorite=\"true\""
            }
            xml += ">\n"
            xml += "      <Question>\(escapeText(item.question))</Question>\n"
            xml += "      <Answer>\(cdata(item.answer))</Answer>\n"
            if !item.images.isEmpty {
                xml += "      <Images>\n"
                for name in item.images where !name.isEmpty {
                    xml += "        <Image Name=\"\(escapeAttribute(name))\" />\n"
                }
                xml += "      </Images>\n"
            }
            xml += "    </Item>\n"
        }

        xml += "  </Phrases>\n"
        xml += "</PhraseBook>\n"
        return Data(xml.utf8)
    }

    private static func escapeText(_ s: String) -> String {
        s.replacingOccurrences(of: "&", with: "&amp;")
            .replacingOccurrences(of: "<", with: "&lt;")
            .replacingOccurrences(of: ">", with: "&gt;")
    }

    private static func escapeAttribute(_ s: String) -> String {
        escapeText(s)
            .replacingOccurrences(of: "\"", with: "&quot;")
            .replacingOccurrences(of: "'", with: "&apos;")
    }

    /// CDATA 包裹；内容含 "]]>" 时退回实体转义，避免提前闭合
    private static func cdata(_ s: String) -> String {
        if s.contains("]]>") { return escapeText(s) }
        return "<![CDATA[\(s)]]>"
    }

    // MARK: - 图片

    private static let imageCache = NSCache<NSString, NSData>()
    private static let thumbCache = NSCache<NSString, NSImage>()

    static func newImageName() -> String {
        let raw = UUID().uuidString.replacingOccurrences(of: "-", with: "").lowercased()
        return "\(kImagesDir)/img_\(raw.prefix(14)).png"
    }

    /// 读取库内图片原始字节（.xml 旧库无图片容器，返回 nil）
    static func imageData(library: String, name: String) -> Data? {
        guard !library.isEmpty, !name.isEmpty else { return nil }
        let key = "\(library)|\(name)" as NSString
        if let hit = imageCache.object(forKey: key) { return hit as Data }

        let url = URL(fileURLWithPath: library)
        guard isFkb(url), FileManager.default.fileExists(atPath: library) else { return nil }
        guard let data = entryData(url, name: name) else { return nil }

        imageCache.setObject(data as NSData, forKey: key)
        return data
    }

    /// 卡片缩略图（按边长缓存，绘制时反复取用只解码一次）
    static func thumbnail(library: String, name: String, maxSide: CGFloat) -> NSImage? {
        guard !name.isEmpty else { return nil }
        let key = "\(library)|\(name)|\(Int(maxSide))" as NSString
        if let hit = thumbCache.object(forKey: key) { return hit }

        guard let raw = imageData(library: library, name: name),
              let rep = NSBitmapImageRep(data : raw) else { return nil }
        let image = NSImage(size: rep.size)
        image.addRepresentation(rep)
        let thumb = downscale(image, maxSide: maxSide)
        thumbCache.setObject(thumb, forKey: key)
        return thumb
    }

    static func clearImageCaches(forLibrary library: String) {
        // NSCache 不支持前缀删除，直接整体失效（库数量少、代价可接受）
        _ = library
        imageCache.removeAllObjects()
        thumbCache.removeAllObjects()
    }

    static func downscale(_ image: NSImage, maxSide: CGFloat) -> NSImage {
        let size = image.size
        guard size.width > 0, size.height > 0 else { return image }

        let scale = min(maxSide / size.width, maxSide / size.height, 1.0)
        let width = max(1, Int((size.width * scale).rounded()))
        let height = max(1, Int((size.height * scale).rounded()))

        guard let rep = NSBitmapImageRep(bitmapDataPlanes: nil,
                                         pixelsWide: width, pixelsHigh: height,
                                         bitsPerSample: 8, samplesPerPixel: 4,
                                         hasAlpha: true, isPlanar: false,
                                         colorSpaceName: .deviceRGB,
                                         bytesPerRow: 0, bitsPerPixel: 0) else {
            return image
        }
        rep.size = NSSize(width: width, height: height)

        NSGraphicsContext.saveGraphicsState()
        if let context = NSGraphicsContext(bitmapImageRep: rep) {
            NSGraphicsContext.current = context
            context.imageInterpolation = .high
        }
        image.draw(in: NSRect(x: 0, y: 0, width: width, height: height),
                   from: .zero, operation: .copy, fraction: 1.0)
        NSGraphicsContext.restoreGraphicsState()

        let out = NSImage(size: NSSize(width: width, height: height))
        out.addRepresentation(rep)
        return out
    }

    /// 任意图片字节统一转 PNG；长边超过 maxEdge 等比缩小
    static func pngData(from data: Data, maxEdge: CGFloat = 2400) -> Data? {
        guard let image = NSImage(data: data) else { return nil }
        return pngData(from: image, maxEdge: maxEdge)
    }

    static func pngData(from image: NSImage, maxEdge: CGFloat = 2400) -> Data? {
        var pixelWidth = image.size.width
        var pixelHeight = image.size.height
        if let rep = image.representations.first, rep.pixelsWide > 0, rep.pixelsHigh > 0 {
            pixelWidth = CGFloat(rep.pixelsWide)
            pixelHeight = CGFloat(rep.pixelsHigh)
        }
        guard pixelWidth > 0, pixelHeight > 0 else { return nil }

        let maxSide = max(pixelWidth, pixelHeight)
        let scale = maxSide > maxEdge ? maxEdge / maxSide : 1.0
        let width = max(1, Int((pixelWidth * scale).rounded()))
        let height = max(1, Int((pixelHeight * scale).rounded()))

        guard let rep = NSBitmapImageRep(bitmapDataPlanes: nil,
                                         pixelsWide: width, pixelsHigh: height,
                                         bitsPerSample: 8, samplesPerPixel: 4,
                                         hasAlpha: true, isPlanar: false,
                                         colorSpaceName: .deviceRGB,
                                         bytesPerRow: 0, bitsPerPixel: 0) else {
            return nil
        }
        rep.size = NSSize(width: width, height: height)

        NSGraphicsContext.saveGraphicsState()
        if let context = NSGraphicsContext(bitmapImageRep: rep) {
            NSGraphicsContext.current = context
            context.imageInterpolation = .high
        }
        image.draw(in: NSRect(x: 0, y: 0, width: width, height: height),
                   from: .zero, operation: .copy, fraction: 1.0)
        NSGraphicsContext.restoreGraphicsState()

        return rep.representation(using: .png, properties: [:])
    }
}

// MARK: - book.xml 解析

/// 兼容解析：标准 <Item>、旧 <Phrase>、无 Images 节点、CDATA 或转义文本
private final class BookParser: NSObject, XMLParserDelegate {
    private(set) var items: [PhraseItem] = []
    private let libraryPath: String

    private var current: PhraseItem?
    private var buffer = ""
    private var inQuestion = false
    private var inAnswer = false
    private var inImages = false
    private var inLegacyPhrase = false

    init(libraryPath: String) {
        self.libraryPath = libraryPath
    }

    private func boolValue(_ raw: String?) -> Bool {
        guard let value = raw?.trimmingCharacters(in: .whitespacesAndNewlines).lowercased() else { return false }
        return value == "true" || value == "1"
    }

    func parser(_ parser: XMLParser, didStartElement elementName: String,
                namespaceURI: String?, qualifiedName qName: String?,
                attributes attributeDict: [String: String] = [:]) {
        switch elementName {
        case "Item":
            let item = PhraseItem(libraryPath: libraryPath)
            item.category = attributeDict["Category"] ?? ""
            item.favorite = boolValue(attributeDict["Favorite"])
            current = item
            buffer = ""

        case "Phrase":
            let item = PhraseItem(libraryPath: libraryPath)
            item.category = attributeDict["Category"] ?? ""
            item.favorite = boolValue(attributeDict["Favorite"])
            current = item
            inLegacyPhrase = true
            buffer = ""

        case "Question":
            inQuestion = true
            buffer = ""

        case "Answer":
            inAnswer = true
            buffer = ""

        case "Images":
            inImages = true

        case "Image":
            if inImages, let name = attributeDict["Name"], !name.isEmpty,
               let item = current, !item.images.contains(name) {
                item.images.append(name)
            }

        default:
            break
        }
    }

    func parser(_ parser: XMLParser, foundCharacters string: String) {
        if inQuestion || inAnswer || inLegacyPhrase {
            buffer += string
        }
    }

    func parser(_ parser: XMLParser, foundCDATA CDATABlock: Data) {
        if inQuestion || inAnswer || inLegacyPhrase {
            let cdataText = String(data: CDATABlock, encoding: .utf8) ?? ""
            buffer.append(cdataText)
        }
    }

    func parser(_ parser: XMLParser, didEndElement elementName: String,
                namespaceURI: String?, qualifiedName qName: String?) {
        switch elementName {
        case "Question":
            current?.question = buffer.trimmingCharacters(in: .whitespacesAndNewlines)
            inQuestion = false
            buffer = ""

        case "Answer":
            current?.answer = buffer.trimmingCharacters(in: .newlines)
            inAnswer = false
            buffer = ""

        case "Images":
            inImages = false

        case "Phrase":
            if let item = current {
                let text = buffer.trimmingCharacters(in: .whitespacesAndNewlines)
                if item.answer.isEmpty { item.answer = text }
                appendIfUsable(item)
            }
            current = nil
            inLegacyPhrase = false
            buffer = ""

        case "Item":
            if let item = current {
                appendIfUsable(item)
            }
            current = nil
            buffer = ""

        default:
            break
        }
    }

    private func appendIfUsable(_ item: PhraseItem) {
        if item.question.isEmpty && item.answer.isEmpty { return }
        items.append(item)
    }
}