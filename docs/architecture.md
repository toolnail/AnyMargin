# Architecture

| Module | Responsibility |
| --- | --- |
| DocumentFile / ReaderAdapters / ReaderLauncher | Document and editor identity, Windows file association, installed application discovery, and reuse of open windows |
| Docking / Layout | Win32 events, a monitor-aware shared title bar and two-pane layout, coordinated reader and sidebar state |
| Selection / SelectionGesture | A dedicated MTA UI Automation worker and foreground-only drag detection |
| ClipboardTransfer | Clipboard snapshot, scoped copy, stale-data checks and restoration |
| ChatProvider / ChatHost / ChatComposer | Official routes, isolated WebView2 sign-in profiles, provider switching, and verified draft insertion |
| DocumentText / ChatAttachment | Bounded local extraction and explicit attachment to the current site's composer |
| MainWindow / DocumentBar / Hotkeys | WPF workspace, shared title bar, document bar, selection preview, notification-area controls and keyboard shortcuts |
| Settings / Startup | Atomic settings file updates and opt-in per-user startup |

The startup picker completes before the main window is created. It can open a document with the registered Windows application, launch a desktop reader, or activate Drawboard through the Windows application activation API. The launcher watches for a matching top-level window and reuses it when appropriate.

The workspace lays out the native reader and right pane beneath a common title bar. Layout uses one workspace rectangle and one common seam. DWM frame bounds compensate for invisible Win32 resize margins. On supported Windows versions, the workspace hides the reader's system border while docked and restores its previous setting on release. When the Drawboard host exposes its own separate caption strip, the workspace clips that strip while attached and restores the prior window region on release. Each reader keeps its document rendering and tools. Switching the left pane retains the right pane and its browser session.

When a pane or the shared title bar becomes the foreground window, the other workspace surfaces move with it within the normal window band. Unrelated foreground events leave the workspace in its existing order and preserve the reader's own window preferences.

The WPF dispatcher drives layout. A separate UI Automation thread reads selection ranges after checking reader identity and foreground eligibility. A selection is capped at 10,000 UTF-16 code units.

Official AI sites run inside WebView2. The browser stores separate sign-in profiles under the local settings directory. ChatGPT keeps its existing default profile. Before editing a draft or handing a confirmed file to the website, the workspace checks the active provider, conversation URL, and visible composer. Credentials, browser storage and service replies remain under the site's control.

The document bar separates local file choice from the handoff to the selected provider. Its file menu uses a known directory to show related files. The attachment action uses the chosen saved file and prepares the configured background prompt. The website controls upload processing and the user sends the message. Switching providers leaves previous attachments in their original conversations.

For reader theme matching, a background worker samples a small set of visible toolbar colors while the bound reader is active. The UI applies the result to its WPF chrome and the WebView2 profile color scheme. The PDF reader's theme settings stay app-specific. Drag detection samples button transitions in the bound reader, so Windows does not have to wait for the workspace to handle every pointer move.

## References

- [Microsoft's WPF WebView2 guide](https://learn.microsoft.com/en-us/microsoft-edge/webview2/get-started/wpf)
- [Microsoft UI Automation selection patterns](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-implementingtextandtextrange)
- [OpenAI ChatGPT sign-in help](https://help.openai.com/en/articles/7426629-why-cant-i-log-in-to-chatgpt)
- [OpenAI Terms of Use](https://openai.com/policies/terms-of-use/)
