---
AIGC:
    Label: "1"
    ContentProducer: 001191440300708461136T1XGW3
    ProduceID: ecf3645e3f3c0bdec8180e6f520daf46_c93d81cc028c11f2a246525400de85a5
    ReservedCode1: cC4hYGC4rtoF4IdC212QKunNGmxC0Od3m0oC39NKv1XW9ayZLAQpivjsCeKXEI0YK1QsnNOEBizSUjjF4bHf8Jq/P67GNHhzGspzx37Hdnx+SkiT+kNtZcFRhLEYZfUVS5QacVm8Wx8jW0yXNLNDn8rARNAEVw1Ic1v/qSZNxXw3ZiK4psbaohcAUuY=
    ContentPropagator: 001191440300708461136T1XGW3
    PropagateID: ecf3645e3f3c0bdec8180e6f520daf46_c93d81cc028c11f2a246525400de85a5
    ReservedCode2: cC4hYGC4rtoF4IdC212QKunNGmxC0Od3m0oC39NKv1XW9ayZLAQpivjsCeKXEI0YK1QsnNOEBizSUjjF4bHf8Jq/P67GNHhzGspzx37Hdnx+SkiT+kNtZcFRhLEYZfUVS5QacVm8Wx8jW0yXNLNDn8rARNAEVw1Ic1v/qSZNxXw3ZiK4psbaohcAUuY=
---

# 速答 FastReply for macOS

Windows 版「速答 FastReply」（C# WinForms，单文件 `FastReply.cs`，约 4970 行）的 macOS 原生重写版。使用 Swift + AppKit 全程序化 UI，无 storyboard、无第三方依赖，通过 Swift Package Manager 构建。

## 系统要求

- macOS 13.0 及以上
- 本机构建环境：macOS 27.2.1 / arm64，Swift 6.4.2（仅 Command Line Tools，无 Xcode）
- 产物架构：arm64

## 快速开始

1. 双击 `FastReply.app`（首次打开若被 Gatekeeper 拦截，请右键 → 打开）。
2. 首次启动会自动创建话术库目录，并把包内自带的示例库复制进去：
   - 库目录：`~/Library/Application Support/FastReply/Libraries`
   - 示例库：`速答_示例话术.fkb`（10 条话术、2 张图片）
   - 配置文件：`~/Library/Application Support/FastReply/config.json`
3. 程序为菜单栏常驻应用（`LSUIElement = true`），不占 Dock；点击菜单栏的闪电图标或按 `⌥X` 呼出搜索窗。

## 使用说明

### 呼出与关闭

| 操作 | 快捷键 |
| --- | --- |
| 显示 / 隐藏悬浮窗 | `⌥X`（全局热键，任意应用内可用） |
| 隐藏悬浮窗 | `Esc`、`⌘W`、窗口右上角关闭按钮 |

### 搜索

- 输入即时筛选，命中的是**问题、答案、分类**的原文，以及它们的**拼音首字母**。
- 支持空格分词，多个关键词之间是「逻辑与」：`thhcz 售后` 表示首字母含 `thhcz` 且文本含「售后」。
- 结果排序固定为：收藏在前，未收藏在后；同组内保持库内顺序。
- 清空搜索框即恢复完整列表。

### 列表操作

| 操作 | 效果 |
| --- | --- |
| 单击卡片 | 复制到剪贴板（有答案复制答案，答案为空则复制问题），并自动隐藏窗口 |
| 双击卡片 | 打开编辑窗 |
| 卡片右上角 ★ | 切换收藏，立即写回库文件并重排气泡顺序 |
| `Enter` | 复制当前选中项（无选中则复制第一条） |
| `↑` / `↓` | 移动选中项 |
| `⌘N` | 新建话术 |
| `⌘E` | 编辑当前选中项 |
| `⌘D` | 切换当前选中项收藏 |
| `⌘Delete` | 删除当前选中项（弹窗确认） |

### 话术库管理

- 底部下拉框切换当前库；选择「合集」时会把 `Libraries` 目录下所有 `*.fkb` / `*.xml` 合并检索（合集模式下新增 / 编辑 / 删除按钮置灰）。
- 底部与菜单栏均提供「打开话术库目录」，可在 Finder 中直接增删库文件。
- 新增库文件后使用菜单栏「重新载入话术库」刷新列表。
- 窗口尺寸、位置、是否置顶、当前选中库都会写入 `config.json`，下次启动恢复。

### 编辑话术

编辑窗字段：问题、分类、收藏开关、答案（多行）、图片列表。

