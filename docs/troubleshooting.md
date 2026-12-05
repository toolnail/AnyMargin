# Troubleshooting

| Symptom | What to check |
| --- | --- |
| A reader is missing | Open a document window before opening the picker. Review the lower group of manually bindable windows. |
| Sidebar seems hidden | Use the tray icon or the toggle shortcut. If the reader was minimized, restore it first. |
| The old question box still appears after an update | Save any drafts you need. Exit the old copy from the notification area, launch the new executable, then check the version in About. Only one normal instance runs per Windows session. |
| Layout is cramped | Maximize the reader before binding or move the workspace to a larger monitor. Drag the splitter or adjust the sidebar ratio. |
| Alt+C appears inactive | Keep the bound reader active and check the shortcut in Settings. If the field is empty or Windows reports error 1409, assign an unused shortcut and try again. |
| Selection stays empty | Check that the PDF contains selectable text and the reader is foreground. A protected or image-only document may supply no text. |
| The passage was copied but the draft is empty | Check the status beneath the embedded chat. If the selection was saved, open the intended conversation in the sidebar and choose **Retry insertion**. A login window cannot receive document text. |
| The copy status shows `HWND=0` | The clipboard update has no window owner. The explicit selection shortcuts can use fresh ownerless text while the same reader remains focused and no conflicting clipboard owner has been observed. Keep the reader focused until the selection reaches the draft. |
| The wrong filename appears or no file is selected | Save the document. Choose its local copy from the filename menu, especially after switching tabs in an editor. A title alone can be ambiguous. |
| The website shows no attachment | Check the current provider, conversation, supported formats and size limit. If the site has no recognized upload control, use its own file picker or add supported document text from the filename menu. Check for an existing attachment before retrying. |
| The file appeared but the prompt is missing | Check the background prompt in Settings. A blank value disables it. If the status offers a prompt retry, use it to insert just the text. You can also type directly into the website's draft to avoid uploading the file twice. |
| A different chat does not know the document | Attach it in that conversation and send a message. Choosing a file locally does not share it across providers or chats. |
| Clipboard protection prevents capture | The fallback preserves supported rich text, screenshots and registered memory formats. Clipboard data Windows will not let the app read or restore is left in place. |
| Website and reader themes differ | Set ChatGPT appearance to System and choose Match reader toolbar in workspace Settings. A fixed Light or Dark setting can help with readers that use mixed chrome. |
| Shortcut fails | Choose a different Windows shortcut and leave unused shortcuts blank. |
| The website does not load | Check the error code and active proxy mode below the message. If the same address works in Edge but a manual proxy is set in AnyMargin, choose Windows proxy settings and fully restart. See [proxy settings](#proxy-settings). |
| Login or OAuth fails | Use your account’s original sign-in method. Some providers restrict embedded sign-in. A session in a separate browser does not sign you into the sidebar. For ChatGPT, see [OpenAI’s sign-in help](https://help.openai.com/en/articles/7426629-why-cant-i-log-in-to-chatgpt). |
| Settings reset | A malformed settings file loads defaults. A prior settings file may exist beside it as `settings.json.bak`. Exit before editing or restoring configuration. |

The About dialog shows the latest status. Reports should use the synthetic document or short synthetic text. Omit selections, chat drafts, and account data.

## Proxy settings

Under **Settings → AI sidebar proxy**, choose **Windows proxy settings** for the default behavior, including any automatic configuration set in Windows. Select **Manual proxy** to enter an HTTP, HTTPS or SOCKS5 address such as `http://proxy.example.com:8080`. Select **Proxy script (PAC)** if IT supplied a script URL for this app. Save, exit AnyMargin from the notification area and open it again. All AI providers share this setting.

If Edge opens the service while the sidebar fails, check which proxy mode is shown under the error. An Edge browser policy or extension can choose a route that does not apply to WebView2. Provide the AI service name, active proxy mode and error code when reporting the problem. Leave out credentials and internal URLs.

If sign-in reports **BlockedRedirect**, check the origin displayed below it. Use **Open sign-in page** only after confirming it is your organization's or the AI provider's login site. A confirmed HTTPS address opens in a separate window with the same sidebar profile. Choose **Finish and retry** after signing in. The app prompts again if a different non-provider HTTPS origin is needed. An HTTP sign-in page opens in the default browser. After signing in there, switch back to AnyMargin. The sidebar checks the original page once on return, and you can also choose **Check sign-in and return**. Sign in to the AI service in the sidebar if it asks you to do so.

Use the proxy address and protocol your IT team provides. An HTTP proxy can carry HTTPS sites over a tunnel. Enter credentials only in the WebView2 authentication prompt if it appears. If the proxy returns HTTP 407, fails to resolve, shows a certificate error, or blocks the site, ask IT to verify your access, Windows certificate trust and the service's domains. Edge does not support SOCKS5 authentication.

## 公司网络与代理

在 **设置 → AI 侧栏代理** 选择 **跟随 Windows 代理**，即可使用系统代理及其自动配置。公司给出固定地址时选择 **手动代理**，例如 `http://proxy.example.com:8080`。公司给出脚本地址时选择 **自动代理脚本（PAC）**。保存后从系统托盘退出 AnyMargin，再重新打开。四家 AI 侧栏共用此设置。

如果 Edge 能打开同一网站，AnyMargin 却失败，先核对错误提示下的代理模式。Edge 自己的策略或扩展可能让它走另一条连接路径。反馈问题时请提供服务名、代理模式和错误码，略去内部网址和账号密码。

出现 **BlockedRedirect** 时，核对错误提示下方的跳转域名。确认属于公司或 AI 服务商后，点击 **打开登录页**。HTTPS 登录页会在独立窗口打开，并沿用侧栏的浏览器配置。登录完成后点 **完成并重试**。如果还会跳到另一个服务以外的 HTTPS 站点，需要再次核对。HTTP 页面会在默认浏览器打开。完成网络登录后切回 AnyMargin，侧栏会重新加载一次，也可以点 **已登录，返回侧栏**。若 AI 官网随后提示登录，请在侧栏完成。

代理地址和协议请以公司 IT 提供的信息为准。需要认证时，在 WebView2 的认证提示里输入账号。遇到 HTTP 407、代理地址无法解析、公司证书或站点访问限制时，请联系 IT 确认网络权限和证书。Edge 的 SOCKS5 代理不支持认证。
