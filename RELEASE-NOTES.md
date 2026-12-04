# AnyMargin v0.6.0

**A universal AI sidebar for the document readers and editors you already use.**

[Watch the 17-second demo](https://raw.githubusercontent.com/toolnail/AnyMargin/v0.6.0/assets/AnyMargin.mp4). The recording shows a passage moving from a PDF into an editable ChatGPT draft.

- **Keep your reader or editor.** Dock ChatGPT, Claude, Gemini or DeepSeek beside a document you already have open. Use your existing account on the provider’s website.
- **Quote a passage.** Select text and press **Alt+C** to add it to the chat draft. Review it, ask a question and send when ready.
- **Share a document.** Attach the saved file or choose another file in its folder. The website may start uploading as soon as you attach it.

### Install or upgrade

Save any drafts and exit the previous version from the notification area. Under **Assets**, choose the Windows x64 MSI or extract the entire portable ZIP and run `AnyMargin.exe`. Update any shortcuts you created yourself. The app looks for existing settings and embedded browser profiles on startup. See `docs/installation.md` in the ZIP for migration details.

Requires Windows 10 22H2 or Windows 11, .NET Framework 4.8 or later and the Microsoft Edge WebView2 Runtime. The Windows builds are unsigned. Check your download against `SHA256SUMS.txt`.

Reader support varies. The live ChatGPT recording predates the rename and uses version 0.5.2. Offline tests cover all four providers. See `docs/compatibility.md` in the ZIP for test details.

## 简体中文

**让你常用的文档阅读器和编辑器，共用一个 AI 侧栏。**

[观看约 17 秒的操作实录](https://raw.githubusercontent.com/toolnail/AnyMargin/v0.6.0/assets/AnyMargin.mp4)，了解如何把论文选区直接加入 ChatGPT 草稿。

- **保留原来的阅读器或编辑器。** 在已打开的文档旁，用现有账号登录 ChatGPT、Claude、Gemini 或 DeepSeek 官网。
- **引用一段文字。** 选中原文，按 **Alt+C** 将它加入对话草稿。补充问题、核对内容后再发送。
- **附上完整文档。** 直接选择当前已保存的文件，或从同一目录中选择其他文件。点击附加后，网站可能立即开始上传。

### 安装与升级

先保存草稿，从系统托盘退出旧版。在 **Assets** 中选择 Windows x64 的 MSI 安装包，或完整解压便携 ZIP 后运行 `AnyMargin.exe`。如果曾自行创建快捷方式，请将其指向新程序。新版启动时会查找原有设置和浏览器配置，迁移规则见 ZIP 内的 `docs/installation.md`。

需要 Windows 10 22H2 或 Windows 11、.NET Framework 4.8 或更新版本，以及 Microsoft Edge WebView2 Runtime。当前构建未签名，可用 `SHA256SUMS.txt` 校验下载文件。

不同阅读器的兼容性有所差异。首页展示了 0.5.2 版将选区写入 ChatGPT 网页草稿的实录。四家服务均有离线测试，详见 ZIP 包内的 `docs/compatibility.md`。
