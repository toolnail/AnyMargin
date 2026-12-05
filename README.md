# AnyMargin

**A universal AI sidebar for the document readers and editors you already use.**

[简体中文](README.zh-CN.md)

AnyMargin brings **ChatGPT, Claude, Gemini or DeepSeek** alongside an open document on Windows. Keep your reader, annotations and editing tools. There’s no need to import your library or install a separate plugin for each app.

## Download for Windows

**[Download AnyMargin Portable (.zip)](https://github.com/toolnail/AnyMargin/releases/download/v0.6.4/AnyMargin-0.6.4-win-x64-portable.zip)**

Right-click the ZIP and choose **Extract All**, then open `AnyMargin.exe` in the extracted folder. Requires Windows 10 22H2 or Windows 11 (x64), .NET Framework 4.8 or later, and WebView2.

On a managed network, AnyMargin uses the Windows proxy by default. [Set a proxy for the AI sidebar](docs/troubleshooting.md#proxy-settings).

## See it in action

![A selection from a published paper appears in the ChatGPT draft beside it](docs/media/selection-to-draft.gif)

*From selection to draft in one shortcut. The message stays unsent.* [Full-size screenshot](docs/media/selection-to-draft.png) · [Paper and recording credits](docs/media/credits.md)

## Get started

1. **Choose a document window.** Pick a reader or editor you already have open, or select **Open document** to use your Windows default app.
2. **Sign in to an AI service.** Choose ChatGPT, Claude, Gemini or DeepSeek in the sidebar and sign in with your existing account.
3. **Ask about the document.** Select text and press **Alt+C** to add it to the draft. Do the same with another passage to append it, or use **Attach to…** to add the full file with an editable prompt. Use the filename menu to locate the current file or choose another in the same folder. Review the draft before sending.

Drag the divider and release to resize both panes, or press **Alt+G** to hide or reopen the sidebar. Use **Alt+T**, **Alt+E** or **Alt+W** to add the selection with a translation, explanation or terminology prompt. [User guide](docs/user-guide.md)

## How it compares

| Tool | Its main job | With AnyMargin |
| --- | --- | --- |
| [PDFMathTranslate](https://github.com/PDFMathTranslate/PDFMathTranslate) | Translate a whole paper and produce a PDF that preserves the layout. | Keep the original open and work through tricky passages one question at a time. |
| [VS Code Chat](https://code.visualstudio.com/docs/agents/run/chat-view) / [Zotero MarginMind](https://github.com/vvvastrong/MarginMind) | Bring AI into a VS Code or Zotero workspace. | Dock the sidebar to a document window of your choice. Use the same shortcut when you switch to another compatible reader or editor. |
| [Noi](https://github.com/lencx/Noi) / [FancyZones](https://learn.microsoft.com/en-us/windows/powertoys/fancyzones) | Gather AI websites in a workspace or arrange Windows desktop apps. | Pair the reader and chat as a workspace and carry selections or saved files into the open conversation. |

See the [full comparison and sources](docs/related-tools.md) for other tools that work across apps, including [LLM-for-X](https://arxiv.org/html/2407.21593v1).

## Compatibility and privacy

Docking and text selection vary by app. Scanned PDFs need text recognition first. The recording shows **Alt+C** in a signed-in ChatGPT session. Offline tests cover draft insertion and attachments for all four providers. [Compatibility results](docs/compatibility.md) · [Troubleshooting](docs/troubleshooting.md)

Selecting text alone does not upload it. The provider can see text after it is added to its draft. **Clicking Attach may start an upload immediately.** You decide when to send the message. [Security and privacy](SECURITY.md)

## Contribute

AnyMargin uses C#, WPF and WebView2 and is available under the MIT License. Reproducible reader compatibility reports are welcome. [Architecture](docs/architecture.md) · [Contributing](CONTRIBUTING.md) · [Roadmap](ROADMAP.md) · [License](LICENSE)

AnyMargin is independent of the reader and AI providers named here. [Third-party notices](THIRD-PARTY-NOTICES.md)
