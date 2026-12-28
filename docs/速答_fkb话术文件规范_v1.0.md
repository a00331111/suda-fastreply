# 速答 .fkb 话术文件规范 v1.0

> 适用软件：速答（FastReply）v3.2 及以上
> 文档用途：指导人工或 AI 生成器产出**可被速答直接识别、稳定打开**的 `.fkb` 图文话术库文件
> 规范状态：正式版；配套示例库 `速答_示例话术.fkb`

---

## 1. 一句话定义

`.fkb` 是一个**改了扩展名的 ZIP 压缩包**：包里固定包含一份 UTF-8 编码的 `book.xml`（存文字）和 `Images/` 目录（存图片本体，PNG 格式）。程序打开 `.fkb` 时先读 `book.xml` 拿到问答，再按图片名到包里取图。

```
速答_示例话术.fkb        （文件名即界面上的库名，必须 .fkb 结尾）
├── book.xml              ← 必需，根部第一层，UTF-8 无 BOM
└── Images/
    ├── img_3f2a91c7b0d15e.png
    └── img_9c4d0e17af62b3.png
```

---

## 2. 容器层规范（ZIP）

| 编号 | 规则 | 级别 |
|---|---|---|
| C-01 | 容器必须是标准 ZIP（deflate 或 store 均可），不得加密、不得分卷、不得使用 `.fkb` 之外的自定义包装 | 必须 |
| C-02 | 包内**根部第一层**必须有且仅有 1 个 `book.xml`（大小写不敏感视为同名） | 必须 |
| C-03 | 图片必须放在 `Images/` 目录下，不递归二级子目录 | 必须 |
| C-04 | 条目路径分隔符统一用 `/`（正斜杠），不要出现 `\`、`..`、盘符、绝对路径 | 必须 |
| C-05 | 包内**不得**包含 `__MACOSX/`、`.DS_Store`、`Thumbs.db`、`desktop.ini` 等系统垃圾文件 | 必须 |
| C-06 | 包内不得存放与话术无关的文件（脚本、exe、文档等） | 建议 |
| C-07 | 单库建议不超过 50 MB、图片总张数建议不超过 500 张，避免列表滚动卡顿 | 建议 |

> 注意：`.fkb` 的扩展名判定忽略大小写，但**对外分发统一用小写 `.fkb`**，避免部分解压工具在重命名时出错。

---

## 3. `book.xml` 结构规范

### 3.1 标准骨架

```xml
<?xml version="1.0" encoding="utf-8"?>
<PhraseBook Version="3">
  <Phrases>
    <Item Category="物流" Favorite="true">
      <Question>物流一直没更新怎么办</Question>
      <Answer><![CDATA[亲，我帮您查一下：请把订单号发我，我核实后马上反馈物流进度。]]></Answer>
      <Images>
        <Image Name="Images/img_3f2a91c7b0d15e.png" />
      </Images>
    </Item>
  </Phrases>
</PhraseBook>
```

### 3.2 编码与结构

| 编号 | 规则 | 级别 |
|---|---|---|
| X-01 | 编码必须为 **UTF-8**，**不带 BOM**；不得使用 GBK/UTF-16 | 必须 |
| X-02 | 必须是合法 XML（可被 `XmlDocument.LoadXml` 解析），有且仅有 1 个根元素 | 必须 |
| X-03 | 根元素名推荐 `PhraseBook`，并带 `Version="3"` 属性；程序按 `//Item` 定位条目，根名不作为硬条件 | 推荐 |
| X-04 | 所有问答放在 `<Phrases>` 下，一条问答 = 一个 `<Item>` | 必须 |
| X-05 | 条目顺序 = 界面卡片顺序，按文档中 `<Item>` 出现顺序排列；如需固定顺序请直接控制书写顺序 | 必须 |
| X-06 | 禁止使用命名空间（`xmlns`）包裹元素，否则条目可能检索不到 | 必须 |

### 3.3 `<Item>` 字段

| 字段 | 形式 | 必填 | 说明 |
|---|---|---|---|
| `Question` | 子元素，纯文本 | 二选一必填 | 卡片左侧标题，同时作为搜索命中字段（关键词、拼音首字母）。建议 ≤ 20 字，主题明确 |
| `Answer` | 子元素，建议 CDATA | 二选一必填 | 卡片右侧回答正文，也是单击复制的对象。建议 ≤ 2000 字 |
| `Category` | `Item` 的属性 | 可选 | 分类名，无分类可不写；留空不写入 |
| `Favorite` | `Item` 的属性，`"true"` / 省略 | 可选 | 收藏条目在界面自动置顶；比较忽略大小写，写 `True`/`TRUE` 亦可；写 `false` 等价于省略 |
| `Images` | 子元素容器 | 可选 | 有图才写；无图时该节点整体省略 |

