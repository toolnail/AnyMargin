# Security and privacy

## Private reporting

Use the repository’s **Security → Report a vulnerability** form when available. Maintainers should enable private vulnerability reporting before publishing. If the form is disabled, use a maintainer’s published private contact route. Avoid opening a public issue containing exploit details, personal documents, or credentials.

Provide the version, Windows build, relevant reader version, a short description, and reproducible steps with synthetic data.

## Data and permission boundaries

- Capture is restricted to a window you explicitly bind. It runs with your standard Windows permissions.
- The local selection preview stays in memory. Settings and the prior settings backup can contain user-defined prompt templates and shortcuts, language and theme, local geometry, and feature switches.
- The insert shortcut targets the current AI's visible composer after checking the official origin and current page in WebView2. It appends plain text to a draft and leaves sending to the user.
- The document bar lists nearby files locally. Verify the displayed file and destination before clicking the attachment button. This hands the selected saved file to the current official website, which may upload it immediately. The configured background prompt goes into the draft. Adding document text instead extracts supported text locally and places it in the draft.
- The provider can process or store draft text and attachments before you send a message. Clearing a draft does not guarantee deletion from the service. Switching providers leaves each conversation under its original site's policies.
- Theme matching samples a small set of visible toolbar colors while the reader is foreground. It works on color votes and stores no screen images.
- WebView2 and each website handle networking and authentication. The embedded providers use separate local browser profiles. The application reads no cookies, password fields, credentials, session tokens, or browser storage.
- A reader’s own Ctrl+C behavior and other programs or clipboard managers have their own handling. An external clipboard manager may retain copied text even after the original clipboard is restored.
- The clipboard fallback snapshots supported formats and checks the owner and update sequence before restoring. Some data tied to a live provider cannot be preserved, so capture skips it.
- Store Drawboard can copy through the shared Windows clipboard service. For explicit capture only, the workspace accepts a fresh service update within 850 ms while the same Drawboard package stays in front. This timing check cannot prove which app wrote a simultaneous broker update. Avoid concurrent copying and check drafts before sending.
- If only a filename is available, opening the file picker can use a matching Windows Recent shortcut to suggest a folder. Confirm the file locally. Neighboring filenames stay on your computer.
- The project uses WPF, Win32, and the Microsoft WebView2 SDK. The packaged assemblies and loader are listed in [third-party notices](THIRD-PARTY-NOTICES.md). The application icon is original project artwork.
