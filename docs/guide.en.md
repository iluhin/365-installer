[Home](../README.en.md) · [Русский](guide.ru.md) / **English**

# 365 Installer · User guide

[Download the latest release](https://github.com/iluhin/365-installer/releases/latest). The utility runs as a single EXE on Windows with .NET Framework 4.8. Office itself requires installation and a Microsoft 365 license that includes the desktop apps. Replace the EXE to update the utility. Existing XML profiles from versions 1.0, 1.1 and 1.2 remain compatible.

![365 Installer with three apps selected](images/apps-en.png)

## Choose your apps

1. Switch to **EN** at the top. The utility language and Office language are independent. Choose any combination of Word, Excel, PowerPoint, classic Outlook, OneNote and Access. Word, Excel and PowerPoint are selected by default.
2. Select your plan, Office language and architecture. Choose **Personal & Family** for a personal or family subscription. For work accounts, ask your administrator which [product ID](https://learn.microsoft.com/en-us/microsoft-365/troubleshoot/installation/product-ids-supported-office-deployment-click-to-run) your license covers. A mismatched edition may not activate.
3. Choose **Save XML** for a reusable copy of your selection. Viewing and exporting a profile do not require administrator privileges.
4. Save documents and close all Office apps. Click **Install** or **Office image**. For an existing installation, **Apply** uses ODT directly. To choose a local image, use **Office image**.
5. Approve the Windows administrator prompt. Check the source, selected apps and exclusions. **Unchecked apps may be removed from an existing suite.**
6. Wait for Microsoft setup and the subsequent check to finish. Sign in with a licensed account. After installing from an image, update Office before opening documents.

## Pick an installation source

![Microsoft CDN links, local media and ODT](images/source-en.png)

**Via ODT** downloads the Office files for a new installation from Microsoft's Current Channel into a temporary directory, then installs them with the Office Deployment Tool. Existing installs use the installed languages and update channel. The button displays the current operation. A timer and animation show activity when ODT cannot report a reliable percentage.

**Download IMG** saves a disk image from officecdn.microsoft.com. Direct links are available for new Personal & Family, Business and Enterprise installations in nine languages. For EEA editions without Teams or an existing installation, follow [Microsoft's offline installer guide](https://support.microsoft.com/en-us/office/f0a85fe7-118f-41cb-a791-d59cef96ad1c) to obtain the correct edition and languages.

- [Personal & Family, English IMG](https://officecdn.microsoft.com/pr/492350f6-3a01-4f97-b9c0-c7c6ddf67d60/media/en-us/O365HomePremRetail.img)
- [Personal & Family, Russian IMG](https://officecdn.microsoft.com/pr/492350f6-3a01-4f97-b9c0-c7c6ddf67d60/media/ru-ru/O365HomePremRetail.img)

Use NTFS or exFAT with about 5 GB of space for the image, plus space for Office. The image contains shared files even if you select just Word. To resume after **Pause** or an interruption, repeat **Download IMG** with the same folder and filename. Keep the adjacent `.part` and `.part.info` files. Choose a new filename if the server version has changed.

**Open IMG** accepts an existing official IMG or ISO. Only use media you trust. The utility checks the file structure, which cannot authenticate the image. Windows PowerShell mounts the image read-only. The utility passes the local source to a separately verified copy of ODT and skips the Office download step. It ejects disks it mounted and leaves the saved image on your PC.

> [!IMPORTANT]
> Microsoft's English and Russian Personal & Family images contained build 16.0.17928.20148 from 2024 when checked. The selected build applies only to initial setup. Immediately run **File → Account → Update Options → Update Now** after installation.

## Troubleshooting

- **0-2015 (2250) or 30023-2016 (2149580884)** — Check disk space and access to Microsoft services. The latter code indicates a [BITS timeout](https://learn.microsoft.com/en-us/windows/win32/bits/bits-return-values). Try **Office image → Download IMG** to download the payload over HTTPS without BITS.
- **Mount failed** — Mount the file in Explorer. Choose **Office image → Via ODT → From disk**. Select `Office\Data\v64.cab` for 64-bit Office or `Office\Data\v32.cab` for 32-bit Office. Keep the complete directory structure. A standalone CAB is insufficient.
- **ODT download failed** — Select the extracted setup.exe from Microsoft's [Office Deployment Tool](https://www.microsoft.com/download/details.aspx?id=49117) when prompted. The utility verifies the Microsoft signature even when using a local tool. Certificate checks, activation and updates may still require internet access.
- **Setup stopped** — Reopen the utility if the installed suite changed during a failed attempt. Note the operation and error code. Inspect recent Microsoft logs in `%TEMP%` locally. Keep private details out of public issues.

## Check after an update

The utility writes [ExcludeApp](https://learn.microsoft.com/en-us/microsoft-365-apps/deploy/office-deployment-tool-configuration-options#excludeapp-element) entries for unchecked apps. Other exclusions cover Publisher, Lync, Teams, Groove, OneDrive, the new Outlook for Windows, Bing, M365Copilot and M365Companion. Some identifiers depend on the Office build. Separately installed apps are managed independently.

For a matching existing suite, `MatchInstalled` covers the installed languages. The utility keeps the architecture and channel. It blocks conflicting Click-to-Run editions and does not remove MSI products automatically. Routine updates use the Office configuration, including exclusions. Windows, Microsoft Store, online repair or your administrator can change the result. The utility installs no background service and sets no group policies.

1. Save your XML profile. After setup, check that the requested apps start.
2. In Word, choose **File → Account → Update Options → Update Now**. Verify that the build number changed.
3. Reopen the utility. Choose **Open XML** and load the saved profile. Without a profile, manually select the expected apps and use **Office updates**.
4. Review discrepancies before using **Apply** to restore your selection. Check organization policies on managed devices.

The check reads the Click-to-Run registry configuration, including the product, architecture, update state and exclusion list, and looks for the six application executables. A missing exclusion entry means it could not be verified. It does not by itself prove the app is installed. Profiles saved for existing installations depend on the installed languages and cannot be reused on a clean system.

## Verification and credits

The release EXE is unsigned. Use the SHA-256 manifest on the release page. The utility verifies the Microsoft signature on ODT via Windows before launching it. See [build instructions](../CONTRIBUTING.md) and [security notes](../SECURITY.md). Configuration and UI tests do not verify a complete Office installation, activation or real update cycle.

The design follows [iluh.in](https://iluh.in/microsoft-365/). Office graphics come from the [Microsoft Office Fabric CDN](https://res.cdn.office.net/files/fabric-cdn-prod_20230815.002/assets/brand-icons/product/svg/m365_48x1.svg). Trademarks and artwork belong to their respective owners. This is an independent utility.
