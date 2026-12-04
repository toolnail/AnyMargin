# Troubleshooting

| Symptom | What to check |
| --- | --- |
| A reader is missing | Open a document window before opening the picker. Review the lower group of manually bindable windows. |
| Sidebar seems hidden | Use the tray icon or the toggle shortcut. If the reader was minimized, restore it first. |
| The old question box still appears after an update | Save any drafts you need. Exit the old copy from the notification area, launch the new executable, then check the version in About. Only one normal instance runs per Windows session. |
| Layout is cramped | Maximize the reader before binding or move the workspace to a larger monitor. Drag the splitter or adjust the sidebar ratio. |
| Alt+C appears inactive | Keep the bound reader active and check the shortcut in Settings. If the field is empty or Windows reports error 1409, assign an unused shortcut and try again. |
| Selection stays empty | Check that the PDF contains selectable text and the reader is foreground. A protected or image-only document may supply no text. |
| The passage was copied but the draft is empty | Check the status beneath the embedded chat. Open the intended conversation in the sidebar, close any dialogs or search fields, and check whether the text is already there. If it is missing, use the retry action when available. A separate browser window cannot receive the shortcut. |
| The wrong filename appears or no file is selected | Save the document. Choose its local copy from the filename menu, especially after switching tabs in an editor. A title alone can be ambiguous. |
| The website shows no attachment | Check the current provider, conversation, supported formats and size limit. If the site has no recognized upload control, use its own file picker or add supported document text from the filename menu. Check for an existing attachment before retrying. |
| The file appeared but the prompt is missing | Check the background prompt in Settings. A blank value disables it. If the status offers a prompt retry, use it to insert just the text. You can also type directly into the website's draft to avoid uploading the file twice. |
| A different chat does not know the document | Attach it in that conversation and send a message. Choosing a file locally does not share it across providers or chats. |
| Clipboard protection prevents capture | The fallback preserves supported rich text, screenshots and registered memory formats. Clipboard data Windows will not let the app read or restore is left in place. |
| Website and reader themes differ | Set ChatGPT appearance to System and choose Match reader toolbar in workspace Settings. A fixed Light or Dark setting can help with readers that use mixed chrome. |
| Shortcut fails | Choose a different Windows shortcut and leave unused shortcuts blank. |
| The website does not load | Check your network and WebView2 Runtime, then try opening the site again in the sidebar. |
| Login or OAuth fails | Use your account’s original sign-in method. Some providers restrict embedded sign-in. A session in a separate browser does not sign you into the sidebar. For ChatGPT, see [OpenAI’s sign-in help](https://help.openai.com/en/articles/7426629-why-cant-i-log-in-to-chatgpt). |
| Settings reset | A malformed settings file loads defaults. A prior settings file may exist beside it as `settings.json.bak`. Exit before editing or restoring configuration. |

The About dialog shows the latest status. Reports should use the synthetic document or short synthetic text. Omit selections, chat drafts, and account data.
