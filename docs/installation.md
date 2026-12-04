# Installing AnyMargin

## Requirements

Use an x64 PC running Windows 10 22H2 or Windows 11, .NET Framework 4.8 or newer, and the [Microsoft Edge WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Windows updates the runtime independently of AnyMargin. Internet access is needed for the AI websites.

## Updating

**Save your drafts and choose Exit from the old app's system tray menu before upgrading.** Closing the window can leave the old version running. Only one version can run at a time.

Install the MSI or extract the portable ZIP, then start `AnyMargin.exe`. Check **About** for the version. Update any shortcuts you created yourself. If you previously enabled startup at Windows sign-in through the app, the new version updates that entry on launch. Check the startup option in Settings if you later move the portable folder.

### Settings and sign-in profiles

On the first normal launch after upgrading from 0.5.x or earlier, AnyMargin looks for the previous data folder, `%LOCALAPPDATA%\UniversalPdfAiSidebar`. It renames that folder to `%LOCALAPPDATA%\AnyMargin` so the settings and embedded browser profiles stay together.

- If the new folder already exists, AnyMargin uses it and leaves the old folder untouched. The folders are never merged.
- If the operating system prevents the rename, AnyMargin can continue using the old folder. Keep it in place. Exit the app fully and close any older instance before trying again.
- Each AI service determines whether you need to sign in again.

### 中文升级说明

**升级前先保存草稿，从系统托盘退出旧版。** 仅关闭窗口可能仍会让旧版在后台运行，从而阻止新版启动。安装 MSI 或完整解压便携 ZIP 后，运行 `AnyMargin.exe`，并更新自行创建的快捷方式。若曾在应用内启用开机启动，新版会在启动时更新对应条目。

首次正常启动时，程序会尝试将上文所列的旧数据目录整体改名为 `AnyMargin`，沿用设置和内嵌浏览器配置。若新目录已存在，优先使用新目录，两个目录不会合并。若旧目录被占用，程序可继续使用原目录，请勿删除。是否需要重新登录由各 AI 服务决定。

## Portable ZIP

Extract the entire `AnyMargin-<version>-win-x64-portable.zip` archive to a writable folder and double-click `AnyMargin.exe`. Keep the packaged DLLs and configuration beside the EXE. No Python, .NET SDK, or Visual Studio is needed. To remove the portable app, disable sign-in startup if enabled, exit the app, and remove the extracted folder.

## MSI

Open `AnyMargin-Setup.msi`, choose **Finish**, then open **AnyMargin** from Start. The default per-user install location is `%LOCALAPPDATA%\Programs\AnyMargin`. To remove it, turn off its optional sign-in startup setting, exit the app, and uninstall from Windows **Installed apps**. The installer leaves the settings and browser profiles in their data folder.

## Verify a download

Download `SHA256SUMS.txt` from the same release. Run `Get-FileHash -Algorithm SHA256 -LiteralPath '<your download>'` in PowerShell and compare the value for that exact filename. The current Windows builds are unsigned.

## Run from source

Use the repository or extract `AnyMargin-<version>-source.zip`. Install Visual Studio 2022 Build Tools and its .NET desktop build tools workload. Double-click **Start AnyMargin.cmd** or run `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\run.ps1`. The launcher applies execution-policy bypass to that PowerShell process for this project's scripts. The release executable runs directly.
