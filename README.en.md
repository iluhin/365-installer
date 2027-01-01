<p align="center">
  <a href="README.md">Русский</a>　·　<strong>English</strong>
</p>

![365 Installer — choose which Microsoft 365 apps to install on Windows](docs/images/365-installer-en.svg)

<p align="center">
  <a href="https://github.com/iluhin/365-installer/releases/download/v1.2.1/ILUHIN-365-1.2.1.exe"><img src="https://img.shields.io/badge/Download_EXE-v1.2.1-ffb627?style=for-the-badge&amp;labelColor=252529" alt="Download the v1.2.1 EXE"></a>
  <a href="https://github.com/iluhin/365-installer/releases/download/v1.2.1/ILUHIN-365-1.2.1.zip"><img src="https://img.shields.io/badge/ZIP-with_guide-393942?style=for-the-badge&amp;labelColor=252529" alt="Download the ZIP with a guide"></a>
</p>

<p align="center">
  <a href="https://github.com/iluhin/365-installer/releases/latest">Latest release</a>　·　<a href="docs/guide.en.md">User guide</a>　·　<a href="CHANGELOG.md">Changelog</a>　·　<a href="https://github.com/iluhin/365-installer/issues/new/choose">Report a bug</a>
</p>

**365 Installer** lets you install just the Microsoft 365 apps you need, such as Word and Excel. Choose your apps and the utility builds a configuration for Microsoft's Office Deployment Tool (ODT). After setup, it checks the installed apps against your selection.

| App selection · EN | Installation source · RU |
|:---:|:---:|
| [![Word, Excel and PowerPoint selected in light mode](docs/images/apps-en.png)](docs/images/apps-en.png) | [![Microsoft links and local image options in dark mode](docs/images/source-ru.png)](docs/images/source-ru.png) |

## Quick start

Use Windows 10 or 11 with .NET Framework 4.8. Installing Office requires administrator approval and a Microsoft 365 license that includes desktop apps. The utility is portable. Office installs on your PC.

1. [Download the EXE](https://github.com/iluhin/365-installer/releases/download/v1.2.1/ILUHIN-365-1.2.1.exe) and select any combination of Word, Excel, PowerPoint, classic Outlook, OneNote and Access.
2. Choose your subscription, **Office** language and architecture. **RU / EN** only changes the utility's interface. Save the XML profile to compare your selection after an update.
3. Save your documents, close Office and click **Install**. For a new installation, choose a source below. Review the app list before confirming.

| Option | When to use it |
|---|---|
| **Via ODT** | Get a recent build from Microsoft's Current Channel. |
| **Download IMG** | If ODT downloads keep failing, download a roughly 5 GB image directly from Microsoft's CDN. You can pause and resume. |
| **Open IMG** | Use an official IMG or ISO for your edition and language. The utility mounts it read-only. Update Office immediately after installation. |

> [!WARNING]
> If Office is already installed, **Apply** can remove unchecked apps from that suite. Review your selection carefully. The existing Office languages and architecture are preserved.

## What happens during Office updates

The utility sets `ExcludeApp` for unselected apps and keeps automatic updates enabled. Routine Click-to-Run updates use the saved Office configuration. Even a Word-only installation requires shared files.

Online repair, a change of edition or an organization policy can change the suite. After updating, use **Open XML** to compare the installed apps with your saved profile. [How to check exclusions and restore your selection](docs/guide.en.md#check-after-an-update).

## Verify your download

The utility is unsigned. Compare the PowerShell output with the matching filename in [SHA256SUMS.txt](https://github.com/iluhin/365-installer/releases/download/v1.2.1/SHA256SUMS.txt). The utility verifies Microsoft's signature on ODT before running it.

```powershell
Get-FileHash .\ILUHIN-365-1.2.1.exe -Algorithm SHA256
```

[Build and test](CONTRIBUTING.md) · [Security](SECURITY.md) · [Microsoft documentation](https://learn.microsoft.com/en-us/microsoft-365-apps/deploy/office-deployment-tool-configuration-options)

---

© 2027 365 Installer • Developed by [@iluhin](https://iluh.in/) • [v1.2.1](https://github.com/iluhin/365-installer/releases/tag/v1.2.1)

Independent project. Microsoft owns the Microsoft 365 and Office trademarks and app icons. Office files and licenses are distributed separately.
