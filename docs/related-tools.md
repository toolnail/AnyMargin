# Related tools and workflows

[中文](#中文) · [Compatibility and verification](compatibility.md)

## The workflow in this project

1. Bind an open Windows reader or editor. Its document, annotations and tools stay with that application. The workspace shares a title bar and a resizable split across the reader and AI panes.
2. Press **Alt+C** from the bound reader to append a selection to the official AI site's editable composer. Collect multiple passages in one draft and send the question when ready.
3. When needed, attach the current saved document or choose another file from its folder. An optional context prompt accompanies the file. Attachment can start the site's upload immediately.

The sidebar embeds the provider's official website. Built-in web chat uses the provider's account and requires no API key in the workspace. If the reader exposes only a filename, confirm the file location before using the document controls. Recognition rules and provider integrations have different levels of verification. The README shows a live selection transfer into ChatGPT. The four provider routes were tested with offline web fixtures for draft insertion and attachment.

## Where the workflows overlap

Reviewed on **2026-12-04** using public repositories, product documentation and research papers. The review looked for an existing Windows reader as the source, a persistent coordinated split, direct selection insertion into the AI site's own draft, and saved-document attachment from the same workspace. It found prior work on each of these ideas and no documented match for all four in this set. Third-party features are taken from the primary sources below. GitHub stars show repository visibility at the time of the review.

| Tool | What it is designed for | Where the workflows differ | Source |
| --- | --- | --- | --- |
| LLM-for-X | Cross-app text selection, a system-wide shortcut and a prompt popup backed by web chat or APIs. The authors evaluated reading in Acrobat. | The popup previews responses and can paste them back into the app. This project keeps a persistent reader split and uses the website's own draft and attachment controls. | [Paper, §2–4](https://arxiv.org/html/2407.21593v1) |
| Zotero AI Sidebar | Paper and selection Q&A in Zotero, browser-backed chat, attachments and an optional floating desktop workspace. | Its source of documents, selections and citations is Zotero. This project can bind supported Windows reader windows independently of a Zotero library. | [Repository](https://github.com/xuhan-rgb/zotero-ai-sidebar) |
| Zotero MarginMind | AI chat, selection actions and PDF annotations in Zotero. | MarginMind reads items from the Zotero library. This project adds a sidebar beside the Windows reader window the user already has open. | [Repository](https://github.com/vvvastrong/MarginMind) |
| VS Code Chat | AI chat beside code and files open in the VS Code workspace. | VS Code Chat works with the files and tools in its workspace. This project runs as a separate Windows app and can pair with an existing reader or editor window. | [VS Code documentation](https://code.visualstudio.com/docs/agents/run/chat-view) |
| Noi · 9.1k★ | A browser workspace with isolated sessions, prompt management and side-by-side windows. | The overlap is multi-site chat and window layout. This project's document workflow starts at a bound native reader and carries its selection or saved file into the site. | [Repository](https://github.com/lencx/Noi) |
| Cherry Studio · 54.1k★ | Multi-model desktop chat, agents, local knowledge bases, document processing and quick text tools. | Cherry Studio offers a broader AI workbench. This project's chat takes place in the provider's website beside the existing reader. | [Repository](https://github.com/CherryHQ/cherry-studio) |
| Zotero PDF Translate · 12.4k★ | Translation of selected text, annotations and other content within Zotero. | Its main output is a translation within a reference manager. This project puts the selected passage into an open-ended chat draft. | [Repository](https://github.com/windingwind/zotero-pdf-translate) |
| PDFMathTranslate · 38.4k★ | Whole-document translation that preserves the layout of scientific PDFs. | Use it to produce a translated PDF. The workspace is designed for asking successive questions while the original document stays open. | [Repository](https://github.com/PDFMathTranslate/PDFMathTranslate), [EMNLP demo paper](https://aclanthology.org/2025.emnlp-demos.71/) |
| Side Whisper | Windows sidebar to launch and use websites and installed apps. | The documented workflow is centered on opening apps from a rail. This project's sidebar is paired with a specific reader and can transfer its document context. | [Product site](https://sidewhisper.app/) |
| Windowshot | A Windows hotkey that captures a window screenshot and accessible text for use in an AI chat. | Its capture flow favors visual and window-level context. This project appends a selected passage or attaches a saved file while continuing the same conversation beside the reader. | [Repository](https://github.com/ardkyer/windowshot) |
| Acrobat AI Assistant | PDF Q&A with source citations inside Acrobat. | Acrobat provides analysis directly in its own reader. This project's scope is a choice of supported readers and selectable provider websites. | [Adobe help](https://helpx.adobe.com/uk/acrobat/desktop/use-acrobat-ai/generative-ai-features/ai-get-answers.html) |

The broader review also covered selection and OCR utilities, general window layout tools and AI notebooks with uploaded sources. Each is useful for a different part of the workflow. [Pot](https://github.com/pot-app/pot-desktop), [FancyZones](https://learn.microsoft.com/en-us/windows/powertoys/fancyzones), [Gemini Notebook](https://support.google.com/gemininotebook/answer/16215270?co=GENIE.Platform%3DDESKTOP&hl=en)

## 中文

### 工作流程

1. **接上原来的阅读器。** 绑定已打开的 Windows 阅读器或编辑器。文档、标注和原有工具由原应用管理。阅读器与 AI 窗格共用工作台标题栏和可拖动的分隔条。
2. **把选段加入正在写的问题。** 在已绑定的阅读器里按 **Alt+C**，选区追加到 AI 官网的可编辑输入框。可以连续收集几段，整理好问题再发送。
3. **需要时补充全文。** 从文档栏附加当前已保存的文件，或选择同文件夹的其他文档。可自动准备一段可编辑的背景提示词。点击附加时，网站可能立即开始上传。

内置对话使用服务方的网页和账号，无需在工作台填写 API Key。若阅读器只提供文件名，需要先确认文件位置。首页实录展示了选中文字进入 ChatGPT 网页输入框的过程。四家服务的草稿和附件流程通过了离线网页测试。其他阅读器及服务的实测范围见[兼容性矩阵](compatibility.md)。

### 代表项目对比

调研日期为 **2026 年 12 月 4 日**。比对依据为公开仓库、官网文档和研究论文。比较维度为现有 Windows 阅读器接入、两栏持续联动、将选区写入官网草稿、在同一工作台附加本地原文件。在本次查阅的项目中，未发现公开资料描述了完全相同的组合。GitHub Stars 用来显示开源项目的社区关注度。

| 代表项目 | 擅长的场景 | 与本项目的差异 | 来源 |
| --- | --- | --- | --- |
| LLM-for-X | 系统级划词和快捷键，可接 AI 网页或 API，研究中测试了 Acrobat 阅读任务。 | 它通过弹窗展示回答，支持把回答写回原应用。这里将原阅读器和 AI 网页常驻并排，直接在官网草稿里累积选段和附件。 | [论文第 2–4 节](https://arxiv.org/html/2407.21593v1) |
| Zotero AI Sidebar | Zotero 内划词问答、网页模式、文献附件和可浮动的工作区。 | 其文献和选区来自 Zotero。本项目可从受支持的独立 Windows 阅读器取得选区和文档。 | [项目仓库](https://github.com/xuhan-rgb/zotero-ai-sidebar) |
| Zotero MarginMind | 在 Zotero 中边读边聊，支持划词操作，也可把回答保存为 PDF 批注。 | 它读取 Zotero 文献库中的条目。本项目把 AI 侧栏接到用户已经打开的 Windows 阅读器旁。 | [项目仓库](https://github.com/vvvastrong/MarginMind) |
| VS Code Chat | 在 VS Code 内针对当前工作区中的代码和文件进行对话。 | VS Code 对话围绕自己的工作区。本项目独立运行，可以接到已打开的阅读器或编辑器旁。 | [VS Code 文档](https://code.visualstudio.com/docs/agents/run/chat-view) |
| Noi · 9.1k★ | 多个 AI 网站、并排工作区、登录会话隔离与提示词管理。 | 两者都能把多个 AI 网页集中到桌面。本项目从具体的阅读器窗口出发，直接将选区和文档带到对话里。 | [项目仓库](https://github.com/lencx/Noi) |
| Cherry Studio · 54.1k★ | 多模型对话、智能体、知识库、文档处理和划词工具。 | Cherry Studio 更适合统一管理模型与资料。本项目让现有阅读器和 AI 官网形成同一个阅读界面。 | [项目仓库](https://github.com/CherryHQ/cherry-studio) |
| Zotero PDF Translate · 12.4k★ | 在 Zotero 里做选区翻译和批注。 | 适合以 Zotero 作为阅读和文献管理中心。需要对原文反复提问时，本项目可将选段追加到所选 AI 的草稿。 | [项目仓库](https://github.com/windingwind/zotero-pdf-translate) |
| PDFMathTranslate · 38.4k★ | 保留论文排版的全文翻译。 | 适合生成一份译文 PDF。本项目服务于打开原文后提出问题、追问和核对原文的过程。 | [项目仓库](https://github.com/PDFMathTranslate/PDFMathTranslate)、[EMNLP 演示论文](https://aclanthology.org/2025.emnlp-demos.71/) |
| Side Whisper | 用桌面侧栏打开多个网站与 Windows 应用。 | 其公开流程以侧栏应用入口为主。本项目将侧栏绑定到具体阅读器，并从该窗口带入选区或文件。 | [产品主页](https://sidewhisper.app/) |
| Windowshot | 用快捷键抓取窗口截图和可访问文本，供 AI 对话使用。 | 其重点是截取窗口的视觉和文字内容。本项目关注把选段或已保存文件加入阅读器旁的同一个对话。 | [项目仓库](https://github.com/ardkyer/windowshot) |
| Acrobat AI Assistant | 在 Acrobat 中进行 PDF 问答，附来源引用。 | Acrobat 在自己的阅读器中提供分析能力。本项目允许用户搭配受支持的阅读器和不同的 AI 官网。 | [Adobe 文档](https://helpx.adobe.com/uk/acrobat/desktop/use-acrobat-ai/generative-ai-features/ai-get-answers.html) |
