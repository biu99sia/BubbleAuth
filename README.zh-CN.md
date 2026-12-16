[English](README.md) | **简体中文**

# BubbleAuth

**仅支持 Windows 10 / Windows 11（64 位 x64）**

BubbleAuth 是一款离线桌面验证器，可在本机生成基于时间的一次性验证码（TOTP）。置顶的悬浮气泡最多能显示 3 个常用账号的验证码。把鼠标移到气泡上即可查找其他账号，单击验证码就能复制。

应用基于原生 .NET 8 WPF 开发，通过 WinRT 调用 Windows Hello，并使用 Windows DPAPI 和 Win32 API。

## 下载与安装

前往 [GitHub Releases](https://github.com/biu99sia/BubbleAuth/releases)，从以下三个版本中任选一个。文件名中的 `vX.Y.Z` 代表版本号。

| 版本 | 文件名 | 使用方法 |
| --- | --- | --- |
| **`.exe` 安装向导（推荐）** | `BubbleAuth-Setup-vX.Y.Z-win-x64.exe` | 按向导安装，自动创建开始菜单快捷方式，也可勾选创建桌面图标。无需另装 .NET。 |
| 绿色免装单文件 `.exe` | `BubbleAuth-vX.Y.Z-win-x64-standalone.exe` | 下载后直接运行，无需安装应用或另装 .NET。 |
| 超迷你 `.zip` | `BubbleAuth-vX.Y.Z-win-x64-framework-dependent.zip` | 需要 [x64 版 .NET 8 桌面运行时](https://dotnet.microsoft.com/zh-cn/download/dotnet/8.0)。完整解压后运行 `BubbleAuth.exe`。 |

如需校验文件，可在 PowerShell 中用 `Get-FileHash` 计算下载文件的 SHA-256 值，再与同一版本的 `SHA256SUMS.txt` 逐一核对。

三个版本共用 `%LocalAppData%\BubbleAuth\` 下的加密数据文件 `vault.bauth` 和设置文件 `settings.json`。升级或卸载会保留账号数据。**换电脑时**，请先在「设置 → 备份与恢复」中导出加密备份。单独复制免装版程序不会带走账号。

## 界面截图

**气泡形态**　从左到右依次为锁定、解锁后无外显账号、外显 1 个账号和外显 3 个账号。圆环表示验证码刷新前的剩余时间。

![锁定时为 38 × 38，无外显时为 40 × 40，外显一个账号时为 138 × 34，外显三个账号时为 150 × 82](docs/images/bubble-modes.png)

**悬停展开**　可按服务名或账号名搜索，点击星标即可添加或取消外显。下图用同一组演示账号对比英文和简体中文界面。

![中英文账号列表均显示 Google、GitHub、Microsoft 和 Cloudflare，气泡中外显 Google 验证码](docs/images/hover-flyout.png)

**气泡与安全设置**　左侧可切换语言、调整外显账号顺序。右侧可设置防截屏保护、自动上锁、剪贴板清除时间和解锁方式。

![左侧是气泡与外显选项，右侧是安全与锁定选项](docs/images/settings-security.png)

## 核心功能

- **离线添加账号**　点击 **＋**，在屏幕上框选二维码，粘贴或打开二维码图片，也可输入 Base32 密钥或 `otpauth://totp/` 链接。支持通过 Google Authenticator 导出的迁移二维码（`otpauth-migration://`）批量导入。
- **多屏拖动**　支持在缩放比例不同的显示器之间拖动气泡。可调节不透明度、悬停展开和移出收起的延迟，并随时切换中英文。
- **剪贴板保护**　复制验证码时，应用会请求 Windows 将其排除在剪贴板历史记录和云同步之外。默认 15 秒后，如果剪贴板内容仍是该验证码，应用会将其清除。
- **解锁与自动上锁**　每次启动时账号库都处于锁定状态。可选 Windows 系统认证、自定义密码，或允许两种方式任选其一的混合模式。支持空闲自动上锁，也可在 Windows 锁屏或会话断开时立即上锁。
- **加密备份与恢复**　导入受密码保护的 `.bauth` 备份时，可选择合并并跳过重复账号，或覆盖当前全部账号。

## 兼容性

BubbleAuth 支持符合 RFC 6238 的 6 位或 8 位 TOTP 验证码，支持 SHA-1、SHA-256 和 SHA-512。Google、GitHub、AWS 和 Cloudflare 等服务可选择「验证器应用」方式。绑定 Microsoft 账号时，如有「使用其他身份验证器应用」（Use a different authenticator app）选项，请选择它来获取 TOTP 二维码。

不支持推送审批、Steam Guard 专用验证码、FIDO2 通行密钥或基于计数器的 HOTP。

## 安全与零联网设计

验证码在本机生成，无需联网或注册云端账号，应用不发送遥测数据。账号库采用 AES-256-GCM 加密，自定义密码通过 PBKDF2-HMAC-SHA256 迭代 600,000 次派生密钥。Windows 认证模式和混合模式还可使用由当前 Windows 用户的 DPAPI 保护的密钥解锁。

为方便远程操作，防截屏和防投屏保护**默认关闭**，升级时会保留已保存的设置。若要让支持此功能的捕获工具隐藏 BubbleAuth 窗口，可在「设置 → 安全与锁定」中开启保护。如果远程操作时看不到窗口，请右键单击系统托盘图标，关闭「防截屏 / 防投屏保护」。账号库锁定时也可以这样操作。

有关 Windows 认证的安全边界、威胁模型和漏洞私密报告方式，请参阅 [SECURITY.md](SECURITY.md)。

## 从源码构建

在 Windows x64 上安装 Git 和 [.NET 8 SDK](https://dotnet.microsoft.com/zh-cn/download/dotnet/8.0)，然后在 PowerShell 中运行以下命令。

```powershell
git clone https://github.com/biu99sia/BubbleAuth.git
cd BubbleAuth
dotnet restore BubbleAuth.sln
dotnet build BubbleAuth.sln -c Release --no-restore
dotnet test BubbleAuth.sln -c Release --no-build
```

生成的程序位于 `src\BubbleAuth.App\bin\Release\net8.0-windows10.0.19041.0\BubbleAuth.exe`。

## 许可证

[MIT 许可证](LICENSE)
