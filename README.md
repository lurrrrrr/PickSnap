<p align="center"><img src="src/assets/PickSnap.png" width="76" alt="PickSnap"></p>
<h1 align="center">PickSnap</h1>
<p align="center"><strong>把截图挂在屏幕顶边，把零散的文字收进信封。</strong><br>一个轻量的 Windows 剪贴展示工具，用来随手复制、拖放和对照。</p>
<p align="center">
  <a href="https://github.com/lurrrrrr/PickSnap/releases/latest">下载最新版</a> ·
  <a href="#快速开始">快速开始</a>
</p>
<p align="center">简体中文 · <a href="docs/i18n/README.en.md">English</a> · <a href="docs/i18n/README.zh-Hant.md">繁體中文</a> · <a href="docs/i18n/README.ja.md">日本語</a></p>
<p align="center">
  <img src="https://img.shields.io/github/v/release/lurrrrrr/PickSnap?style=flat-square&color=2563eb" alt="最新发布版本">
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-0078d4?style=flat-square" alt="Windows 10 / 11">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-475569?style=flat-square" alt="MIT"></a>
</p>

## 核心功能

### 自由摆放与横向浏览

按住小夹子沿绳子拖动即可调整图片位置，位置自动记住；图片超过一屏时滚动鼠标滚轮横向浏览。单击图片复制，双击打开原图，按住图片可直接拖到聊天框、文档或文件夹。

<img src="docs/assets/rope-interact.gif" width="760" alt="自由拖夹子摆放间距与滚轮横向浏览">

### 桌面贴图与图片篮子

截图或复制图片后自动挂到屏幕顶边。单击小夹子将图片钉在桌面最前，支持拖动、滚轮缩放、`Ctrl+滚轮` 调透明度及右键菜单（复制、识别文字、编辑、恢复不透明、挂回）；用完单击顶部图钉即可挂回原处。

暂时不用的图可「放进篮子」保留文件。篮子区分「已挂上」与「待挂」，支持预览、多选、从绳上取下和批量挂回。

<img src="docs/assets/pin-and-basket.gif" width="760" alt="桌面贴图、调透明度、挂回与图片篮子取下/挂回">

### 离线识别文字（OCR）与文字信封

右键图片、区域截图工具栏或图片编辑器顶栏点击「识别文字」，调用 Windows 内置离线引擎提取文字，一键复制或存入文字信封。

开启「收集文字」后自动保存剪贴板文字，支持新建便签、置顶常驻、编辑自动保存、搜索、多选删除及撤销重做。

<img src="docs/assets/text-and-ocr.gif" width="760" alt="离线识别文字与文字信封置顶、新建、编辑、搜索">


## 更多功能

| 功能 | 用法 |
| --- | --- |
| 区域截图与标注 | 默认 `Ctrl+Alt+S`，支持矩形、圆形、箭头、画笔、文字与马赛克；工具栏支持一步「识别文字」与「贴图」，`Enter` 完成，`Esc` 取消 |
| 图片编辑 | 长按图片或右键「编辑」；支持裁剪、旋转、翻转、调色、滤镜、标注、马赛克 / 模糊打码与框选清除，支持 1:1 原图查看、按住对比原图及 `Ctrl+C`/`Ctrl+V`/`Delete`/`Ctrl+Z` 快捷键；点击「完成」保存并自动复制 |
| 桌面贴图 | 单击夹子或截图后点「贴图」即可钉在桌面；滚轮缩放、`Ctrl+滚轮` 调透明度（30%–100%）、右键可复制 / 识别文字 / 编辑 / 挂回 |
| 显示／收起绳子 | 默认 `Ctrl+Alt+T`；也可将鼠标移到屏幕顶边展开，触发范围与停留时间可在设置中调整 |
| 自定义快捷键 | 设置中修改后立即生效，快捷键冲突时会自动提示并保留原设置 |
| 收集开关 | 图片和文字独立开关；关闭收集不会删除已有内容，也可随时从托盘「添加图片」 |
| 外观与多屏 | 五套绳子主题，支持浅色、深色或跟随系统，可固定屏幕或跟随鼠标 |

## 快速开始

1. 从 [Releases](https://github.com/lurrrrrr/PickSnap/releases/latest) 下载 `PickSnap-2.1.6-windows-x64.zip`，**完整解压**。
2. 双击 `Install.cmd`，自动安装到 `%LOCALAPPDATA%\Programs\PickSnap` 并创建桌面快捷方式（无需管理员权限）。
3. 截一张图，将鼠标移到屏幕顶边，单击图片即可复制使用。

**运行环境：** Windows 10 / 11 x64、.NET Framework 4.8。内置图片编辑器需要 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)（区域截图自带标注不依赖 WebView2）。

## 收集、保留和清理

- **自动收集**：开启图片收集后，系统截图和复制的图片会自动上绳；使用 Windows 自带截图工具编辑并复制后，会自动更新原卡片。文字收集可按需单独开启。
- **放进篮子**：只取消绳上展示，不删除文件。绳子满时较早的图片会自动退回篮子。
- **移到回收站**：将 PickSnap 保存的图片副本移入 Windows 回收站并移除记录。
- **七天旧图清理**：默认开启，超过七天未修改的收集副本会自动移入回收站。需要长期保存的图片请关闭该开关或另存副本。
- **文字保留**：最多保存 100 条（最多可置顶 50 条常驻便签），支持撤销与重做删除。

## 更新与卸载

- **更新**：在「设置 → 更新与卸载」中检查新版本，点击「更新并重启」即可自动下载安装，原有图片、文字与设置全部保留。
- **卸载**：可在同一页面或 Windows 应用列表中卸载；默认保留图片、文字与设置以便重装恢复，勾选删除数据后会彻底清除。

## 数据与隐私

图片、文字和设置全部保存在本地程序目录中，不上传任何收集内容（仅检查更新时访问 GitHub Releases）：

```text
data/
├── Captures/        收集的图片副本
├── state.json       设置与文字记录
└── state.json.bak   配置备份
```

## 来源与许可

PickSnap 在 [Tendedero](https://github.com/alejandrobujan/tendedero) 和 [PicRope](https://github.com/Renly1994/PicRope) 的基础上开发，感谢 Alejandro Buján、Renly1994 及上游贡献者。

使用独立名称与图标，遵循仓库 [LICENSE](LICENSE)；来源与第三方组件声明见 [NOTICE](NOTICE)。
