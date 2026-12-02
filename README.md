# 余页 · IdlePage for Codex

用于 Windows Codex 桌面端的小说阅读条。透明无边框窗口跟随前台 Codex，收起时只显示一条 10 × 2 的灰线。可浏览本机缓存的小说书架、目录和正文，也内置了一本短篇样例。

## 开始阅读

需要 Windows 和 .NET 10 SDK。在仓库根目录运行：

```powershell
.\plugins\idlepage-reader\reader.ps1
```

标记默认贴在聊天输入框左上方。窗口缩放、侧栏宽度变化或输入框增高时，标记跟随输入框外框移动。当前页面没有可识别的输入框时，标记暂时隐藏。鼠标在标记附近停留约 0.2 秒显示正文。在短横标识或正文上向下滚动看下一页，向上看上一页。收起时直接在标识上滚动，正文会展开并按该方向翻页。点击文字切换固定阅读，再点一次解除。普通悬停阅读时，鼠标移出正文区域即收起；固定阅读或打开菜单时保持展开。切换到其他应用时自动隐藏，返回 Codex 后从标记恢复。阅读位置会保存在本机。

Codex 在前台时按 Ctrl+Alt+H 可完全隐藏或恢复标记。结束预览可运行：

```powershell
.\plugins\idlepage-reader\reader.ps1 -Action Stop
```

右键短横标识或展开的阅读区，打开跟随输入框的半透明菜单。

- **书架**支持搜索书名。选书后进入按卷排列的目录，可搜章节名、序号和卷名。有书签时，第一项“继续阅读”恢复到上次读到的文字。点其他章节从章首开始。
- **当前书目录**直接打开在读书籍的目录。列表内滚轮只滚动列表。按 Esc 或点击其他窗口收起面板。
- **阅读样式…**支持预览正文宽度（160–900 DIP）、行数（1–6）、字号及文字透明度。点“完成”保存，“取消”或 Esc 撤销预览。

当前版本只读标准 VS Code 用户目录 `%APPDATA%\Code\User\globalStorage\myosotis0v0.idle-page\reading-cache`。可离线阅读已缓存的章节；缺少目录或正文时面板会提示。全新安装可用内置样例试读。在线书架同步、登录和章节预取属于后续的浏览器接入阶段。

Codex 版的书签和样式独立保存在 `%LOCALAPPDATA%\IdlePage-Codex\prototype`。在 `settings.json` 修改 `ToggleKey` 后，重启阅读条即可使用新快捷键。`FollowComposer` 默认开启，旧配置也会自动启用。需要手动摆放时设为 `false`，再用 `AnchorX` 和 `AnchorY` 指定窗口内相对位置（0–1）。

## 本地插件入口

仓库附带本地 marketplace 和小说阅读技能。在仓库根目录执行 `codex plugin marketplace add .`，再执行 `codex plugin add idlepage-reader@idlepage-local`。在可使用该插件的 Codex 会话里说「打开余页阅读条」或「关闭余页阅读条」即可。也可以直接使用上面的脚本。
