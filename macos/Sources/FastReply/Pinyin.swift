import Foundation

/// 拼音首字母索引，行为对齐 Windows 版 Pinyin.ToInitials：
/// 汉字取拼音首字母，英文字母与数字原样保留（小写），其余字符丢弃。
enum Pinyin {
    private static let lock = NSLock()
    /// 单字 → 首字母缓存（空串表示无首字母）
    private static var syllableCache: [UInt32: String] = [:]
    /// 整串 → 结果缓存
    private static var textCache: [String: String] = [:]

    static func initials(_ text: String) -> String {
        if text.isEmpty { return "" }

        lock.lock()
        if let hit = textCache[text] {
            lock.unlock()
            return hit
        }
        lock.unlock()

        var out = String()
        out.reserveCapacity(text.count)

        for ch in text {
            let scalars = ch.unicodeScalars
            if scalars.count != 1 { continue }
            let value = scalars.first!.value

            if (0x30...0x39).contains(value) || (0x61...0x7A).contains(value) {
                out.append(ch)
            } else if (0x41...0x5A).contains(value) {
                out.append(contentsOf: ch.lowercased())
            } else if isHan(value) {
                if let initial = initialOf(scalars.first!) {
                    out.append(contentsOf: initial)
                }
            }
        }

        lock.lock()
        if textCache.count > 8000 { textCache.removeAll(keepingCapacity: true) }
        textCache[text] = out
        lock.unlock()

        return out
    }

    private static func isHan(_ value: UInt32) -> Bool {
        if (0x4E00...0x9FFF).contains(value) { return true }
        if (0x3400...0x4DBF).contains(value) { return true }
        if (0xF900...0xFAFF).contains(value) { return true }
        return false
    }

    private static func initialOf(_ scalar: Unicode.Scalar) -> String? {
        lock.lock()
        if let cached = syllableCache[scalar.value] {
            lock.unlock()
            return cached.isEmpty ? nil : cached
        }
        lock.unlock()

        var result = ""
        let mutable = NSMutableString(string: String(Character(scalar)))
        CFStringTransform(mutable, nil, kCFStringTransformToLatin, false)
        CFStringTransform(mutable, nil, kCFStringTransformStripCombiningMarks, false)
        for ch in (mutable as String) {
            if ch.isLetter {
                result = String(ch.lowercased())
                break
            }
        }

        lock.lock()
        syllableCache[scalar.value] = result
        lock.unlock()

        return result.isEmpty ? nil : result
    }
}