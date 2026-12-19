# 私密上传（PrivateUpload）

一个在局域网内让手机和电脑互相传文件、传文字的 Windows 绿色小工具。电脑端运行一个自带 HTTP 服务的单文件程序，手机用浏览器扫码或输入地址即可使用；无需安装手机 App、无需 Node.js/Python、不经过云服务，也不会向局域网广播设备。

当前版本：**v1.2.0**（Windows x64，.NET 9 WinForms 自包含单文件） · 许可：[MIT](LICENSE)

## 下载

- 最新发布：[Releases](https://github.com/PhilYuMo/private-upload/releases/latest)
- v1.2.0 附件：[PrivateUpload-v1.2.0.exe](https://github.com/PhilYuMo/private-upload/releases/download/v1.2.0/PrivateUpload-v1.2.0.exe)（约 46 MB，绿色单文件，无需安装 .NET）
- SHA-256：`73DF2198293A0767AE6848F91F30FBE9DA62354B055FC8BCC34FA3A97A4D17C3`

下载后可直接重命名为 `私密上传.exe` 使用。程序未做代码签名，Windows SmartScreen/UAC 可能提示“未知发布者”；首次放行防火墙时也会弹 UAC，确认来源后继续即可。

> Release 附件是干净程序，不含任何配置。首次运行会在 exe 同目录生成 `PrivateUpload.config.json`（含明文访问凭证），请勿分享该文件。

## 功能

- **手机 → 电脑：上传文件**：手机扫码或打开访问地址，选择文件后自动保存到电脑指定目录；保留原文件名、内容、修改时间；重名自动加 ` (1)`。
- **手机 → 电脑：发送文字**：手机粘贴或输入文字（最多 10000 字）发送；电脑保存为 `保存目录\文字消息\文字-日期-时间.txt`，并显示在电脑的“手机互传”窗口，可复制到电脑剪贴板。
- **电脑 → 手机：发送文件**：在电脑“手机互传”窗口添加一个或多个文件；手机端“电脑文件”页签点击下载。文件不复制，直接读取电脑上的原文件；原文件丢失时手机显示“已失效”。
- 访问地址与密码：随机生成、可复制、密码可显示/隐藏；支持自定义修改密码（4–32 位字母、数字或英文符号）和一键生成随机密码；改密或重新生成后旧密码与旧登录会话立即失效。
- 二维码离线生成；网络变化自动刷新地址；支持多网卡选择；端口自动避让。
- 登录自启（当前用户 Run 项）；关闭窗口最小化到托盘继续运行。
- 防火墙：首次启动或端口变化时通过 UAC 自动添加规则，仅允许本地子网访问。

## 目录结构

```
PrivateUpload/
├─ src/PrivateUpload/           C# WinForms 源码与项目文件
│  ├─ Assets/                   内嵌 HTML / 图标 / 帮助文本
│  └─ PrivateUpload.csproj
├─ release/
│  ├─ 使用说明.txt              用户使用说明
│  └─ THIRD-PARTY-NOTICES.txt   QRCoder（MIT）许可声明
├─ LICENSE                      MIT License
├─ .gitignore
└─ README.md
```

编译产物（exe）、本机运行生成的 `PrivateUpload.config.json`、`PrivateUpload.shared.json` 和临时/测试目录不纳入仓库；预编译版本请从 Releases 下载。

## 构建与发布

需要 Windows x64 和 .NET SDK 9。

```powershell
cd src\PrivateUpload
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained true -o ..\..\publish
```

产物为 `publish\PrivateUpload.exe`，可复制并重命名为 `私密上传.exe` 后使用。首次运行会自动生成 `PrivateUpload.config.json` 并弹出设置向导。

NuGet 依赖：`QRCoder` 1.9.0（MIT）；许可声明见 [release/THIRD-PARTY-NOTICES.txt](release/THIRD-PARTY-NOTICES.txt)。

## 首次使用

1. 将 exe 放到任意可写目录并双击运行，按向导选择保存目录（默认 `D:\Private Share`；无 D 盘时回退到用户目录）和是否登录自启。
2. 首次启动会弹 UAC 放行 Windows 防火墙端口。
3. 手机连接与电脑相同的局域网或热点，扫码/输入访问地址；首次需要输入访问密码。
4. 电脑端“手机互传...”按钮用于管理电脑 → 手机的文件列表，以及查看/复制手机发来的文字。

更完整说明见 [release/使用说明.txt](release/使用说明.txt)。

## 安全与隐私注意

- 页面走局域网 HTTP（未加密）；访问地址中的随机路径和访问密码就是访问凭证，不要外传或截图分享。
- 防火墙规则只允许本地子网访问，请不要把端口映射到公网；公司 Wi-Fi 的客户端隔离无法由程序绕过。
- `PrivateUpload.config.json` 明文保存访问路径与密码；`PrivateUpload.shared.json` 保存本机文件绝对路径；手机文字以明文 txt 保存在“文字消息”文件夹。请勿把它们提交到版本库或随程序目录一起外发。
- 手机页面需要手动粘贴文字（HTTP 页面无法自动读取手机剪贴板）；收到文字不会自动覆盖电脑剪贴板，也没有托盘弹窗通知，需打开“手机互传”窗口查看最近 50 条。
- 发送列表最多 200 个文件，保存的是绝对路径；换电脑或移动/删除原文件后会失效；下载不支持断点续传。
- 手机端无需安装 App，使用系统浏览器即可。

## 版本记录

- **v1.2.0**：新增手机发送文字、电脑给手机传文件（手机端“上传文件 / 发送文字 / 电脑文件”三页签；电脑端“手机互传”窗口）。
- **v1.1.0**：新增自定义/修改密码、一键生成随机密码；改密后旧登录会话立即失效。
- **v1.0.0**：完整独立 Windows 单文件程序（上传、二维码、登录密码、防火墙、自启、托盘）。

## 许可

本项目采用 [MIT License](LICENSE) 开源，Copyright (c) 2026 PhilYuMo。

第三方依赖 QRCoder 1.9.0 采用 MIT License，许可声明见 [release/THIRD-PARTY-NOTICES.txt](release/THIRD-PARTY-NOTICES.txt)。
