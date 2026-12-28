import Foundation
import AppKit

// MARK: - 固定路径

enum AppPaths {
    /// ~/Library/Application Support/FastReply
    static let support: URL = {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
            ?? URL(fileURLWithPath: NSHomeDirectory()).appendingPathComponent("Library/Application Support")
        return base.appendingPathComponent("FastReply", isDirectory: true)
    }()

    /// 话术库目录 ~/Library/Application Support/FastReply/Libraries
    static var libraries: URL { support.appendingPathComponent("Libraries", isDirectory: true) }

    /// 配置文件 ~/Library/Application Support/FastReply/config.json
    static var config: URL { support.appendingPathComponent("config.json") }

    static func prepare() {
        let fm = FileManager.default
        try? fm.createDirectory(at: libraries, withIntermediateDirectories: true)
    }
}

// MARK: - 进程调用

struct ShellResult {
    var status: Int32
    var stdout: Data
    var stderr: String
}

enum Shell {
    @discardableResult
    static func run(_ launchPath: String, _ args: [String], cwd: URL? = nil) throws -> ShellResult {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: launchPath)
        process.arguments = args
        if let cwd = cwd { process.currentDirectoryURL = cwd }
        process.standardInput = FileHandle.nullDevice

        let outPipe = Pipe()
        let errPipe = Pipe()
        process.standardOutput = outPipe
        process.standardError = errPipe

        try process.run()
        let outData = outPipe.fileHandleForReading.readDataToEndOfFile()
        let errData = errPipe.fileHandleForReading.readDataToEndOfFile()
        process.waitUntilExit()

        return ShellResult(status: process.terminationStatus,
                           stdout: outData,
                           stderr: String(data: errData, encoding: .utf8) ?? "")
    }
}

// MARK: - 配置

struct AppConfig: Codable {
    var currentLibrary: String = ""
    var alwaysOnTop: Bool = true
    var windowX: Double = 0
    var windowY: Double = 0
    var windowWidth: Double = 600
    var windowHeight: Double = 540
    var hasWindowFrame: Bool = false

    static func load() -> AppConfig {
        guard let data = try? Data(contentsOf: AppPaths.config),
              let cfg = try? JSONDecoder().decode(AppConfig.self, from: data) else {
            return AppConfig()
        }
        return cfg
    }

    func save() {
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys]
        guard let data = try? encoder.encode(self) else { return }
        try? data.write(to: AppPaths.config, options: .atomic)
    }
}

// MARK: - 视图小工具

/// 坐标系翻转为左上原点，布局更直观
final class FlippedView: NSView {
    override var isFlipped: Bool { true }
}

extension NSColor {
    /// 卡片底色，浅深色模式自适应
    static func cardFill(selected: Bool, dark: Bool) -> NSColor {
        if selected {
            return NSColor.controlAccentColor.withAlphaComponent(dark ? 0.30 : 0.14)
        }
        return dark
            ? NSColor.white.withAlphaComponent(0.06)
            : NSColor.black.withAlphaComponent(0.035)
    }

    static func cardHover(dark: Bool) -> NSColor {
        dark ? NSColor.white.withAlphaComponent(0.11) : NSColor.black.withAlphaComponent(0.065)
    }
}

func isDarkAppearance(_ view: NSView?) -> Bool {
    let appearance = view?.effectiveAppearance ?? NSApp.effectiveAppearance
    let match = appearance.bestMatch(from: [.aqua, .darkAqua])
    return match == .darkAqua
}