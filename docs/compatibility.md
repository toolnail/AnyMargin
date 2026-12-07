# Windows compatibility matrix

Statuses describe observed end-to-end behavior for a specific reader build. Recognition rules alone do not establish compatibility.

| Reader | Window detection | Sidebar docking | Automatic selection | UI Automation | Clipboard fallback | Selected context | Screenshot capture | Window sync |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Drawboard PDF | Supported | Supported | Not Tested | Not Tested | Supported | Supported | Unsupported | Not Tested |
| Adobe Acrobat Reader | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Unsupported | Not Tested |
| Adobe Acrobat Pro | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Unsupported | Not Tested |
| Foxit PDF Reader | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Unsupported | Not Tested |
| Foxit PDF Editor | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Unsupported | Not Tested |
| PDF-XChange Editor | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Unsupported | Not Tested |
| SumatraPDF | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Unsupported | Not Tested |
| UPDF | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Unsupported | Not Tested |
| Microsoft Edge PDF Reader | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Unsupported | Not Tested |
| Google Chrome PDF Reader | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Not Tested | Unsupported | Not Tested |
| WPF synthetic reader fixture | Supported | Supported | Not Tested | Supported | Partially Supported | Not Tested | Unsupported | Supported |

**Supported** means the listed interaction passed in a recorded test. **Partially Supported** means that a path or prerequisite was verified and a related path remains pending. **Unsupported** means the feature is absent or known to be unavailable. **Not Tested** means no conclusive result exists for that cell.

## Latest live recording

In **0.5.2**, a user selected a sentence in a PDF open in Drawboard PDF on Windows and pressed the physical **Alt+C** shortcut. The sentence appeared once in the signed-in ChatGPT temporary chat beside the document. The message stayed in the composer. No file was attached. The [recording credits](media/credits.md) identify the paper.

This run verifies that reader and chat combination. The earlier version notes below describe the results at the time of each test.

## Local run

Windows x64 build **26200**, one display at 1920 × 1080. The separate WPF fixture verified a real top-level window binding, docking, following a move, minimizing and restoring, collapsing and expanding, and reading the selected text via cross-process UI Automation. The clipboard with unsupported formats was left unchanged. The successful plain-text fallback and Windows shortcut registration could not be confirmed in this run. Windows reported access denied for global shortcut registration. The settings, layout calculations, recognition, and draft composition are covered by unit tests.

Version 0.2.2 verified exact equality of the two visible DWM seam coordinates after resizing from either side, with a fixed outer workspace width. A separate foreground window could cover all three workspace surfaces, and activating either pane brought both panes back together. Host caption geometry, temporary window clipping, and restoration were verified using native fixtures. WebView2 rendered a local test document in the application. The visual result in Drawboard and live ChatGPT sign-in remain to be verified.

Drawboard PDF was present, and Acrobat executables reported **19.8.20071.303822**. A test Acrobat process created a native window, but a selectable synthetic document could not be confirmed there. No eligible Foxit installation was found. None of these three observations establishes real reader selection or docking support.

Version 0.3.2 identified Drawboard's separate Windows-hosted button strip through read-only window metadata. Native fixture windows verified hiding and restoring the strip and the standard Window close button. The capture handler appended a cross-process accessibility selection to an existing draft in an offline WebView2 composer. Tests cloned synthetic registered clipboard bytes and confirmed protected clipboard data stayed in place. Windows denied global shortcut registration and a private clipboard test session, leaving the physical shortcut and the live clipboard copy-and-restore unverified in this environment.

Version 0.4.0 verified reused editor windows, synthetic Markdown, DOCX and PPTX extraction, structured draft insertion, and file attachment in separate offline WebView2 fixtures for ChatGPT, DeepSeek, Claude and Gemini. Live sign-in, file processing by the provider, physical Alt+C registration, and a full Drawboard clipboard transaction remain unverified on this test desktop.

Version 0.4.1 measured the active Gemini editor's Chinese accessibility label in a running workspace. A separate synthetic reader on Windows verified real Ctrl+C, previous clipboard restoration, and insertion into an offline Gemini draft with that editor label. Offline browser tests also verified trusted input when the composer rejects simulated paste. The real signed-in conversation was not edited during validation.

Version 0.5.0 was tested with a Windows Store Drawboard PDF window and a signed-in ChatGPT page. The sidebar button and a separate Alt+C test each placed the selected two-word phrase into an empty composer exactly once. Both edits were undone. No message or file was sent in this live test. Other provider editors and attachment handling were tested using local WebView2 fixtures.

## Matrix test procedure

1. Use an unlocked desktop and a synthetic, text-based PDF. Record the OS build, reader version, monitor count and scale, and input device.
2. Start with the reader closed. Select the installed reader in the startup picker and verify it opens before the login pane appears. Repeat with an already-open reader. Check that unrelated windows do not supply selections.
3. Check that the native title bar and tabs are fully visible beneath the shared bar. Switch between two documents in a tabbed native reader and verify that the sidebar stays docked. In both themes, inspect the top and right edges of the docked reader for a bright outline. Resize from either side and verify the total width is held. Move the workspace, maximize, minimize, restore, collapse, and expand. Rebind a different reader and check that the first reader’s original frame returns. Repeat between monitors at 100% and 150% or higher.
4. Select a word by mouse, a sentence by keyboard, and a passage by pen where available. Check the local preview when automatic selection is enabled. Use the shortcut for two consecutive passages. Check their order, verify each appears once, and repeat with an empty selection.
5. Test the fallback with an empty clipboard and disposable text, rich text and images. Confirm the previous clipboard is restored, a new independent clipboard write wins, and unsupported formats skip capture. Run `scripts/test.ps1 -Desktop -Clipboard` for the separate fixture.
6. In English and Chinese, check that each provider's logo appears above one **Sign in** or **登录** button. Verify that the document bar fits the narrow pane and has no selection button. With your own test account, check sign-in persistence. Leave a draft in the ChatGPT composer, select text in the reader, and verify that the configured hotkey appends the text and leaves it for review. Collapse the pane using the divider and check that the title-bar toggle restores the same session and prior width.
7. Use Settings to change or disable a shortcut. Verify that closing the app frees the shortcut and stops selection monitoring. For screenshot capture, record Unsupported in the current version.
8. Use two disposable documents in one directory. Check the filename menu, select the other document and verify that browsing alone leaves the website untouched. Attach only the selected file to a test conversation. Confirm the correct attachment appears and the editable prompt appears once. Check that the draft stays unsent. Repeat with a blank prompt.
9. Switch provider and start a fresh conversation. Check that both remain empty until you explicitly add context. Repeat the insertion and attachment checks on each provider you intend to list as supported. Record provider rejection and upload completion separately from file selection.