字段硬性要求：

| 编号 | 规则 | 级别 |
|---|---|---|
| I-01 | `Question` 与 `Answer` 至少有 1 个非空文本，否则该条目会被**整条丢弃** | 必须 |
| I-02 | `Answer` 内容含 `&`、`<`、`>`、引号、换行时，**必须用 CDATA 包裹**或做 XML 转义 | 必须 |
| I-03 | 文本中不得包含 XML 非法控制字符（0x00–0x08、0x0B、0x0C、0x0E–0x1F） | 必须 |
| I-04 | 换行用 `\n`；不要使用 `<br>`、`<p>` 等 HTML 标签，程序按纯文本显示与复制 | 必须 |
| I-05 | 同一 `Question` 重复不报错但会产生重复卡片，AI 生成时应去重 | 建议 |
| I-06 | 一条问答的图片建议 ≤ 9 张（界面缩略图一行排布，过多可横向滚动，但体验下降） | 建议 |

### 3.4 `<Images>` 结构

```xml
<Images>
  <Image Name="Images/img_3f2a91c7b0d15e.png" />
</Images>
```

| 编号 | 规则 | 级别 |
|---|---|---|
| M-01 | 每个 `<Image>` 必须有 `Name` 属性，值为容器内的图片路径（`Images/xxx.png`） | 必须 |
| M-02 | `Name` 必须与 ZIP 内实际条目名**逐字对应**（程序按条目名精确查找，不匹配则该图显示为空白） | 必须 |
| M-03 | 同一 `<Item>` 内 `Name` 不得重复；跨条目可复用同一图片文件（同一张图多处引用是允许的） | 必须 |
| M-04 | 不得引用包外资源：不支持 `http(s)://`、绝对路径、父目录相对路径 | 必须 |
| M-05 | `<Images>` 为空时不要写该节点 | 建议 |

---

## 4. 图片规范

| 编号 | 规则 | 级别 |
|---|---|---|
| P-01 | 图片格式统一 **PNG**；不要放 SVG、WebP、HEIC、AVIF——这些格式程序无法解码，会显示空白 | 必须 |
| P-02 | 文件名格式：`img_` + 14 位以上小写十六进制 + `.png`，例如 `img_3f2a91c7b0d15e.png` | 必须 |
| P-03 | 图片存放路径固定为 `Images/<文件名>`，与 `book.xml` 中 `Name` 完全一致 | 必须 |
| P-04 | 长边不超过 **2400 像素**（程序会把超限图等比缩小后重存，但生成端先缩好可减小体积、避免二次损失） | 必须 |
| P-05 | 单张建议 ≤ 1.5 MB；纯截图类建议宽度 750–1200 像素 | 建议 |
| P-06 | 图片必须是标准 RGB/RGBA PNG，可被 GDI+ 解码；不要写 APNG 动画、16 位色深、CMYK | 必须 |
| P-07 | 照片类内容如能压成分层少的 PNG（8 位调色板）可显著减小体积 | 建议 |
| P-08 | 不得在图片中嵌入二维码以外的外部依赖内容；图片即最终展示内容，程序不加载任何网络资源 | 必须 |

---

## 5. 文件命名与存放

| 编号 | 规则 | 级别 |
|---|---|---|
| F-01 | 文件名必须以 `.fkb` 结尾，例如 `00通用.fkb`、`01售前咨询话术.fkb` | 必须 |
| F-02 | 文件名（去扩展名）就是界面上的库名，建议中文、简短、可辨识，≤ 20 字 | 必须 |
| F-03 | 存放位置为**程序安装目录根**（与 `FastReply.exe` 同级），程序不扫描子目录 | 必须 |
| F-04 | 不得命名为 `FastReply.config.xml`（该文件名被程序保留为配置） | 必须 |
| F-05 | 需要控制库的排列顺序时，在文件名前加两位数字前缀：`00`、`01`、`02`……（库按文件名排序展示） | 建议 |
| F-06 | 同一主题不要同时放 `.xml` 与 `.fkb` 两个文件，否则界面会出现两个同名库 | 必须 |
| F-07 | 文件名不得包含 `\ / : * ? " < > \|` 等 Windows 非法字符 | 必须 |
| F-08 | 文件名建议不含空格，便于命令行与脚本处理 | 建议 |

---

## 6. 兼容性说明（生成端可依赖的宽松点）

以下宽松处理存在于 v3.2 解析器中，可以依赖，但**不建议**作为新文件的写法：

