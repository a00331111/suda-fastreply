# 速答 FastReply

Windows 本地话术速答工具。常驻托盘，`Alt+X` 随时呼出，输入关键词即时筛出话术，单击即复制到剪贴板，直接粘贴给客户。v3 起支持**图文话术**，话术库以单文件 `.fkb` 容器或传统 `.xml` 保存，全部本机存储，不联网、不写注册表、不装服务。

> 本仓库为**脱敏版本**：不含任何真实业务话术，仅提供示例话术库 `examples/速答_示例话术.fkb`（10 条通用示例 + 2 张流程示意图）。

## 目录

| 路径 | 说明 |
|---|---|
| `src/FastReply.cs` | 主程序全部源码（单文件 WinForms，C# 5 / .NET Framework 4.x） |
| `installer/Setup.cs` | 安装包源码，内嵌 `payload.zip` 解压安装 |
| `docs/速答_安装使用说明书_v3.2.docx` | 安装使用说明书 |
| `docs/速答_fkb话术文件规范_v1.0.md` | `.fkb` 话术文件规范，可直接给 AI 用来批量生成合规话术库 |
| `examples/速答_示例话术.fkb` | 示例话术库，规范的参考样板 |
| `macos/` | macOS 原生 Swift 版（AppKit + SwiftPM），功能对齐 Windows v3.2 |

## 功能特性

- **极速检索**：输入即筛，支持关键词与拼音首字母；千条量级检索亚毫秒
- **一键复制**：单击卡片复制回答，`Enter` 复制光标所在条目
- **图文话术**：编辑窗内点「+」、拖拽图片、`Ctrl+V` 粘贴截图；图片统一转 PNG 内嵌进库文件
- **单文件库**：`.fkb` 即 ZIP 容器（`book.xml` + `Images/*`），拷一个文件即完整分发
- **多库与合集**：按文件名排序的多个库可选，合集把所有库合并检索
- **窗口置顶**：图钉按钮 / 右键菜单 / 托盘菜单三入口状态联动
- **数据自持**：库文件、配置均在安装目录，删目录即彻底清除
- **无边框悬浮窗**：尺寸位置记忆、Win11 圆角、九宫格缩放、拖动移动

## 从源码构建

本机需 .NET Framework 4.x（Windows 自带 `csc.exe` 即可，无需 Visual Studio）：

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /platform:x64 /optimize+ /codepage:65001 ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ^
  /win32icon:app_f.ico /out:FastReply.exe src\FastReply.cs
```

`ZipArchive` 依赖 `System.IO.Compression.dll` 与 `System.IO.Compression.FileSystem.dll`，编译 `.fkb` 相关功能时必须引用。

安装包构建：把 `FastReply.exe`、`app_f.ico`、`uninstall.exe`、文档与话术库放进 `payload/`，打包成 `payload.zip`，再：

```powershell
csc /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:速答_安装包.exe ^
  /win32icon:payload\app_f.ico /resource:payload.zip,payload.zip ^
  installer\Setup.cs
```

静默安装：`速答_安装包.exe /S /D=D:\fastreply`

### macOS 原生版（Swift）

`macos/` 为 macOS 原生重写版，纯 Swift + AppKit 程序化 UI，不依赖 Xcode（Command Line Tools 即可），SwiftPM 构建：

```bash
cd macos
swift build -c release
```

产物在 `.build/release/FastReply`。组装 `.app`：

```bash
APP=FastReply.app
mkdir -p $APP/Contents/MacOS
cp .build/release/FastReply $APP/Contents/MacOS/
cp Info.plist $APP/Contents/
codesign --force --deep -s - $APP
open $APP
```

功能与 Windows 版一致：`⌥X` 全局呼出、即时筛选（含拼音首字母）、单击复制、`.fkb` 图文库读写、多库与合集、置顶、窗口记忆、增删改话术。库目录位于 `~/Library/Application Support/FastReply/Libraries`。详见 `macos/README.md`。

## .fkb 格式速查

```
xxx.fkb (ZIP)
├── book.xml              # UTF-8 无 BOM
└── Images/
    └── img_xxxxxxxxxxxxxx.png
```

```xml
<?xml version="1.0" encoding="utf-8"?>
<PhraseBook Version="3">
  <Phrases>
    <Item Category="基础" Favorite="true">
      <Question>问候开场</Question>
      <Answer><![CDATA[您好，很高兴为您服务，请问有什么可以帮您？]]></Answer>
      <Images>
        <Image Name="Images/img_0123456789ab.png" />
      </Images>
    </Item>
  </Phrases>
</PhraseBook>
```

要点：图片必须 PNG 且 `Image@Name` 与包内条目名严格一致；答案含特殊字符用 CDATA；库名 = 文件名（不含扩展名）。完整规则见 `docs/速答_fkb话术文件规范_v1.0.md`。

## 版本记录

| 版本 | 日期 | 主要内容 |
|---|---|---|
| v2.2 | 2026-12-05 | 多话术库与合集检索优化 |
| v3.0 | 2026-12-23 | 新增 `.fkb` 图文话术库、编辑窗插图、卡片缩略图 |
| v3.1 | 2026-12-23 | 修复编辑窗「+」不可点击、无法粘贴剪贴板截图 |
| v3.2 | 2026-12-28 | 修复右键「编辑/删除/窗口置顶」无反应；置顶三入口联动；安装包拆分完整版/纯净版；附带 `.fkb` 规范文档 |
| v3.2-macOS | 2026-12-28 | 新增 macOS 原生 Swift 版（AppKit，`macos/`），功能对齐 v3.2 |

## 说明

本仓库内容为通用工具与文档，不含任何具体业务话术、客户数据或商业配置；示例库内容为通用客服场景示意，可自由替换。
