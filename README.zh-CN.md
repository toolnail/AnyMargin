# AnyMargin

**A universal AI sidebar for the document readers and editors you already use.**

**让你常用的文档阅读器和编辑器，共用一个 AI 侧栏。**

[English](README.md)

AnyMargin 可以把 **ChatGPT、Claude、Gemini 或 DeepSeek** 放在已打开的 Windows 文档窗口旁。你可以继续用原来的软件阅读、批注和编辑，无需迁移文档，也无需给每个应用单独安装插件。

## 下载安装

**[下载 AnyMargin Windows 安装包](https://github.com/toolnail/AnyMargin/releases/latest/download/AnyMargin-Setup.msi)**

双击下载的 `AnyMargin-Setup.msi`，安装完成后点 **Finish**，然后从 Windows 开始菜单打开 **AnyMargin**。支持 Windows 10 22H2 或 Windows 11（x64），需要 .NET Framework 4.8 和 WebView2。

## 操作演示

在常用的阅读器或编辑器里选中文字，按 **Alt+C**，原文就会出现在旁边的 AI 输入框里。核对后补上问题，再发送。

![选中论文中的一句话，原文出现在右侧 ChatGPT 网页的输入框里](docs/media/selection-to-draft.gif)

*实录中，选中的原文已加入 ChatGPT 草稿，消息未发送。* [查看高清截图](docs/media/selection-to-draft.png) · [论文来源与录制说明](docs/media/credits.md)

## 阅读与写作

- **对照原文。** 拖动分隔线，两栏宽度一起调整。收起侧栏可全宽阅读，再展开就能继续对话。
- **引用多段文字。** 每按一次 **Alt+C**，就把选中的文字追加到当前草稿。可以把论文里的假设和结论放在一起提问。
- **附上完整文档。** 点击 **附加到…**，即可添加已保存的文件和可编辑的背景提示词。也可以从文件名菜单选择同一文件夹里的其他文档。

## 和已有工具有什么区别

| 你可能用过 | 它的主要用途 | AnyMargin 的做法 |
| --- | --- | --- |
| [PDFMathTranslate](https://github.com/PDFMathTranslate/PDFMathTranslate) | 翻译整份论文并生成保留排版的 PDF。 | 原文一直开着。选中实际卡住的段落，当场解释、追问，再回到原文核对。 |
| [VS Code Chat](https://code.visualstudio.com/docs/agents/run/chat-view) / [Zotero MarginMind](https://github.com/vvvastrong/MarginMind) | 在 VS Code 或 Zotero 的工作区里使用 AI。 | 侧栏跟随你选择的文档窗口。换到另一个兼容的阅读器或编辑器，仍能用同一个快捷键引用原文。 |
| [Noi](https://github.com/lencx/Noi) / [FancyZones](https://learn.microsoft.com/en-us/windows/powertoys/fancyzones) | 集中使用多个 AI 网站，或把窗口排进桌面布局。 | 把文档窗口和 AI 侧栏配成一组，并把选区或已保存的文件带进当前对话。 |

关于 [LLM-for-X](https://arxiv.org/html/2407.21593v1) 等跨应用划词工具，见[完整对比与来源](docs/related-tools.md#中文)。

## 开始使用

1. **选窗口。** 在 AnyMargin 里选择已打开的阅读器或编辑器，也可以点击 **打开文档**，让 Windows 用默认应用打开文件。
2. **选 AI。** 在侧栏选择服务，用已有账号登录其官网。
3. **问原文。** 选中文字后按 **Alt+C**，或点击底部的 **附加到…**。如果只识别到了文件名，先点文件名确认原文件位置。

| 默认快捷键 | 操作 |
| --- | --- |
| **Alt+C** | 把选中文字加入 AI 草稿 |
| **Alt+T / Alt+E / Alt+W** | 将选段连同翻译、解释或术语提示词加入草稿 |
| **Alt+G** | 收起或恢复侧栏 |

支持中英文、深浅主题和自定义快捷键。[使用指南](docs/user-guide.md)

## 兼容性与隐私

不同应用对窗口停靠和文字选取的支持有所差异。扫描版 PDF 需先识别文字。上方实录展示了 **Alt+C** 在 ChatGPT 网页中的效果。四家服务的草稿和附件操作均另有离线测试。[兼容性实测](docs/compatibility.md) · [故障排查](docs/troubleshooting.md)

选中文本本身不会上传。按快捷键后，AI 网站可以读取已写入其输入框的文字。**点击附加可能立即开始上传文件。** 发送对话由你确认。[安全与隐私](SECURITY.md)

## 参与项目

项目使用 C#、WPF 和 WebView2，按 MIT 许可证发布。欢迎提供可复现的阅读器兼容性反馈。[架构](docs/architecture.md) · [开发与贡献](CONTRIBUTING.md) · [路线图](ROADMAP.md) · [许可证](LICENSE)

AnyMargin 独立开发，与所列阅读器和 AI 服务厂商无官方从属关系。[第三方声明](THIRD-PARTY-NOTICES.md)