- 旧格式 `<Phrase>文本</Phrase>` 仍可读取（会全部归为「无问题、纯回答」条目）。
- 任意叶子节点兜底：无法识别结构时，会把非空叶子节点当作回答导入，问题取前 12 字。
- `Favorite` 大小写不敏感；`Question`/`Answer` 缺失其中一项仍可导入。
- 图片条目名比较忽略大小写。

反向结论：**AI 生成时一律按标准结构写**，不要依赖兜底逻辑，因为兜底结果的问题字段、分类字段会丢失。

---

## 7. 合规自检清单（交付前逐项过一遍）

```
[ ] 扩展名是 .fkb
[ ] ZIP 能被标准工具打开，根部有 book.xml，无 __MACOSX 等垃圾
[ ] book.xml 为 UTF-8 无 BOM，XmlDocument 可解析
[ ] 每条 Item 的 Question/Answer 至少一个非空
[ ] Answer 含特殊字符时已用 CDATA 包裹
[ ] 所有 <Image Name> 都能在包里找到同名条目
[ ] 所有图片都是 PNG，长边 ≤ 2400
[ ] 无 http(s):// 外链、无绝对路径
[ ] 文件名不含 Windows 非法字符，不以 FastReply.config.xml 命名
[ ] 抽查 3 条问答：在速答里能看到卡片、能复制、图片能显示
```

---

## 8. 参考实现（可直接交给 AI 执行）

### 8.1 生成脚本（Python 3，仅标准库 + Pillow）

```python
# -*- coding: utf-8 -*-
"""把「问答 + 图片」生成为合规 .fkb。用法见文件末尾。"""
import os, re, html, uuid, zipfile
from PIL import Image

MAX_EDGE = 2400
IMG_DIR = "Images"

def _img_name():
    return "img_" + uuid.uuid4().hex[:14] + ".png"

def _normalize_image(src_path, dst_path):
    im = Image.open(src_path)
    if im.mode not in ("RGB", "RGBA", "P", "L"):
        im = im.convert("RGB")
    w, h = im.size
    if max(w, h) > MAX_EDGE:
        s = MAX_EDGE / float(max(w, h))
        im = im.resize((max(1, int(w * s)), max(1, int(h * s))), Image.LANCZOS)
    im.save(dst_path, "PNG", optimize=True)

def _cdata(text):
    text = text.replace("\r\n", "\n").replace("\r", "\n")
    text = "".join(ch for ch in text if ord(ch) >= 0x20 or ch == "\n")
    d = text.replace("]]>", "]]]]><![CDATA[>")   # 防止 CDATA 提前闭合
    return "<![CDATA[" + d + "]]>"

def build_fkb(out_fkb, items):
    """items: [{"question":..,"answer":..,"category":..,"favorite":bool,"images":[本地图片路径,...]}]"""
    tmp_images = []
    body = []
    for it in items:
        q = (it.get("question") or "").strip()
        a = (it.get("answer") or "").strip()
        if not q and not a:
            continue                                  # I-01
        parts = ["    <Item%s%s>" % (
            (' Category="%s"' % html.escape(it["category"], quote=True)) if it.get("category") else "",
            ' Favorite="true"' if it.get("favorite") else "")]
        parts.append("      <Question>%s</Question>" % html.escape(q))
        parts.append("      <Answer>%s</Answer>" % _cdata(a))
        names = []
        for src in it.get("images") or []:
            nm = _img_name()
            dst = os.path.join(os.path.dirname(out_fkb) or ".", "_fkb_tmp_" + nm)
            _normalize_image(src, dst)
            names.append((IMG_DIR + "/" + nm, dst))
        if names:
            parts.append("      <Images>")
            for nm, _ in names:
                parts.append('        <Image Name="%s" />' % nm)
            parts.append("      </Images>")
        parts.append("    </Item>")
        body.append("\n".join(parts))
        tmp_images.extend(names)

    xml = ('<?xml version="1.0" encoding="utf-8"?>\n'
           '<PhraseBook Version="3">\n  <Phrases>\n'
           + "\n".join(body) +
           "\n  </Phrases>\n</PhraseBook>\n")

    with zipfile.ZipFile(out_fkb, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("book.xml", xml.encode("utf-8"))   # UTF-8 无 BOM
        for nm, path in tmp_images:
            with open(path, "rb") as f:
                z.writestr(nm, f.read())
            os.remove(path)
    print("已生成", out_fkb, "条目", len(body), "图片", len(tmp_images))

if __name__ == "__main__":
    build_fkb("示例.fkb", [
        {"question": "问候开场", "answer": "您好，请问有什么可以帮您？", "category": "基础"},
        {"question": "物流查询", "answer": "稍等，我帮您查一下物流。", "favorite": True},
    ])
```

