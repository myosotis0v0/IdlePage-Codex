# 余页 · IdlePage for Codex

用于 Windows Codex 桌面端的小说阅读条。透明无边框窗口跟随前台 Codex，收起时只显示一条 10 × 2 的灰线。当前预览内置四段可翻阅的样例文字。

## 开始阅读

需要 Windows 和 .NET 10 SDK。在仓库根目录运行：

```powershell
.\plugins\idlepage-reader\reader.ps1
```

标记默认贴在聊天输入框左上方。窗口缩放、侧栏宽度变化或输入框增高时，标记跟随输入框外框移动。当前页面没有可识别的输入框时，标记暂时隐藏。鼠标在标记附近停留约 0.2 秒显示正文。移到文字上向下滚动看下一段，向上看上一段。点击文字切换固定阅读，再点一次解除。移开后约 0.36 秒收起。切换到其他应用时自动隐藏，返回 Codex 后从标记恢复。阅读位置会保存在本机。

Codex 在前台时按 Ctrl+Alt+H 可完全隐藏或恢复标记。结束预览可运行：

```powershell
.\plugins\idlepage-reader\reader.ps1 -Action Stop
```

首次启动会创建 `%LOCALAPPDATA%\IdlePage-Codex\prototype\settings.json`。修改后重新启动阅读条即可调整 `TextWidth`（逻辑像素）、`TextOpacity`（0.1–1）和 `ToggleKey`（如 Ctrl+Alt+H，需避开其他程序的注册键）。`FollowComposer` 默认开启，旧配置也会自动启用。需要手动摆放时设为 `false`，再用 `AnchorX` 和 `AnchorY` 指定窗口内相对位置（0–1）。

## 本地插件入口

仓库附带本地 marketplace 和小说阅读技能。在仓库根目录执行 `codex plugin marketplace add .`，再执行 `codex plugin add idlepage-reader@idlepage-local`。在可使用该插件的 Codex 会话里说「打开余页阅读条」或「关闭余页阅读条」即可。也可以直接使用上面的脚本。