- 「添加图片」可从文件多选导入；「粘贴图片」直接从剪贴板取图。
- 所有图片统一转为 PNG，长边超过 2400 像素时等比缩小。
- 保存时写回该话术所属的 `.fkb`（合集模式下禁止编辑）。

## 话术库文件格式（`.fkb`）

`.fkb` 是改了扩展名的标准 ZIP 包：

```
book.xml
Images/img_c092b1083b374a.png
Images/img_ba8182c0f5f441.png
```

- `book.xml` 必须位于包根部，UTF-8 无 BOM。
- 结构：`<PhraseBook Version="3"><Phrases><Item Category="常用" Favorite="true"><Question>…</Question><Answer><![CDATA[…]]></Answer><Images><Image Name="Images/img_xxx.png" /></Images></Item>…`
- `Question` 写纯文本（自动转义），`Answer` 写 CDATA；问题与答案至少一项非空。
- `Favorite` 大小写不敏感；`Images/Image@Name` 必须与包内实际条目名逐字一致。
- 图片统一 PNG，命名 `Images/img_` + 14 位以上小写十六进制 + `.png`。
- 写回时保留仍被引用的旧图片、剔除未引用图片，使用系统 `/usr/bin/zip -X` 打包，包内不会出现 `__MACOSX`、`.DS_Store`。
- 兼容旧版纯 `.xml` 话术库（`Item` 与历史 `Phrase` 节点均可解析）。

## 从源码构建

工程目录：`temp/fastreply_mac`（SwiftPM，executable target `FastReply`，源码位于 `Sources/FastReply`）。

```bash
cd temp/fastreply_mac
swift build -c release
# 产物：.build/release/FastReply
```

组装 `.app`（手工 bundle + ad-hoc 签名，无需 Xcode）：

```bash
APP=output/FastReply.app
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp .build/release/FastReply "$APP/Contents/MacOS/FastReply"
cp examples/速答_示例话术.fkb "$APP/Contents/Resources/"
# 写入 Info.plist（CFBundleExecutable=FastReply，CFBundleIdentifier=com.fastreply.mac，LSUIElement=true）
codesign --force --sign - --timestamp=none "$APP"
```

## 源码结构

| 文件 | 职责 |
| --- | --- |
| `main.swift` | 程序入口，启动 `NSApplication` |
| `AppDelegate.swift` | 菜单栏常驻图标、菜单项、全局热键注册、启动显示窗口 |
| `MainWindow.swift` | 无边框悬浮窗、搜索框、卡片列表、快捷键、底部工具栏、窗口状态记忆 |
| `PhraseRow.swift` | 卡片行视图（问题、答案摘要、分类、缩略图、★ 收藏） |
| `EditWindow.swift` | 新增 / 编辑话术窗口，图片导入、粘贴与去重写入 |
| `LibraryStore.swift` | 库扫描、示例库初始化、合集合并、筛选排序、写回 |
| `FkbArchive.swift` | `.fkb` / `.xml` 读写、ZIP 打包解包、图片转 PNG 与缩略图缓存 |
| `Models.swift` | `PhraseItem` 数据模型与搜索匹配（分词 + 拼音首字母） |
| `Pinyin.swift` | 中文拼音首字母转换与缓存 |
| `HotKey.swift` | Carbon `RegisterEventHotKey` 全局热键（`⌥X`） |
| `Support.swift` | 路径常量、Shell 调用、配置模型、视图辅助 |

## 构建与运行验证结果

- `swift build -c release`：编译通过，零错误（Swift 6.4.2，目标 arm64-apple-macos13.0）。
- 冷启动验证（清空 `~/Library/Application Support/FastReply` 后启动）：进程存活、悬浮窗 `isVisible = yes`、自动生成示例库与 `config.json`。
- 功能自检：
  - 解析示例库 10 条话术、2 张图片；缩略图解码正常。
  - 拼音首字母：`退换货政策说明` → `thhzcsm`，按首字母可命中。
  - 空格分词逻辑与：`7天 售后` 命中，`7天 物流` 不命中。
  - `.fkb` 往返：读 10 条 → 追加 1 条 → 写回 → 读 11 条，2 张图片全部保留且可解码，包内无 `__MACOSX`。
  - 旧 `.xml` 库写入与重新读取条数一致。

## 已知限制

- 拼音首字母基于系统 `CFStringTransform` 生成，多音字按系统默认读音取首字母，与 Windows 版手工区位码表可能存在个别字差异。
- 全局热键为 Carbon 实现，固定为 `⌥X`，暂不支持自定义。
- 应用未做 Developer ID 签名与公证，仅 ad-hoc 签名，跨机器分发时需在「系统设置 → 隐私与安全性」中允许打开。
*（内容由AI生成，仅供参考）*
