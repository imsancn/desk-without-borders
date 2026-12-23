# DWB (Desk without Borders) v1.0.0

基于微软开源仓库 [`microsoft/PowerToys`](https://github.com/microsoft/PowerToys) `main` 分支最新源码（提交 `9c158304dc9e30ab2cc28c7e3c86a089a8db6fd2`，`2026-12-23`）剥离 PowerToys 运行时与 C++/WinRT 依赖后独立演进与编译，保留经典设置窗口与首次配对向导，并提供完整简体中文界面。

- 作者 / 维护者：[`imsancn`](https://github.com/imsancn)
- 项目仓库：[`imsancn/desk-without-borders`](https://github.com/imsancn/desk-without-borders)
- 当前版本：`v1.0.0`
- 开源协议：MIT（见 `LICENSE`）
- 目标平台：Windows 10 / 11（64 位 `win-x64`）
- 工具链：`.NET 11 SDK`（`11.0.101`）
- 配置文件：`%LOCALAPPDATA%\DWB\settings.json`（首次启动时会自动从旧版 `%LOCALAPPDATA%\MouseWithoutBorders\settings.json` 进行一次性迁移，并保留原文件作为备份）
- 日志目录：`%LOCALAPPDATA%\DWB\Logs\`

---

## 主要特性与改进

- **独立轻量化**：脱离 PowerToys 与 C++/WinRT 运行时，提供框架依赖版与自包含零依赖版两种发布包。
- **完整简体中文**：主窗口、配置向导、关于页及系统托盘菜单均已完成简体中文化。
- **角色化配对向导**：区分服务端与客户端引导流程——服务端展示可复制密钥、本机名、局域网 IPv4 及实时连接状态；客户端支持粘贴密钥、直接填写 IPv4/IPv6、实时校验与失败返回重试。
- **配置可靠性与诊断增强**：原子化配置持久化、自动写入 IP 映射，并提供更明确的密钥校验与连接故障提示。
- **平滑迁移**：从旧版独立构建升级到 DWB 时，自动迁移 `%LOCALAPPDATA%\MouseWithoutBorders\settings.json` 至 `%LOCALAPPDATA%\DWB\settings.json`。
- **跨屏光标边缘停留（Raw Input）**：通过 Windows Raw Input 捕获物理鼠标相对位移，鼠标跨屏切换到其他电脑时自然停留在离开屏幕的边缘位置，切回本机时衔接更顺滑。
- **高权限应用兼容（UIPI）**：支持托盘一键 **以管理员身份重启** 及设置中 **以管理员身份运行**，解决客户端管理员权限应用或游戏内鼠标只能移动无法点击的问题。

---

## v1.0.0 版本更新说明

- **品牌更名与首个正式版**：正式更名为 **DWB (Desk without Borders)**，并发布首个独立正式版本 `v1.0.0`。
- **可执行文件与服务重命名**：主程序、辅助进程、可选服务分别更名为 `DWB.exe`、`DWBHelper.exe`、`DWBService.exe`，Windows 服务名更名为 `DWB.Service`。
- **配置与日志路径升级**：配置与日志目录迁至 `%LOCALAPPDATA%\DWB\`（跨屏桌面文件默认保存至 `桌面\DWB\`）；首次启动会自动从旧版 `%LOCALAPPDATA%\MouseWithoutBorders\settings.json` 执行一次性迁移并保留原文件备份。
- **跨屏切换体验优化**：改用 Windows Raw Input 保持光标停留在离开屏幕的边缘位置。
- **版本化打包命名**：发布目录与压缩包名称自动嵌入版本号（`DWB-v1.0.0-FrameworkDependent-win-x64.zip` / `DWB-v1.0.0-SelfContained-win-x64.zip`）。

---

## 两个发布版本对比

| 版本目录 / 压缩包 | 目标机前置要求 | 特点 |
| :--- | :--- | :--- |
| `DWB-v1.0.0-FrameworkDependent-win-x64`（`.zip`：`DWB-v1.0.0-FrameworkDependent-win-x64.zip`） | 需安装 **.NET 11 Desktop Runtime (x64)** | 体积小巧，适合多台电脑已装运行库时使用 |
| `DWB-v1.0.0-SelfContained-win-x64`（`.zip`：`DWB-v1.0.0-SelfContained-win-x64.zip`） | **零依赖** | 自带运行时，解压即用，适合拷贝到新电脑绿色运行 |

两个版本都包含以下 3 个可执行文件（共享同一目录，功能与性能完全一致）：
- `DWB.exe`：主程序（系统托盘、设置窗口、配置向导、键鼠控制与网络通信）
- `DWBHelper.exe`：辅助进程（剪贴板与文件跨屏拖拽协作）
- `DWBService.exe`：可选 Windows 服务进程（仅在需要跨锁屏 / UAC 界面控制时安装）

> 若运行小体积依赖运行库版提示缺少运行库，请前往微软官网下载安装 **.NET 11.0 Desktop Runtime (Windows x64)**：<https://dotnet.microsoft.com/download/dotnet/11.0>

---

## 重要协议兼容性提示

最新版 PowerToys `main` 源码已将通信协议升级为 **AES-GCM + 100,000 次 PBKDF2 认证流**（`AuthenticatedStream`），安全性显著高于 2024 年的 Microsoft Garage 旧版 `2.2.1.327`：
- **不兼容** 旧版 Garage `2.2.1.327`
- 请在**所有需要互联的电脑**上统一使用 DWB（或同代 PowerToys Mouse without Borders）

---

## 快速配置指南

> **运行目录提示**：请将发布包解压/复制到普通用户目录（如 `D:\Tools\DWB\` 或桌面）后运行；不要直接放在带有 Windows `Low Mandatory Level`（低完整性标签）的目录中运行，否则系统会限制程序写入 `%LOCALAPPDATA%` 配置文件与启动 Helper 进程。

### 1. 服务端（主机端）设置（第一台电脑）
1. 双击运行 `DWB.exe`。
2. 首次启动会自动弹出配置向导，选择服务端流程（**作为服务端（第一台主机）**）。
3. 向导会显示可复制的 **安全密钥**、**本机电脑名称**、**局域网 IPv4 地址** 及实时监听/连接状态，保持此窗口打开（也可点击稍后配对进入主界面）。

### 2. 客户端（副机端）设置（第二台及更多电脑，最多 4 台）
1. 在副机运行 `DWB.exe`。
2. 在向导中选择客户端流程（**作为客户端**）。
3. 粘贴或输入主机显示的 **安全密钥**（忽略空格）与 **对方电脑名称**（或直接填写对方 **IPv4/IPv6 地址**），点击 **连接**。
4. 若校验或连接失败，向导会提示具体原因并保留已输入内容，支持返回重试；连接成功后依次点击 **下一步** → **完成**。

### 3. 调整计算机矩阵布局
1. 右键点击右下角系统托盘中的 DWB 图标，选择 **设置**（或左键单击托盘图标）。
2. 在 **计算机设置** 标签页中，拖动电脑图标使其与物理显示器摆放顺序一致。
   - 左右摆放：保持默认单行横向排列。
   - 上下摆放：勾选左下角 **双行布局**。
3. 点击 **应用** 保存生效。

### 4. 常用默认快捷键
可在设置窗口 **其他选项 → 快捷键设置** 中直接修改：

| 快捷键 | 功能 |
| :--- | :--- |
| `Ctrl + Alt + F1~F4`（或 `1~4`） | 切换键鼠控制权到第 1～4 台电脑 |
| `Ctrl + Alt + L`（连续按两次） | 锁定所有电脑 |
| `Ctrl + Alt + R` | 重新连接其他电脑 |
| `Ctrl + Alt + E` | 快速切换启用/禁用“轻松鼠标” |
| 多播模式（默认禁用，可在设置中选择按键） | 同步向所有已连接电脑发送键鼠操作 |

### 5. 常见问题排查
- **无法连接 / 连接超时**：
  - 确认所有电脑位于同一局域网（非访客隔离 / AP 隔离网络）。
  - 在 **Windows 安全中心 → 防火墙和网络保护 → 允许应用通过防火墙** 中放行 `DWB.exe`（专用/公用网络）。
- **通过计算机名解析失败**：
  - 切换到设置窗口的 **IP 映射** 标签页，按 `电脑名 IP地址` 格式逐行填写（可在 `cmd` 中运行 `ipconfig` 查询 IPv4 地址），例如：
    ```text
    MyLaptop 192.168.1.50
    MyDesktop 192.168.1.51
    ```
- **客户端某些应用或游戏内鼠标只能移动无法点击（UIPI 权限限制）**：
  - 目标窗口以管理员权限运行时，普通权限的客户端会被 Windows UIPI 拦截输入。
  - 可在托盘菜单点击 **以管理员身份重启**，或在设置中勾选 **以管理员身份运行** 后重启生效。
- **锁屏界面 / UAC 弹窗无法控制**（可选）：
  - 以管理员身份运行 PowerShell，在程序目录执行 `.\install-service.ps1 -Install` 注册 `DWB.Service`（卸载用 `-Uninstall`）。

---

## 从源码重新编译

本仓库已完整脱离 PowerToys 工程结构，只需安装 **.NET 11 SDK** 即可在根目录一键编译打包两个版本（自动读取 `Directory.Build.props` 中的 `<Version>`，也支持通过 `-Version` 参数覆盖）：

```powershell
.\scripts\build-all.ps1
```

若系统 PowerShell 执行策略限制直接运行脚本，可使用：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-all.ps1
```

可选参数：
- `-Version <version>`：手动覆盖发布包版本号（默认读取 `Directory.Build.props` 中的 `<Version>`）。
- `-SkipZip`：仅输出解压目录，跳过生成 `.zip` 压缩包。

产物将输出到 `dist\` 目录（含解压版文件夹与带版本号的 `.zip` 压缩包）。

---

## 作者与致谢

- 原作者：Truong Do (Đỗ Đức Trường)
- 上游项目：[Microsoft PowerToys - Mouse without Borders](https://github.com/microsoft/PowerToys/tree/main/src/modules/MouseWithoutBorders)（MIT License）
- DWB (Desk without Borders) 作者 / 维护者：[`imsancn`](https://github.com/imsancn)（仓库：[`imsancn/desk-without-borders`](https://github.com/imsancn/desk-without-borders)）
