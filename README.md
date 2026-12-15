# BubbleAuth

[中文说明](#-中文说明)

**BubbleAuth** is an ultra-compact, strictly offline Windows 11/10 desktop 2FA (TOTP) authenticator built with native .NET 8 WPF. Designed as a tiny floating bubble replacement for oversized desktop authenticators, it stays out of your way until you hover or click.

## Key Features

- **Ultra-Tiny Floating Bubble (0–3 Pinned Codes)**
  - **Locked**: ~`38 × 38 px` dark frosted pill with lock glyph.
  - **0 Pinned (Pure Bubble)**: ~`40 × 40 px` circular shield bubble with live countdown ring.
  - **1 Pinned**: ~`138 × 34 px` compact capsule (`[badge] 123 456 [ring]`) — click to copy immediately.
  - **2–3 Pinned**: Compact stacked capsule (`~150 × 58 px` / `~150 × 82 px`), each row click-to-copy.
- **Hover-to-Expand Flyout**
  - Hovering expands all accounts in a compact popover positioned cleanly inside the active monitor's work area.
  - Built-in instant search, pin/unpin star toggle (up to 3 pinned), `+` add account, lock, and settings buttons.
- **Smooth Mixed-DPI Multi-Monitor Drag**
  - Per-Monitor V2 DPI aware with Win32 physical-pixel dragging (`GetCursorPos` + `SetWindowPos`) so dragging between mixed-DPI displays (e.g. 125% primary + 100% side monitors, including negative coordinates) never jumps or scales awkwardly.
  - Automatically clamps safely back onto the primary display if an external monitor is disconnected.
- **Lock on Exit/Relaunch & Multi-Factor Unlock**
  - Every cold launch starts locked, and `Win+L` / session switch / manual lock immediately zeroes in-memory keys and locks the bubble (with optional configurable idle auto-lock, off by default).
  - Supports **Windows Hello (Fingerprint / Face / PIN / Login Password)**, **Custom Password (PBKDF2 600k + AES-256-GCM)**, or **Hybrid Mode** (recommended).
- **QR Scanning & Standard Compatibility**
  - Screen-snip QR scanner spanning all monitors, clipboard image paste (`Ctrl+V`), local image browse, manual Base32 / `otpauth://` URI, and **Google Authenticator offline migration QR (`otpauth-migration://`)** batch import.
  - Compatible with any standard RFC 6238 TOTP service (Google, Microsoft via *"use a different authenticator app"*, GitHub, AWS, Cloudflare, Discord, etc.). *(Proprietary push approvals, Steam Guard, FIDO2 passkeys, and HOTP counters are not supported.)*
- **Privacy & Security Hardening**
  - **100% Offline**: Zero networking code or telemetry; standard TOTP math only.
  - **Privacy Clipboard**: Atomic Win32 clipboard copy excludes OTP codes from `Win+V` Clipboard History and Cloud Clipboard, and auto-clears after 15 seconds (hash-verified).
  - **Screen-Capture Protection**: Enabled by default via `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)` so screen sharing / recording hides sensitive windows.
  - **Encrypted `.bauth` Backups**: Password-encrypted export/import with merge or overwrite.
  - **Bilingual UI (English / 中文)**: Defaults to system language (`zh-*` -> Chinese, English or other languages -> English) with instant live switching in Settings, Unlock dialog, and Tray menu.

## Installation & Build

### Download Release
Grab the latest Windows ZIP from [GitHub Releases](https://github.com/biu99sia/BubbleAuth/releases):
- **Standalone (`win-x64-standalone`)**: Single-file bundle, runs directly on Windows 10/11 without installing .NET.
- **Framework-Dependent (`win-x64-framework-dependent`)**: Ultra-small download (~2–4 MB), requires [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).

Encrypted vault (`vault.bauth`) and UI preferences (`settings.json`) are stored locally in `%LocalAppData%\BubbleAuth\`.

### Build from Source (Windows + .NET 8 SDK)

```powershell
git clone https://github.com/biu99sia/BubbleAuth.git
cd BubbleAuth
dotnet build BubbleAuth.sln -c Release
dotnet test BubbleAuth.sln -c Release
```

The built executable is located at `src\BubbleAuth.App\bin\Release\net8.0-windows10.0.19041.0\BubbleAuth.exe`.

## Security

See [SECURITY.md](SECURITY.md) for the cryptographic specification, threat model, and vulnerability reporting process.

## License

[MIT](LICENSE)

---

## 中文说明

**BubbleAuth** 是一款基于原生 .NET 8 WPF 开发的 **Windows 10/11 超迷你纯离线 2FA（Google Authenticator 兼容）桌面验证器**，专为替代体积偏大的传统桌面验证器而设计。

### 核心特性
- **极致小巧悬浮气泡（0～3 个外显）**：锁定态仅 `38×38 px` 锁头圆球；0 外显为 `40×40 px` 盾牌圆球；1 个外显为 `~138×34 px` 紧凑胶囊；最多可选 3 个账号外显在气泡上，点击即可直接复制验证码。
- **鼠标悬停展开全部**：鼠标移至气泡上自动智能展开全部账号列表，支持实时搜索、星标切换外显（最多 3 个）、快捷添加、锁定与设置。
- **跨多屏混合 DPI 丝滑拖动**：采用 `PerMonitorV2` 与 Win32 物理像素拖拽，在 125% 主屏与 100% 副屏（含负坐标左侧屏）之间任意拖动不跳跃不变形，重启自动记忆位置。
- **严格锁定与多元解锁**：每次关闭重开、手动锁定或 `Win+L` 锁屏立即清零内存密钥并锁定；支持 **Windows Hello（指纹 / 人脸 / PIN / 开机密码）**、**自定义主密码** 或 **混合双槽模式**（AES-256-GCM + PBKDF2 600,000 次迭代 + DPAPI）。
- **多种离线导入方式**：支持 **跨多屏框选扫二维码**、粘贴/选择二维码图片、手动输入密钥 / `otpauth://`、以及 Google Authenticator 官方离线导出码（`otpauth-migration://`）批量导入。支持 Google、Microsoft（选择“使用其他身份验证器应用”）、GitHub、AWS、Cloudflare 等所有标准 TOTP 平台。
- **隐私与合规保障**：代码全程零联网、绝不触发封号风险；复制验证码不进 `Win+V` 剪贴板历史且 15 秒自动清除；支持一键开关 **防截屏/防投屏保护**、加密 `.bauth` 备份导出/恢复、以及 **跟随系统 / 中英文实时切换**（非中英系统默认英文）。