### 8.2 校验脚本（生成后必跑）

```python
# -*- coding: utf-8 -*-
import sys, zipfile, xml.etree.ElementTree as ET, io

def check(path):
    errs = []
    if not path.lower().endswith(".fkb"):
        errs.append("C-01 扩展名不是 .fkb")
    try:
        z = zipfile.ZipFile(path)
    except Exception as e:
        return ["C-02 不是合法 ZIP: %s" % e]
    names = z.namelist()
    if "book.xml" not in names:
        errs.append("C-02 根部缺少 book.xml")
    bad = [n for n in names if n.startswith("__MACOSX") or n.split("/")[-1] in (".DS_Store", "Thumbs.db", "desktop.ini")]
    if bad:
        errs.append("C-05 含垃圾文件: %s" % bad)
    raw = z.read("book.xml")
    if raw.startswith(b"\xef\xbb\xbf"):
        errs.append("X-01 book.xml 带 BOM")
    try:
        root = ET.fromstring(raw.decode("utf-8"))
    except Exception as e:
        return errs + ["X-02 XML 非法: %s" % e]
    items = root.iter("Item")
    n = 0; refs = []
    for it in items:
        n += 1
        q = (it.findtext("Question") or "").strip()
        a = (it.findtext("Answer") or "").strip()
        if not q and not a:
            errs.append("I-01 第 %d 条 Question/Answer 均为空" % n)
        for img in it.iter("Image"):
            nm = img.get("Name") or ""
            if not nm:
                errs.append("M-01 第 %d 条有空 Name" % n)
            elif nm.startswith("http") or nm.startswith("/") or ".." in nm:
                errs.append("M-04 第 %d 条引用外部路径: %s" % (n, nm))
            else:
                refs.append(nm)
    missing = [r for r in refs if r not in names]
    if missing:
        errs.append("M-02 图片缺失: %s" % missing[:5])
    png_bad = [r for r in refs if r in names and not r.lower().endswith(".png")]
    if png_bad:
        errs.append("P-01 存在非 PNG 图片: %s" % png_bad[:5])
    print(("[通过] " if not errs else "[失败] ") + path + " 条目%d 图片引用%d" % (n, len(refs)))
    for e in errs:
        print("   -", e)
    return errs

if __name__ == "__main__":
    sys.exit(1 if check(sys.argv[1]) else 0)
```

---

## 9. 交给 AI 的提示词模板

```
你是速答话术库生成器。请严格按照《速答 .fkb 话术文件规范 v1.0》生成一个 .fkb 文件：
1) 容器为 ZIP，根部 book.xml（UTF-8 无 BOM）+ Images/ 目录；
2) book.xml 用 <PhraseBook Version="3"><Phrases><Item>… 结构，Answer 用 CDATA 包裹；
3) 每条问答 Question 必填且 ≤ 20 字，Answer ≤ 2000 字，不使用 HTML 标签；
4) 图片统一 PNG、长边 ≤ 2400、命名 img_ + 14 位十六进制 + .png，
   <Image Name> 必须与包内条目名逐字一致；
5) 若使用图片，请确认图片字节真实写入 ZIP，不要只写引用；
6) 生成后调用规范第 8.2 节校验脚本自检，未通过则修复后重跑；
7) 输出文件名使用中文主题 + .fkb，例如 售后话术.fkb。
```

---

## 10. 常见失败案例

| 现象 | 根因 | 处理 |
|---|---|---|
| 库能打开但卡片全是白色空白缩略图 | 图片不是 PNG（WebP/HEIC）或条目名与 `<Image Name>` 不一致 | 转 PNG，对齐条目名 |
| 整库导入后 0 条 | `book.xml` 带 BOM / 编码为 GBK / 条目用了 `Question`+`Answer` 之外的标签 | 转 UTF-8 无 BOM，按标准标签重写 |
| 打开报错或库消失 | ZIP 加密、扩展名不是 `.fkb`、`book.xml` 不在根部 | 重新打包 |
| 回答显示被截断成半句 | CDATA 中提前出现 `]]>` 未转义 | 按 8.1 的 `_cdata` 处理 |
| 图片显示但很模糊 | 原图长边过小（< 600）被放大显示 | 用原始清晰素材 |
| 出现两个同名库 | 同目录同时存在 `xx.xml` 与 `xx.fkb` | 删除旧 `.xml` |

---

## 11. 版本记录

| 版本 | 日期 | 说明 |
|---|---|---|
| v1.0 | 2026-12-28 | 首版；对应速答 v3.2 的 `.fkb` 解析实现（`book.xml` + `Images/` 结构、PNG 存储、2400 长边限制） |
