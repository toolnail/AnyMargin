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
| The website does not load | Check your network, WebView2 Runtime and [proxy settings](#proxy-settings), then retry. |
| Login or OAuth fails | Use your account’s original sign-in method. Some providers restrict embedded sign-in. A session in a separate browser does not sign you into the sidebar. For ChatGPT, see [OpenAI’s sign-in help](https://help.openai.com/en/articles/7426629-why-cant-i-log-in-to-chatgpt). |
| Settings reset | A malformed settings file loads defaults. A prior settings file may exist beside it as `settings.json.bak`. Exit before editing or restoring configuration. |

The About dialog shows the latest status. Reports should use the synthetic document or short synthetic text. Omit selections, chat drafts, and account data.

## Proxy settings

Leave **Settings → AI sidebar proxy** blank to use Windows proxy settings, including a company-provided automatic configuration script if Windows is set up to use it. For a manual proxy, enter a full address such as `http://proxy.example.com:8080`, or enter the host and port to use HTTP. HTTP, HTTPS and SOCKS5 are supported. Save, exit AnyMargin from the notification area and open it again. This setting applies to all AI providers in AnyMargin.

Use the proxy address and protocol your IT team provides. An HTTP proxy can carry HTTPS sites over a tunnel. Enter credentials only in the WebView2 authentication prompt if it appears. If the proxy returns HTTP 407, fails to resolve, shows a certificate error, or blocks the site, ask IT to verify your access, Windows certificate trust and the service's domains. Edge does not support SOCKS5 authentication.

## 公司网络与代理

默认沿用 Windows 系统代理。如果公司给出了固定地址，在 **设置 → AI 侧栏代理** 填写如 `http://proxy.example.com:8080` 的地址。支持 HTTP、HTTPS 和 SOCKS5，端口可以按实际配置填写。保存后从系统托盘退出 AnyMargin，再重新打开。四家 AI 侧栏共用此设置，清空后恢复使用 Windows 系统代理。

代理地址和协议请以公司 IT 提供的信息为准。需要认证时，在 WebView2 的认证提示里输入账号。遇到 HTTP 407、代理地址无法解析、公司证书或站点访问限制时，请联系 IT 确认网络权限和证书。Edge 的 SOCKS5 代理不支持认证。
