---
name: novel-reader
description: 当用户要求打开或关闭余页的 Windows 小说阅读条时使用。
---

从本技能目录定位 ../../reader.ps1，在本机 PowerShell 执行。打开使用 -Action Start，退出使用 -Action Stop。脚本会构建和启动独立的透明窗口，需要 .NET 10 SDK。只报告启动结果，正文直接在窗口内显示。
