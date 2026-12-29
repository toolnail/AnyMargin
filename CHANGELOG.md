# Changelog

## 0.6.9

- Maximize and restore both panes using the shared title bar button or a double-click.
- Resize the whole workspace from any outer edge or corner.

## 0.6.8

- Keep the reader's title bar, document tabs, and menus visible beneath the AnyMargin title bar.
- Keep supported native readers docked when switching tabs, and clear the previous document path when the active file changes.

## 0.6.7

- Show AI pages when their HTML is ready so slow page resources do not keep the sidebar on its loading screen.
- Offer a retry after 25 seconds if the embedded browser or site is still unresponsive.

## 0.6.6

- Accept fresh ownerless clipboard text during a scoped, explicit selection shortcut.
- Move a solid native divider guide at a coalesced rate. Resize both panes together on release.

## 0.6.5

- Make **Open sign-in page** the primary action when a sign-in redirect is blocked.
- Keep the workspace open during external browser sign-in and reload the same sidebar once when the user returns.
- Handle login windows that close while WebView2 is still completing navigation.

## 0.6.4

- Show the sign-in destination after a blocked redirect and let users review it before opening a separate login window.
- Restore focus to the bound reader for explicit selection shortcuts used from the workspace, and show when a selection is waiting for a conversation.
- Move a divider guide during drag and apply both window sizes on release. Keep browser network diagnostics active only around sidebar navigation.

## 0.6.3

- Open each AI service's main page so users can start sign-in from the same page they use in a browser.
- Add support for a company-provided automatic proxy script (PAC) while keeping Windows proxy settings as the default.
- Show the active proxy mode and available browser error code when the sidebar cannot load.

## 0.6.2

- Allow a manual HTTP, HTTPS or SOCKS5 proxy for the AI sidebar, with Windows proxy settings as the default.
- Clarify proxy authentication and certificate errors without changing browser security settings.

## 0.6.1

- Fix Windows version detection when opening the MSI from File Explorer.
- Show a completion dialog and tell users how to open AnyMargin from Start.
- Use one direct Windows download link on the project homepage.

## 0.6.0

- Adopt the AnyMargin name across the Windows app, installer, launch scripts, source tree and documentation. The executable is now `AnyMargin.exe`.
- Reuse existing settings and browser profiles on upgrade. See the [migration notes](docs/installation.md#settings-and-sign-in-profiles) if you have two data folders.
- Include source and portable ZIP archives, a per-user MSI and SHA-256 checksums in the release build.
- Update the titles on the original 0.5.2 screen recording and document the source paper.

## 0.5.2

- Enlarge the ChatGPT, DeepSeek, Claude and Gemini logos on the welcome screen. The logo, provider name, spacing and sign-in button now adapt to the available sidebar space.

## 0.5.1

- Hide the reader's system border while docked on supported Windows versions and restore it on release.
- Show the selected provider's logo above a single **Sign in** button. Remove the external browser action from the sidebar.
- Simplify the document bar around file selection and attachment. Use **Alt+C** or the shortcut configured in Settings to append selected passages.

## 0.5.0

- Replace the excerpt drawer and second question box with a compact document bar. Its file menu lists nearby documents and lets you choose a different file or insert supported document text.
- Attach the displayed saved file to the selected provider and add an editable background prompt. Leave the prompt blank in Settings to attach the file alone.
- Use the website's composer for selected passages and translation, explanation and terminology prompts. The user reviews and sends each message.

## 0.4.1

- Render labeled AI selector rows with distinct local icons in both color schemes.
- Remember the chosen file for the current document across provider switches and explain the conversation-specific context action.
- Recognize the Gemini prompt field by its accessible label and use browser input to append the selection to web drafts.

## 0.4.0

- Open PDF, Word, PowerPoint, Markdown and other common documents in the Windows default app, or bind an already-open editor.
- Switch between ChatGPT, DeepSeek, Claude and Gemini while keeping separate sign-in profiles.
- Attach the current saved file to a conversation or add local document text to its draft.
- Verify that Alt+C appends the copied selection to the current composer, including structured web editors. Keep confirmed text available for retry when the composer is unavailable.

## 0.3.2

- Hide the reader's native window buttons while docked and restore them when it returns to standalone use.
- Preserve additional Windows clipboard formats, including flat image payloads from screenshot tools. Snapshot data off the UI thread so that explicit capture can continue after a screenshot was copied.

## 0.3.1

- Replace the global mouse hook with foreground-reader button sampling, move toolbar color sampling off the UI thread, and scope window-position event subscriptions.
- Preserve Chromium clipboard metadata during protected capture fallback and account for delayed clipboard rendering and nested accessibility windows.
- Keep Alt+C registration errors visible. Improve editor discovery and verify that selection text was appended to the existing draft.

## 0.3.0

- Follow the PDF reader toolbar's theme by default and apply the color scheme to the embedded browser.
- Drag the divider to the right edge to collapse the sidebar and use the title-bar button to restore its width.
- Append the selected PDF text to the ChatGPT input with a configurable shortcut. Keep a local draft when the web composer is unavailable.

## 0.2.2

- Both panes follow ordinary Windows app switching. Bringing one pane forward brings the workspace along without setting always-on-top.
- The workspace title bar takes the place of Drawboard's Windows-hosted caption strip when that strip is exposed by the frame host.

## 0.2.1

- The startup picker opens an installed PDF reader or activates an existing PDF window before displaying ChatGPT.
- The visible reader frame and the sidebar share an exact seam. The splitter and reader resize move that seam while keeping the outer workspace width fixed.
- Both panes stay topmost while attached. The reader's prior window preferences are restored when released.

## 0.2.0

- The reader and sidebar share a workspace title bar and coordinated layout.
- The official ChatGPT website and sign-in page are embedded using WebView2.
- The PDF context drawer folds beneath the web conversation. The browser fallback remains available.

## 0.1.0

- Initial Windows MVP with explicit reader binding, Win32 docking and Edge app mode.
- Selection capture via UI Automation and guarded clipboard fallback, local quote cards and question composer, explicit copy for manual paste and send.
- English and Simplified Chinese, system/light/dark themes, configurable prompts and shortcuts, optional sign-in launch, and tray controls.
- Portable ZIP, per-user MSI authoring, test runner, and tag-triggered GitHub release workflow.
- See the compatibility matrix for the tests actually run.
