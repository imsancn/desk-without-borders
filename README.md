# 桌无界 (Desk without Borders) v1.4.0

**语言 / Language:** **简体中文** | [English](README.en.md)

基于微软开源仓库 [`microsoft/PowerToys`](https://github.com/microsoft/PowerToys) `main` 分支最新源码（提交 `9c158304dc9e30ab2cc28c7e3c86a089a8db6fd2`，`2026-12-23`）剥离 PowerToys 运行时与 C++/WinRT 依赖后独立演进与编译，保留经典设置窗口与首次配对向导，并提供完整简体中文界面。

- 中文名称：**桌无界**（英文简称与程序/目录/服务标识沿用 **`DWB`**）

- 作者 / 维护者：[`imsancn`](https://github.com/imsancn)
- 项目仓库：[`imsancn/desk-without-borders`](https://github.com/imsancn/desk-without-borders)
- 当前版本：`v1.4.0`
- 开源协议：GPL-3.0（见 `LICENSE`；上游微软组件 MIT 声明见 `THIRD_PARTY_NOTICES.md`）
- 目标平台：Windows 10 / 11（64 位 `win-x64`）
- 工具链：`.NET 11 SDK`（`11.0.101`）
- 配置文件：`%LOCALAPPDATA%\DWB\settings.json`（首次启动时会自动从旧版 `%LOCALAPPDATA%\MouseWithoutBorders\settings.json` 进行一次性迁移，并保留原文件作为备份）
- 日志目录：`%LOCALAPPDATA%\DWB\Logs\`

---

## 软件界面预览

| 浅色主题 · 设备与连接 | 深色主题 · 设备与连接 |
| :---: | :---: |
| ![浅色主题主界面](docs/images/preview-light.png) | ![深色主题主界面](docs/images/preview-dark.png) |
| **快速配对向导（IP 主动配对）** | **6 位验证码确认弹窗** |
| ![快速配对向导](docs/images/preview-wizard.png) | ![配对确认弹窗](docs/images/preview-pairing-confirm.png) |

---

## 主要特性与改进

- **独立轻量化**：脱离 PowerToys 与 C++/WinRT 运行时，提供框架依赖版与自包含零依赖版两种发布包。
- **现代化 Fluent 界面与深浅主题**：采用 Windows 11 Fluent Design 风格与自绘控件重构全部窗口与托盘菜单，支持浅色 / 深色 / 跟随系统主题自动切换，并配备全新品牌与状态图标。
- **完整简体中文**：主窗口、配置向导、关于页及系统托盘菜单均已完成简体中文化。
- **IP 主动配对与验证码确认**：无需再复制粘贴 16 位密钥——只需在一台电脑输入另一台电脑的局域网 IP（或电脑名）即可发起配对，双方屏幕显示相同的 6 位验证码（ECDH P-256 + HKDF + AES-256-GCM 加密通道），点击确认后自动完成密钥同步与 IP 映射；同时保留手动密钥配对作为备用与兼容模式。
- **配置可靠性与诊断增强**：原子化配置持久化、自动写入 IP 映射，并提供更明确的密钥校验与连接故障提示。
- **平滑迁移**：从旧版独立构建升级到桌无界（DWB）时，自动迁移 `%LOCALAPPDATA%\MouseWithoutBorders\settings.json` 至 `%LOCALAPPDATA%\DWB\settings.json`。
- **跨屏光标边缘停留（Raw Input）**：通过 Windows Raw Input 捕获物理鼠标相对位移，鼠标跨屏切换到其他电脑时自然停留在离开屏幕的边缘位置，切回本机时衔接更顺滑。
- **高权限应用兼容（UIPI）**：支持托盘一键 **以管理员身份重启** 及设置中 **以管理员身份运行**，解决客户端管理员权限应用或游戏内鼠标只能移动无法点击的问题。

---

## v1.4.0 版本更新说明

- **中英双语界面与英文文档**：新增语言切换引擎与 `Language` 配置项（支持简体中文 / English / 跟随系统实时热切换），并新增英文说明文档 `README.en.md` 随发布包分发。
- **跨屏键鼠低延迟优化**：引入独立出站输入分发器（`OutboundInputDispatcher`）、对端会话管理（`PeerSession`）与剪贴板重组器（`ClipboardAssembler`），降低跨屏移动延迟与抖动。
- **性能诊断、调试浮窗与内置日志查看器**：新增 `DebugMode` 调试开关、实时性能指标与趋势图（`PerformanceDiagnostics` / `FluentPerfChart`）、桌面调试浮窗（`FrmDebugOverlay`）、内置日志查看器（`LogViewerService`）以及 `FluentToast` / `FluentToolTip` 提示组件。
- **自动化单元测试**：新增 `tests/MouseWithoutBorders.UnitTests` 测试工程覆盖核心模块。

---

## v1.3.0 版本更新说明

- **开源协议切换为 GPL-3.0**：项目整体作品及衍生修改采用 GNU GPL v3.0 开源协议发布，新增 `THIRD_PARTY_NOTICES.md` 完整保留微软上游组件与第三方依赖的 MIT 许可声明，并随发布包一并分发。
- **界面与托盘状态优化**：精简冗余配对按钮、权限横幅与无效托盘菜单项；托盘图标悬停提示实时显示各电脑连接状态圆点并完善 63 字符截断边界处理。
- **说明文档完善**：新增深浅双主题主设置窗口、IP 主动配对向导及 6 位验证码确认弹窗的软件预览截图。

---

## v1.2.1 版本更新说明

- **连接与自动重连可靠性修复**：接受连接时避免阻塞式反向 DNS 解析；自动记录已连接局域网设备的可用 IPv4 到 IP 映射表；避免对同一设备发起重复并发连接/解析；修复子网校验与断线状态检测逻辑。
- **配置持久化增强**：关键配对与设置变更支持同步落盘，程序退出时等待未完成保存任务落盘（`FlushPendingSaves`），并跳过无变化属性的冗余写入。

---

## v1.2.0 版本更新说明

- **中文品牌定名「桌无界」**：产品名正式升级为 **桌无界 (Desk without Borders)**，程序文件名、配置目录与服务标识继续沿用 `DWB` 保持完全兼容。
- **Windows 11 Fluent Design 界面重构**：新增自绘 Fluent 控件库，全面重构设置窗口、配置向导、IP 配对确认弹窗、电脑矩阵卡片、关于页与系统托盘菜单。
- **浅色 / 深色 / 跟随系统主题**：新增主题管理引擎与 `ThemeMode` 持久化设置（默认跟随系统），支持配置热重载与 DWM 沉浸式标题栏。
- **全新品牌与托盘图标**：焕新应用图标与托盘连接状态图标。

---

## v1.1.0 版本更新说明

- **IP 主动配对与 6 位验证码确认**：复用现有 `15101` 端口，基于 `ECDH P-256 + HKDF-SHA256 + AES-256-GCM` 临时加密通道，双方核对 6 位验证码并点击确认后自动同步加密密钥、IP 映射与计算机矩阵。
- **复用配置向导**：设置窗口「通过 IP 配对...」与系统托盘「通过 IP 配对电脑...」直接复用配置向导且保留现有已配对电脑与连接，同时保留手动密钥配对作为备用模式。
- **发布包命名简化与卸载清理脚本**：打包命名简化为 `DWB-v1.1.0-x64-lite.zip` / `DWB-v1.1.0-x64-full.zip`，并随包提供 `uninstall.ps1` 一键卸载与旧版残留清理脚本。

---

## v1.0.0 版本更新说明

- **品牌更名与首个正式版**：正式更名为 **DWB (Desk without Borders)**，并发布首个独立正式版本 `v1.0.0`。
- **可执行文件与服务重命名**：主程序、辅助进程、可选服务分别更名为 `DWB.exe`、`DWBHelper.exe`、`DWBService.exe`，Windows 服务名更名为 `DWB.Service`。
- **配置与日志路径升级**：配置与日志目录迁至 `%LOCALAPPDATA%\DWB\`（跨屏桌面文件默认保存至 `桌面\DWB\`）；首次启动会自动从旧版 `%LOCALAPPDATA%\MouseWithoutBorders\settings.json` 执行一次性迁移并保留原文件备份。
- **跨屏切换体验优化**：改用 Windows Raw Input 保持光标停留在离开屏幕的边缘位置。
- **版本化打包命名**：发布目录与压缩包名称采用简明版本号命名（`DWB-v1.0.0-x64-lite.zip` = 精简版，需 .NET 运行库；`DWB-v1.0.0-x64-full.zip` = 完整版，自带运行库、解压即用）。

---

## 两个发布版本对比

| 版本目录 / 压缩包 | 目标机前置要求 | 特点 |
| :--- | :--- | :--- |
| `DWB-v1.4.0-x64-lite`（`.zip`：`DWB-v1.4.0-x64-lite.zip`，精简版） | 需安装 **.NET 11 Desktop Runtime (x64)** | 体积小巧，适合多台电脑已装运行库时使用 |
| `DWB-v1.4.0-x64-full`（`.zip`：`DWB-v1.4.0-x64-full.zip`，完整版） | **零依赖** | 自带运行库，解压即用，适合拷贝到新电脑绿色运行 |

两个版本都包含以下 3 个可执行文件（共享同一目录，功能与性能完全一致）：
- `DWB.exe`：主程序（系统托盘、设置窗口、配置向导、键鼠控制与网络通信）
- `DWBHelper.exe`：辅助进程（剪贴板与文件跨屏拖拽协作）
- `DWBService.exe`：可选 Windows 服务进程（仅在需要跨锁屏 / UAC 界面控制时安装）

> 若运行小体积依赖运行库版提示缺少运行库，请前往微软官网下载安装 **.NET 11.0 Desktop Runtime (Windows x64)**：<https://dotnet.microsoft.com/download/dotnet/11.0>

---

## 重要协议兼容性提示

最新版 PowerToys `main` 源码已将通信协议升级为 **AES-GCM + 100,000 次 PBKDF2 认证流**（`AuthenticatedStream`），安全性显著高于 2024 年的 Microsoft Garage 旧版 `2.2.1.327`：
- **不兼容** 旧版 Garage `2.2.1.327`
- 请在**所有需要互联的电脑**上统一使用桌无界（DWB，或同代 PowerToys Mouse without Borders）

---

## 快速配置指南

> **运行目录提示**：请将发布包解压/复制到普通用户目录（如 `D:\Tools\DWB\` 或桌面）后运行；不要直接放在带有 Windows `Low Mandatory Level`（低完整性标签）的目录中运行，否则系统会限制程序写入 `%LOCALAPPDATA%` 配置文件与启动 Helper 进程。

### 1. 推荐方式：通过 IP 主动配对（无需复制密钥）
1. 在**两台电脑**上都双击运行 `DWB.exe`（防火墙放行后程序会自动监听端口 `15101`）。
2. 在**任意一台电脑**的配置向导首页（或之后通过托盘右键菜单 **通过 IP 配对电脑...** / 设置窗口 **通过 IP 配对...**）输入另一台电脑的局域网 IPv4 地址（向导首页已直接展示本机 IP 并支持一键复制），点击 **发起配对请求**。
3. 双方屏幕会同时弹出相同的 **6 位数字验证码**（基于 ECDH P-256 + AES-256-GCM 临时加密通道，复用现有 `15101` 端口，无需额外开端口）。
4. 核对验证码一致后，在接收方点击 **同意配对**，程序会自动完成加密密钥同步、IP 映射写入与计算机矩阵合并，并自动建立连接。

### 2. 备用方式：手动安全密钥配对
若需要与其他兼容版本的 PowerToys / 桌无界（DWB）配对，也可在配置向导首页底部选择：
- **显示本机密钥**：展示可复制的安全密钥、本机电脑名称与局域网 IP，等待对方连接。
- **输入密钥连接**：粘贴对方安全密钥并填写电脑名称或局域网 IP，点击 **连接服务端**。

### 3. 调整计算机矩阵布局
1. 右键点击右下角系统托盘中的桌无界图标，选择 **设置**（或左键单击托盘图标）。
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

## 卸载与清理历史版本 / 缓存

发布包已自带 `uninstall.ps1`（仓库路径 `scripts\uninstall.ps1`），可用于卸载桌无界（DWB）、清理历史 `Mouse without Borders` 版本残留及日志/临时/截图缓存：

```powershell
# 1. 仅预览将要清理的内容（不执行删除）
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1 -DryRun

# 2. 仅清理历史版本（MouseWithoutBorders / 旧版缓存与服务），保留当前 DWB
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1 -LegacyOnly

# 3. 清理历史版本、日志与缓存，但保留当前 DWB 配置文件 (settings.json)
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1 -KeepSettings

# 4. 完整清理（含当前 DWB 配置、日志、缓存、服务与启动项）
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1

# 5. 完整清理并同时删除当前程序目录自身（仅在发布目录生效）
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1 -RemoveAppDir
```

> 提示：若需要同时卸载 Windows 服务（`DWB.Service` / 旧版服务）或清理 `HKLM`、`Program Files`、Windows 事件日志源等系统级残留，请以 **管理员身份** 运行 PowerShell。若检测到旧版 Microsoft Garage `Mouse without Borders` MSI 安装，脚本会给出对应的卸载命令提示。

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
- 桌无界 (Desk without Borders / DWB) 作者 / 维护者：[`imsancn`](https://github.com/imsancn)（仓库：[`imsancn/desk-without-borders`](https://github.com/imsancn/desk-without-borders)）

---

## 开源协议

本项目整体作品及衍生修改采用 **GNU General Public License v3.0 (GPL-3.0)** 开源协议发布，完整正文见 [`LICENSE`](LICENSE)。

微软上游 `Mouse without Borders` 组件及第三方 NuGet 依赖的版权与 MIT 许可声明完整保留于 [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)。
