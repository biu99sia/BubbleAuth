# Security Policy

## Core Security Architecture

BubbleAuth is designed as a strictly offline, local-only RFC 6238 (TOTP) desktop authenticator for Windows 10/11:

- **Zero Network Egress**: `BubbleAuth.Core` and `BubbleAuth.App` omit `System.Net.Http` and contain zero outbound networking APIs or packages (`HttpClient`, `WebClient`, `WebRequest`, `Socket`, `TcpClient`, `UdpClient`). CI enforces this via an automated static check on every commit.
- **Vault Encryption (`vault.bauth`)**:
  - Account payloads are encrypted using **AES-256-GCM** with a random 256-bit Data Encryption Key (DEK), a fresh 96-bit CSPRNG nonce per save, 128-bit authentication tag, and canonical AAD binding the vault version, authentication mode, and key slot metadata.
  - Custom passwords derive a Key Encryption Key (KEK) via **PBKDF2-HMAC-SHA256** (600,000 iterations, 32-byte random salt).
  - Windows authentication mode protects the DEK with **DPAPI (`DataProtectionScope.CurrentUser`)** and gates unlock behind OS-level verification (**Windows Hello** via `UserConsentVerifierInterop` or **CredUI + local SSPI loopback SID check**).
  - Encrypted `.bauth` backups use an independent 32-byte random salt, 600,000 PBKDF2-HMAC-SHA256 iterations, and AES-256-GCM.
- **Memory & Clipboard Protection**:
  - Locking, exiting, or ending the Windows session immediately clears the in-memory DEK and vault-owned account secret buffers via `CryptographicOperations.ZeroMemory` / `Array.Clear`.
  - Copying an OTP code uses an atomic Win32 clipboard transaction with Windows privacy formats (`ExcludeClipboardContentFromMonitorProcessing`, `CanIncludeInClipboardHistory`, `CanUploadToCloudClipboard` set to `0`) and clears the clipboard after the configured timeout if the SHA-256 hash still matches.
  - Raw seed editing disables `Copy`, `Cut`, drag export, and context-menu copying.
  - **Screen-Capture Protection**: Windows apply `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)` by default (toggleable in Settings).

## Honest Threat Boundaries

- **WindowsAuth-only vs. Custom Password**: In `WindowsAuth` mode, the encrypted vault relies on Windows DPAPI (`CurrentUser`), meaning another process running inside your already-unlocked Windows user session could invoke DPAPI without your Windows Hello prompt. For defense against malicious local processes running under the same user account, use **Custom Password** or **Hybrid** mode (keeping in mind that in Hybrid mode, the DPAPI slot remains present to support quick Windows Hello unlock).
- **.NET Managed Strings**: While the vault DEK, KEK, transient HMAC buffers, native CredUI/SSPI buffers, and vault-owned account `char[]` buffers are deterministically zeroed on lock/exit, .NET UI controls (`TextBox`/`PasswordBox`) and serialization can allocate transient managed strings until garbage collection.

## Reporting a Vulnerability

Please **do not** open public GitHub issues for security vulnerabilities. Report vulnerabilities privately via GitHub Security Advisories:

- [https://github.com/biu99sia/BubbleAuth/security/advisories](https://github.com/biu99sia/BubbleAuth/security/advisories)
