import Foundation

/// 话术库管理：扫描、加载、合集合并、过滤排序、写回
final class LibraryStore {
    static let shared = LibraryStore()
    static let collectionName = "合集"

    private(set) var files: [String] = []
    private(set) var items: [PhraseItem] = []

    /// 当前库的完整路径；collectionName 表示合集
    private(set) var currentLibrary: String = ""

    var isCollection: Bool { currentLibrary == Self.collectionName }

    var currentTitle: String {
        if isCollection || currentLibrary.isEmpty { return Self.collectionName }
        return URL(fileURLWithPath: currentLibrary).deletingPathExtension().lastPathComponent
    }

    static func displayName(_ path: String) -> String {
        URL(fileURLWithPath: path).deletingPathExtension().lastPathComponent
    }

    // MARK: - 加载

    func reload(selecting target: String? = nil) {
        AppPaths.prepare()
        ensureLibraries()
        files = LibraryStore.scanFiles()

        if let target = target {
            currentLibrary = target
        }
        if currentLibrary != LibraryStore.collectionName {
            if currentLibrary.isEmpty || !files.contains(currentLibrary) {
                currentLibrary = files.first ?? LibraryStore.collectionName
            }
        }
        loadItems()
    }

    func select(library path: String) {
        currentLibrary = path
        loadItems()
    }

    func selectCollection() {
        currentLibrary = LibraryStore.collectionName
        loadItems()
    }

    private func loadItems() {
        var out: [PhraseItem] = []
        let targets = isCollection ? files : [currentLibrary]
        for path in targets where !path.isEmpty {
            let loaded = FkbArchive.readLibrary(URL(fileURLWithPath: path))
            for item in loaded {
                item.libraryPath = path
            }
            out.append(contentsOf: loaded)
        }
        items = out
    }

    static func scanFiles() -> [String] {
        let fm = FileManager.default
        guard let names = try? fm.contentsOfDirectory(atPath: AppPaths.libraries.path) else { return [] }
        var out: [String] = []
        for name in names {
            if name.hasPrefix(".") { continue }
            let lower = name.lowercased()
            guard lower.hasSuffix(".fkb") || lower.hasSuffix(".xml") else { continue }
            out.append(AppPaths.libraries.appendingPathComponent(name).path)
        }
        out.sort { lhs, rhs in
            let a = URL(fileURLWithPath: lhs).lastPathComponent
            let b = URL(fileURLWithPath: rhs).lastPathComponent
            return a.localizedStandardCompare(b) == .orderedAscending
        }
        return out
    }

    /// 首次启动灌入示例库
    private func ensureLibraries() {
        NSLog("ensureLibraries: begin, dir=%@", AppPaths.libraries.path)
        if !LibraryStore.scanFiles().isEmpty { return }

        let fm = FileManager.default
        if let bundled = Bundle.main.url(forResource: "速答_示例话术", withExtension: "fkb") {
            let dest = AppPaths.libraries.appendingPathComponent("速答_示例话术.fkb")
            do {
                try fm.copyItem(at: bundled, to: dest)
            } catch {
                NSLog("ensureLibraries: copy failed %@", "\(error)")
            }
            if fm.fileExists(atPath: dest.path) { return }
        } else {
            NSLog("ensureLibraries: bundled example not found in %@", Bundle.main.bundlePath)
        }

        let demo = LibraryStore.demoItems()
        do {
            try FkbArchive.writeLibrary(to: AppPaths.libraries.appendingPathComponent("话术.fkb"), items: demo)
        } catch {
            NSLog("ensureLibraries: demo write failed %@", "\(error)")
        }
    }

    static func demoItems() -> [PhraseItem] {
        func make(_ q: String, _ a: String, _ c: String, _ fav: Bool) -> PhraseItem {
            let item = PhraseItem(question: q, answer: a, category: c, favorite: fav)
            return item
        }
        return [
            make("问候语", "您好，很高兴为您服务，请问有什么可以帮您？", "常用", true),
            make("稍等", "请稍等，我马上为您查询。", "常用", true),
            make("结束语", "感谢您的耐心等待，如还有其他问题随时联系我们，祝您生活愉快！", "常用", false),
            make("转人工", "正在为您转接人工客服，请稍候。", "售后", false),
            make("退换货政策", "商品签收后 7 天内，在不影响二次销售的前提下支持无理由退换，运费由买家承担。", "售后", false),
            make("发货时间", "订单在付款后 48 小时内发出，节假日顺延，发货后可在订单详情查看物流。", "物流", false),
            make("发票说明", "支持开具电子普通发票，请提供单位名称与税号，开具后发送至您的邮箱。", "财务", false)
        ]
    }

    // MARK: - 检索

    /// 过滤并排序：收藏优先，其余保持库内顺序
    func filtered(_ query: String) -> [PhraseItem] {
        let matched = items.filter { $0.matches(query) }
        var pairs: [(Int, PhraseItem)] = []
        pairs.reserveCapacity(matched.count)
        for (index, item) in matched.enumerated() {
            pairs.append((index, item))
        }
        pairs.sort { lhs, rhs in
            if lhs.1.favorite != rhs.1.favorite { return lhs.1.favorite }
            return lhs.0 < rhs.0
        }
        return pairs.map { $0.1 }
    }

    // MARK: - 写回

    @discardableResult
    func saveLibrary(path: String, pending: [String: Data] = [:]) -> Bool {
        guard !path.isEmpty else { return false }
        let subset = items.filter { $0.libraryPath == path }
        for item in subset { item.libraryPath = path }
        do {
            try FkbArchive.writeLibrary(to: URL(fileURLWithPath: path), items: subset, pending: pending)
            FkbArchive.clearImageCaches(forLibrary: path)
            return true
        } catch {
            NSLog("FastReply 写库失败 \(path): \(error.localizedDescription)")
            return false
        }
    }

    /// 合集模式：按来源库分组写回
    @discardableResult
    func saveAll() -> Bool {
        var ok = true
        for path in files {
            if items.contains(where: { $0.libraryPath == path }) {
                ok = saveLibrary(path: path) && ok
            }
        }
        return ok
    }

    /// 收藏切换后写回所属库
    @discardableResult
    func persist(_ item: PhraseItem) -> Bool {
        if files.contains(item.libraryPath) {
            return saveLibrary(path: item.libraryPath)
        }
        return saveAll()
    }

    // MARK: - 增删

    /// 新建话术（仅单库模式）
    @discardableResult
    func append(_ item: PhraseItem, pending: [String: Data] = [:]) -> Bool {
        guard !isCollection else { return false }
        item.libraryPath = currentLibrary
        items.append(item)
        return saveLibrary(path: currentLibrary, pending: pending)
    }

    @discardableResult
    func remove(_ item: PhraseItem) -> Bool {
        guard !isCollection else { return false }
        guard let index = items.firstIndex(where: { $0 === item }) else { return false }
        items.remove(at: index)
        return saveLibrary(path: currentLibrary)
    }

    /// 新增库文件（供菜单使用）
    func createLibrary(named name: String) -> String? {
        let trimmed = name.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return nil }
        AppPaths.prepare()
        let dest = AppPaths.libraries.appendingPathComponent("\(trimmed).fkb")
        guard !FileManager.default.fileExists(atPath: dest.path) else { return dest.path }
        do {
            try FkbArchive.writeLibrary(to: dest, items: [])
        } catch {
            return nil
        }
        return dest.path
    }
}