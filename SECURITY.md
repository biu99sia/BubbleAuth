# Security Policy

## Core Security Architecture

BubbleAuth is designed as a strictly offline, local-only RFC 6238 (TOTP) desktop authenticator for Windows 10/11:

- **Offline operation**. BubbleAuth generates codes locally. On pushes to main, release tags and pull requests targeting main, [CI](.github/workflows/ci-release.yml) scans C# source for common networking APIs including `HttpClient`, `WebRequest` and `Socket`.
- **Vault Encryption (`vault.bauth`)**:
  - Account payloads are encrypted using **AES-256-GCM** with a random 256-bit Data Encryption Key (DEK), a fresh 96-bit CSPRNG nonce per save, 128-bit authentication tag, and canonical AAD binding the vault version, authentication mode, and key slot metadata.
  - Custom passwords derive a Key Encryption Key (KEK) via **PBKDF2-HMAC-SHA256** (600,000 iterations, 32-byte random salt).
  - Windows authentication mode protects the DEK with **DPAPI (`DataProtectionScope.CurrentUser`)** and gates unlock behind OS-level verification (**Windows Hello** via `UserConsentVerifierInterop` or **CredUI + local SSPI loopback SID check**).
  - Encrypted `.bauth` backups use an independent 32-byte random salt, 600,000 PBKDF2-HMAC-SHA256 iterations, and AES-256-GCM.
- **Memory & Clipboard Protection**:
  - Locking, exiting, or ending the Windows session immediately clears the in-memory DEK and vault-owned account secret buffers via `CryptographicOperations.ZeroMemory` / `Array.Clear`.
  - Copying an OTP code uses an atomic Win32 clipboard transaction with Windows privacy formats (`ExcludeClipboardContentFromMonitorProcessing`, `CanIncludeInClipboardHistory`, `CanUploadToCloudClipboard` set to `0`) and clears the clipboard after the configured timeout if the SHA-256 hash still matches.
  - Raw seed editing disables `Copy`, `Cut`, drag export, and context-menu copying.
  - **Screen-Capture Protection** is off by default for remote desktop access. Existing preferences are preserved. Settings and the tray menu control the same preference. The tray toggle remains available while locked for remote recovery and does not unlock the vault.
  - **Crash diagnostics** in `%LocalAppData%\BubbleAuth\last-error.log` include a UTC timestamp, exception types, HRESULTs and stack frames for the exception and its inner exceptions. Free-form exception messages and source file paths are omitted.

## Honest Threat Boundaries

- **Screen capture** depends on Windows and the capture tool. BubbleAuth requests window exclusion via [SetWindowDisplayAffinity](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity). Older systems may show a blank window instead. The setting records a preference. Windows can reject the request for individual windows, and some tools may still capture visible codes.

- **Windows and hybrid modes** both store a key protected by [Windows DPAPI](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptunprotectdata) for the current user. A process running as that user may recover the key without BubbleAuth's Windows Hello prompt. Choose **Custom Password Only** to remove that unlock path. Malware in your session may still record your password or access an unlocked vault.
- **.NET Managed Strings**: While the vault DEK, KEK, transient HMAC buffers, native CredUI/SSPI buffers, and vault-owned account `char[]` buffers are deterministically zeroed on lock/exit, .NET UI controls (`TextBox`/`PasswordBox`) and serialization can allocate transient managed strings until garbage collection.

## Reporting a Vulnerability

Please **do not** open public GitHub issues for security vulnerabilities. Report vulnerabilities privately via GitHub Security Advisories:

- [https://github.com/biu99sia/BubbleAuth/security/advisories](https://github.com/biu99sia/BubbleAuth/security/advisories)
