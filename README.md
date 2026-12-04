# AnyMargin

**A universal AI sidebar for the document readers and editors you already use.**

[简体中文](README.zh-CN.md) · [Download for Windows](https://github.com/toolnail/AnyMargin/releases/latest) · [Watch the demo](https://raw.githubusercontent.com/toolnail/AnyMargin/main/assets/AnyMargin.mp4) · [Install](#install) · [Compatibility](docs/compatibility.md) · [Related tools](docs/related-tools.md)

AnyMargin brings **ChatGPT, Claude, Gemini or DeepSeek** alongside an open document on Windows. Keep your reader, annotations and editing tools. There’s no need to import your library or install a separate plugin for each app.

Select a passage in a PDF and press **Alt+C** to add it to the chat draft. Switch to your manuscript in another editor and use the same shortcut. Review the text, add your question and send when ready.

![A selection from a published paper appears in the ChatGPT draft beside it](docs/media/selection-to-draft.gif)

*From selection to draft in one shortcut. The message stays unsent.* [Full-size screenshot](docs/media/selection-to-draft.png) · [Paper and recording credits](docs/media/credits.md)

## Reading and writing

- **Keep the source in view.** Drag the divider to resize both panes together. Hide the sidebar to read at full width, then reopen it to continue the conversation.
- **Quote several passages.** Each press of **Alt+C** appends the selection to the same draft. For example, quote a paper's assumptions and conclusions together in one question.
- **Attach the full document.** Use **Attach to…** to add the saved file and an editable prompt to the chat. The filename menu also lists related files in the same folder.

## How it compares

| Tool | Its main job | With AnyMargin |
| --- | --- | --- |
| [PDFMathTranslate](https://github.com/PDFMathTranslate/PDFMathTranslate) | Translate a whole paper and produce a PDF that preserves the layout. | Keep the original open and work through tricky passages one question at a time. |
| [VS Code Chat](https://code.visualstudio.com/docs/agents/run/chat-view) / [Zotero MarginMind](https://github.com/vvvastrong/MarginMind) | Bring AI into a VS Code or Zotero workspace. | Dock the sidebar to a document window of your choice. Use the same shortcut when you switch to another compatible reader or editor. |
| [Noi](https://github.com/lencx/Noi) / [FancyZones](https://learn.microsoft.com/en-us/windows/powertoys/fancyzones) | Gather AI websites in a workspace or arrange Windows desktop apps. | Pair the reader and chat as a workspace and carry selections or saved files into the open conversation. |

See the [full comparison and sources](docs/related-tools.md) for other tools that work across apps, including [LLM-for-X](https://arxiv.org/html/2407.21593v1).

## Install

Choose the Windows x64 portable ZIP or MSI on the [Releases page](https://github.com/toolnail/AnyMargin/releases/latest). Extract the full ZIP before running `AnyMargin.exe`. Requires Windows 10 22H2 or Windows 11, .NET Framework 4.8 or later, and the WebView2 Runtime. Current builds are unsigned. [Installation, upgrades and SHA-256 checksums](docs/installation.md)

**Upgrading from an earlier version?** Save your drafts and exit the old app from the system tray first. See [how AnyMargin reuses settings and browser profiles](docs/installation.md#settings-and-sign-in-profiles).

## Start reading

1. **Choose a window.** Pick an open reader or editor, or use **Open document** to open the file in your Windows default app.
2. **Choose an AI.** Sign in to the provider's website in the sidebar with your existing account.
3. **Ask a question.** Select text and press **Alt+C**, or click **Attach to…** for the saved file. If AnyMargin only finds the filename, use the filename menu to locate it once.

| Default shortcut | Action |
| --- | --- |
| **Alt+C** | Append the selection to the AI draft |
| **Alt+T / Alt+E / Alt+W** | Add the selection with a translation, explanation or terminology prompt |
| **Alt+G** | Hide or restore the sidebar |

Choose English or Simplified Chinese, light or dark themes, and your own shortcuts. [User guide](docs/user-guide.md)

## Compatibility and privacy

Docking and text selection vary by app. Scanned PDFs need text recognition first. The recording shows **Alt+C** in a signed-in ChatGPT session. Offline tests cover draft insertion and attachments for all four providers. [Compatibility results](docs/compatibility.md) · [Troubleshooting](docs/troubleshooting.md)

Selecting text alone does not upload it. The provider can see text after it is added to its draft. **Clicking Attach may start an upload immediately.** You decide when to send the message. [Security and privacy](SECURITY.md)

## Contribute

AnyMargin uses C#, WPF and WebView2 and is available under the MIT License. Reproducible reader compatibility reports are welcome. [Architecture](docs/architecture.md) · [Contributing](CONTRIBUTING.md) · [Roadmap](ROADMAP.md) · [License](LICENSE)

AnyMargin is independent of the reader and AI providers named here. [Third-party notices](THIRD-PARTY-NOTICES.md)
