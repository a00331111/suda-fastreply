import Foundation

/// 单条话术，对应 Windows 版 PhraseItem
final class PhraseItem {
    var libraryPath: String

    var question: String {
        didSet { if oldValue != question { cachedQuestionInitials = nil } }
    }

    var answer: String {
        didSet { if oldValue != answer { cachedAnswerInitials = nil } }
    }

    var category: String
    var favorite: Bool
    /// 图片在库容器内的名称，如 "Images/img_0123456789abcdef.png"
    var images: [String]

    private var cachedQuestionInitials: String?
    private var cachedAnswerInitials: String?

    init(question: String = "",
         answer: String = "",
         category: String = "",
         favorite: Bool = false,
         images: [String] = [],
         libraryPath: String = "") {
        self.question = question
        self.answer = answer
        self.category = category
        self.favorite = favorite
        self.images = images
        self.libraryPath = libraryPath
    }

    var questionInitials: String {
        if let v = cachedQuestionInitials { return v }
        let v = Pinyin.initials(question)
        cachedQuestionInitials = v
        return v
    }

    var answerInitials: String {
        if let v = cachedAnswerInitials { return v }
        let v = Pinyin.initials(answer)
        cachedAnswerInitials = v
        return v
    }

    var categoryInitials: String { Pinyin.initials(category) }

    func invalidateSearchCache() {
        cachedQuestionInitials = nil
        cachedAnswerInitials = nil
    }

    var oneLineQuestion: String { PhraseItem.oneLine(question) }
    var oneLineAnswer: String { PhraseItem.oneLine(answer) }

    /// 多行文本压成单行（用于卡片摘要与列表）
    static func oneLine(_ s: String) -> String {
        var out = s.replacingOccurrences(of: "\r\n", with: " ")
            .replacingOccurrences(of: "\r", with: " ")
            .replacingOccurrences(of: "\n", with: " ")
            .replacingOccurrences(of: "\t", with: " ")
        while out.contains("  ") {
            out = out.replacingOccurrences(of: "  ", with: " ")
        }
        return out.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    static func shorten(_ s: String, _ max: Int) -> String {
        if s.count <= max { return s }
        return String(s.prefix(max)) + "…"
    }

    /// 关键词匹配：问题 / 答案 / 分类原文，或对应拼音首字母。
    /// 空格分词，多个关键词需全部命中（逻辑与）。
    func matches(_ query: String) -> Bool {
        let q = query.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        if q.isEmpty { return true }

        let tokens = q.split(whereSeparator: { $0 == " " }).map(String.init)
        if tokens.isEmpty { return true }

        let haystacks = [question.lowercased(), answer.lowercased(), category.lowercased()]
        let initialHaystacks = [questionInitials, answerInitials, categoryInitials]

        for token in tokens {
            var hit = false
            for h in haystacks where h.contains(token) {
                hit = true
                break
            }
            if !hit {
                for h in initialHaystacks where h.contains(token) {
                    hit = true
                    break
                }
            }
            if !hit { return false }
        }
        return true
    }
}

let kFkbExt = "fkb"
let kBookEntry = "book.xml"
let kImagesDir = "Images"