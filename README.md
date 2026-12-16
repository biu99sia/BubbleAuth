**English** | [简体中文](README.zh-CN.md)

# BubbleAuth

**Windows 10 / Windows 11 (64-bit x64 only)**

BubbleAuth generates time-based two-factor authentication codes (TOTP) offline. Pin up to three codes in a small, always-on-top bubble. Hover to find another account, then click its code to copy it.

The native .NET 8 WPF app uses Windows Hello through WinRT, Windows DPAPI and Win32 APIs.

## Download & Installation

Choose one file from [GitHub Releases](https://github.com/biu99sia/BubbleAuth/releases). `vX.Y.Z` stands for the release version.

| Package | File | How to run |
| --- | --- | --- |
| **Windows Installer (recommended)** | `BubbleAuth-Setup-vX.Y.Z-win-x64.exe` | Run the wizard for a Start menu shortcut and an optional desktop shortcut. No separate .NET installation required. |
| Portable single-file EXE | `BubbleAuth-vX.Y.Z-win-x64-standalone.exe` | Run directly. No installer or separate .NET installation required. |
| Minimal ZIP | `BubbleAuth-vX.Y.Z-win-x64-framework-dependent.zip` | Install the [x64 .NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0), extract the entire ZIP and run `BubbleAuth.exe`. |

To check a download, compare its PowerShell `Get-FileHash` result with the matching entry in `SHA256SUMS.txt` from the same release.

All three packages use the same encrypted vault (`vault.bauth`) and preferences (`settings.json`) in `%LocalAppData%\BubbleAuth\`. Upgrades and uninstall leave the vault in place. To move accounts to another PC, export an encrypted backup from **Settings → Backup & Restore**. Copying the standalone EXE alone leaves your accounts behind.

## Screenshots

**Bubble modes.** From left to right, the bubble is locked, unlocked with no pins, showing one code, or showing three. The rings show how much time remains before the codes change.

![Locked 38 × 38, unpinned 40 × 40, one pin 138 × 34 and three pins 150 × 82](docs/images/bubble-modes.png)

**Hover to expand.** Search by service or account name. Select a star to pin or unpin an account. Both language views use the same four demo accounts.

![English and Simplified Chinese flyouts showing Google, GitHub, Microsoft and Cloudflare with Google pinned](docs/images/hover-flyout.png)

**Settings.** Choose a language and reorder pins on the left. Configure screen capture protection, automatic locking, clipboard clearing and unlock methods on the right.

![Bubble & Pins and Security & Lock tabs side by side](docs/images/settings-security.png)

## Key Features

- **Add accounts offline.** Select **+** to scan a QR code on screen, paste or open a QR image, or enter a Base32 key or `otpauth://totp/` URI. Import multiple accounts from a Google Authenticator export QR code (`otpauth-migration://`).
- **Keep codes in reach.** Drag the bubble between monitors with different display scaling. Adjust its opacity and hover delays, or switch between English and Simplified Chinese.
- **Limit clipboard exposure.** BubbleAuth requests exclusion from Windows clipboard history and cloud sync. By default, it clears a copied code after 15 seconds if the clipboard still contains that code.
- **Control vault access.** The vault starts locked. Choose Windows authentication, a custom password, or hybrid mode with either unlock method. Enable idle locking or lock immediately when Windows locks or the session disconnects.
- **Restore from a backup.** Import a password-encrypted `.bauth` backup to merge accounts, skipping duplicates, or replace the current list.

## Compatibility

BubbleAuth supports standard RFC 6238 TOTP with 6 or 8 digits and SHA-1, SHA-256 or SHA-512. Google, GitHub, AWS and Cloudflare work when you choose their authenticator app option. For Microsoft, select **“Use a different authenticator app”** when available to get a TOTP QR code.

Push approvals, Steam Guard codes, FIDO2 passkeys and counter-based HOTP are unsupported.

## Security

BubbleAuth generates codes locally without network requests, telemetry or cloud accounts. The vault uses AES-256-GCM. Custom passwords use PBKDF2-HMAC-SHA256 with 600,000 iterations. Windows and hybrid modes also allow access through a DPAPI-protected key tied to the current Windows user.

Screen capture protection is **off by default** for remote desktop access. Upgrades keep your saved choice. To hide BubbleAuth windows from supported capture tools, enable protection in **Settings → Security & Lock**. If the windows disappear during a remote session, right-click the system tray icon and turn off **Screen-Capture Protection**. This works even while the vault is locked.

See [SECURITY.md](SECURITY.md) for the limits of Windows authentication, the threat model and private vulnerability reporting.

## Build from Source

On Windows x64 with Git and the [.NET 8 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0), run these commands in PowerShell.

```powershell
git clone https://github.com/biu99sia/BubbleAuth.git
cd BubbleAuth
dotnet restore BubbleAuth.sln
dotnet build BubbleAuth.sln -c Release --no-restore
dotnet test BubbleAuth.sln -c Release --no-build
```

The executable is at `src\BubbleAuth.App\bin\Release\net8.0-windows10.0.19041.0\BubbleAuth.exe`.

## License

[MIT License](LICENSE)
