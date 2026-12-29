# User guide

**Open a document.** Use **Open document** to open a PDF, Word, PowerPoint, Markdown, spreadsheet or another supported file in its Windows default app. You can also select an open editor or choose **Other windows** to find an app that was not detected. Use **Choose document window** to switch.

**Sign in.** Choose ChatGPT, DeepSeek, Claude or Gemini in the sidebar. Click **Sign in** below the provider’s logo to open its official website in the same pane. Each provider has its own embedded browser profile.

**Arrange the workspace.** Drag the shared title bar to move both panes and use its close button to exit the workspace. Double-click the shared bar or use the button between Minimize and Close to restore or maximize both panes. Drag an outer edge or corner to resize the workspace. The reader keeps its own title bar and tabs below the shared bar. Use those tabs to switch documents within the reader. Drag the middle divider to trade space between the panes. Release it at the right edge to hide the sidebar. Use the title-bar sidebar icon or Alt+G to reopen at its previous width. The web session remains open.

**Choose a theme.** The sidebar and workspace chrome default to matching the reader toolbar. Mixed or obscured toolbars fall back to the Windows theme. The Settings screen offers fixed Light and Dark choices. The website follows the WebView2 theme when ChatGPT appearance is set to System. Each reader continues to control its own theme.

## Ask about a passage

Select text in the bound editor and press **Alt+C**. Repeat with a second passage to append it to the same draft. Add your question in the sidebar and send when ready. To use a different shortcut, change it in Settings.

When the editor exposes a selection, a short local preview lets you insert it with a click. Selecting text alone leaves it on your computer. **Alt+T**, **Alt+E** and **Alt+W** include translation, explanation or terminology prompts respectively. If the composer is unavailable, open the desired conversation, check the draft and retry if the passage is missing.

## Give a conversation document background

1. Save changes in your editor. Check the filename on the document bar. When you open a document through the workspace, it can use that path. An already-open editor may expose only the name. In that case choose the saved file from disk.
2. To use a related paper or notes, open the filename menu and search for a supported document in the same folder. The list shows up to 200 matches at a time. You can also browse elsewhere. Check the displayed name again after switching editor tabs. Hover over the name to see its full path.
3. Check the provider named on the attachment button. **Clicking it may upload the selected file immediately.** The workspace uses the local path to locate the file. Pasting a path into a website alone does not grant it access to that file.
4. Wait for the website to show that the attachment is ready. Review the background prompt in the website's draft and send when ready. The default asks for main findings, page or section references and any gaps in what the AI could read. Hover over the attachment button to preview the prompt. Edit it in Settings or leave it blank to attach only the file.

**Which conversations can use it?** Continue in the same conversation for follow-up questions. Each provider controls how much history and file content remains available. When you change providers or start a new conversation, attach the file there if needed. If you edit the source, save and attach the revised version. The workspace does not sync local edits with previous uploads.

**What if the site rejects the attachment?** Check the site's file format and size limits. The file menu can add the first 24,000 characters of supported text, Markdown, DOCX and PPTX files directly to the draft. This omits images and much formatting. For PDFs, use **Alt+C** for individual passages or the site's own upload control for the saved file.

## Clipboard and exit

**Use fallback capture.** If UI Automation cannot provide text, an explicit insert action tries a guarded clipboard copy. The transaction preserves supported text, HTML, rich text, screenshots and registered clipboard formats stored as memory buffers. Capture is skipped when clipboard data cannot be restored safely. Automatic clipboard fallback on mouse gestures is off by default.

**Exit.** If the workspace is hidden, use the notification-area icon or the toggle shortcut. With **Keep running** enabled, select **Exit** in the tray menu to end the application.
