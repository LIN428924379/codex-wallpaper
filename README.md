# CodexWallpaper

一个非官方的 Windows 工具，把本地图片、视频和 Wallpaper Engine 工坊壁纸显示在 Codex 窗口下方。

<img src="docs/effect.jpg" alt="壁纸显示在 Codex 窗口背后的实际效果" width="860">

<img src="docs/settings.png" alt="CodexWallpaper 设置窗口" width="596">

## 系统要求

- 64 位 Windows 10 / 11（使用系统自带的 .NET Framework 和 WPF，**无需安装任何运行库**）
- Codex 桌面版（Microsoft Store 版本）
- Wallpaper Engine **可选**，只有使用工坊场景或视频时才需要

## 使用

运行 `CodexWallpaper.exe`，点击 **打开本地文件** 或 **Wallpaper Engine 工坊** 选择壁纸，再点击 **应用壁纸**。

首次运行不会改动任何东西。工具的设置保存在 `%LOCALAPPDATA%\CodexWallpaper\settings.json`。

| 来源 | 使用方式 |
| --- | --- |
| 本地图片 | JPG、PNG、BMP |
| 本地视频 | MP4、M4V、WMV，默认静音无缝循环，推荐 H.264 |
| Wallpaper Engine 视频 | 浏览工坊列表，或手动选项目里的 `project.json` |
| Wallpaper Engine 场景 | 需先启动 Wallpaper Engine，构图由 WE 控制 |

## 画面调节

- **壁纸显示强度**：界面里的相对档位，最高档的壁纸约占合成画面的 44%。
- **壁纸提亮**：独立调整壁纸画面，默认 +8。0 为壁纸原始亮度。场景通过 Wallpaper Engine 调整，图片和视频走本地像素处理。
- **壁纸压暗**：只压暗壁纸，默认 0%。0% 时直接显示壁纸。
- **壁纸音量**：控制壁纸自带的声音，0 为静音。视频走 WPF 音量，场景通过 WE 的属性通道下发。
- **等比铺满 / 完整显示**：前者裁掉超出部分，后者保留全部画面。仅对图片和视频有效。

## 壁纸选项

Wallpaper Engine 项目可以在 `project.json` 里声明自己的可调项（鼠标视差、小组件、天气、颜色开关等）。工具会读取当前壁纸的 `general.properties`，**按真实声明生成对应控件**：

- `bool` → 复选框
- `slider` → 滑块
- `combo` → 下拉框

改动通过 `wallpaper64.exe -control applyProperties` **实时下发**，不需要重启 Wallpaper Engine，也不会重载壁纸。属性数量因壁纸而异，有些壁纸没有任何可调项，此时面板自动隐藏。

## 播放控制

- **暂停 / 播放**：
  - **视频壁纸**：用 `MediaElement.Pause()` 冻结在当前帧。
  - **场景壁纸**：Wallpaper Engine 的 `-control pause` 只对显示器壁纸生效，管不到 `-playInWindow` 的窗口，所以改为**抓取当前画面（`PrintWindow`）生成静态图，再隐藏活动的场景窗口**，视觉上完全定格，恢复时秒回。
- **停止并恢复**：停用壁纸，Codex 恢复为完全不透明。
- 关闭设置窗口后工具留在托盘继续运行，双击托盘图标可重新打开。
- **窗口可自由调整大小**（最小 500×520），尺寸会写进配置，下次启动还原。

## 图片预览自动降背景

在 Codex 里打开图片预览时，图片会被窗口透明度一起冲淡。工具会**自动把壁纸强度压到最低**，退出预览后恢复你原本的档位，滑块数值不变。

判定方式是读取 Codex **自身渲染**的画面（`PrintWindow`，不受窗口透明度影响）并统计中央区域的颜色数，用自适应基线判断是否进入图片视图。按 `Ctrl + Alt + W` 也可以手动切换。

## 已知限制

- 工具通过 Windows 的窗口透明度实现，因此 **Codex 的文字、侧栏和标题栏都会一起参与混合**，无法只让内容不透明。这是整窗 alpha 的固有限制。
- 只识别 **Microsoft Store 版本的 Codex**（进程路径包含 `OpenAI.Codex_`）。
- 壁纸按 Codex 主窗口边缘裁剪；窗口最小化、隐藏到托盘或切到其他虚拟桌面时会隐藏壁纸，本地视频会暂停。
- 视频改用 `MediaEnded` 循环以支持暂停，**每次循环会掉约 16ms 的一帧**；无缝循环需要 `MediaTimeline`，而它无法暂停，两者不可兼得。

## 异常恢复

若工具被强制结束（任务管理器、崩溃、断电），Codex 窗口会停留在半透明状态。**下次启动时会自动检测并还原**：只还原透明度落在自身档位范围内的窗口，不会改动 Codex 自己设置的透明效果。同时会清理被强杀时残留的 Wallpaper Engine 场景窗口。

## 从源码构建

在 64 位 Windows 的 PowerShell 中运行：

```powershell
.\Build.ps1
```

版本号唯一来源是 `AppInfo.cs`，脚本会读取它并产出 `CodexWallpaper-v<版本>.exe`。

图标由 `MakeIconFromImage.py` 生成（需要 Pillow），把一张带黑底的正方形图转成多尺寸 ICO。

## 致谢

Wallpaper Engine 视频与场景的分类方式参考了 [DSH Wallpaper Engine](https://github.com/elysia395/dsh-wallpaper-engine)。

[Codex 外观设置](https://learn.chatgpt.com/docs/app/settings#appearance) · [Wallpaper Engine CLI 文档](https://help.wallpaperengine.io/en/functionality/cli.html)
