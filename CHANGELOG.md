# 桌无界 (Desk without Borders) 更新日志

**语言 / Language:** **简体中文** | [English](CHANGELOG.en.md) · [返回说明文档](README.md)

---

## v1.8.1

1. **GitHub Release 自动附带中英文更新日志**：新增 `scripts/extract-release-notes.ps1` 并在 `.github/workflows/release.yml` 中集成，推送版本标签自动发布时自动从 `CHANGELOG.md` 与 `CHANGELOG.en.md` 提取对应版本的中英文更新日志，并附带 `full` / `lite` 下载说明与 SHA-256 校验指引。
2. **支持手动回填历史标签发布说明**：`release.yml` 的 `workflow_dispatch` 新增可选 `tag` 参数，便于按需重新生成或补齐指定标签的 Release 说明与产物。

---

## v1.8.0

1. **升级至 .NET 10 LTS**：目标框架由 `.NET 11` 切换为长期支持版本 `.NET 10 LTS`（`net10.0-windows10.0.26100.0`，运行时依赖 `10.0.16`），大幅降低精简版（`lite`）的运行库安装门槛。
2. **开机自动启动**：在「操控与剪贴板 → 系统与外观」新增开机自启开关（`StartupManager`），自动适配三种运行模式——普通模式使用 `HKCU\Run\Desk without Borders`、管理员模式使用计划任务 `\DeskWithoutBorders\AutoStart` 免 UAC 静默提权、服务模式配置 `DWB.Service` 自动启动并清理旧启动项（自动兼容迁移旧 `DWB` 启动项）；支持便携版路径自动更新与 `uninstall.ps1` 一键卸载清理。
3. **一键放行核心通信端口（TCP 15100/15101）**：在「网络与 IP → 网络安全」新增 Windows 防火墙 TCP 入站规则开关，解决公用网络或误拒弹窗导致的连接失败问题。
4. **手动检查更新**：在「关于」页新增「检查更新」按钮（仅在用户点击时请求 GitHub Releases API），有新版本时展示摘要并引导至发布页下载。
5. **服务与辅助进程日志完善**：为 `DWBService` 与 `DWBHelper` 接入统一日志目录及全局未捕获异常记录，可在内置日志查看器中完整排障。
6. **正式发版工程化**：将 `DWB.exe.manifest` 改为嵌入主程序（启用 Common-Controls v6 并消除版本漂移），清理 12 个已停用的历史遗留源码文件；`scripts/build-all.ps1` 自动生成 `DeskWithoutBorders-v*-SHA256SUMS.txt` 校验文件；发布包命名升级为 `DeskWithoutBorders-v1.8.0-x64-*.zip` 并统一对外英文展示名为 `Desk without Borders`（底层可执行文件、配置目录与服务名仍保留 `DWB` 保持无缝升级）；新增 GitHub Actions CI（编译+单测）与 Tag 自动 Release 流水线。
7. **单元测试扩展**：新增 `StartupManagerTests`、`TcpFirewallRuleMatching` 与 `UpdateCheckerTests`。

---

## v1.7.0

1. **性能监控新增鼠标回报率监测**：新增 `PollingRateMonitor` 与 40×7 点阵分布卡片（`FluentPollingRateCard`），支持 125–8000 Hz 实时读数、自动识别档位、`±10%` 内占比统计、按 `Esc` 快捷停止，同步集成至置顶性能浮窗与诊断快照报告。
2. **允许局域网 Ping 检测（ICMPv4）设置项**：在“网络与 IP → 网络安全”新增 Windows 防火墙 ICMPv4 入站回显规则开关（`FirewallHelper`），支持多语言规则匹配与自动 UAC 提权，一键解决性能监控显示“ICMP 未响应”的问题。
3. **单元测试扩展**：新增 `PollingRateMeasurement` 与 `IcmpFirewallRuleMatching` 单元测试。

---

## v1.6.0

1. **服务模式管理增强**：新增 `ServiceModeManager` 统一管理 `DWB.Service` 安装、启停与交互会话配置路径解析，优化服务进程拉起逻辑以及系统服务/高权限场景下的主题与托盘图标适配。
2. **接收端批量鼠标移动注入**：新增 `ReceivedMouseMoves`，在远离屏幕边缘的安全区域批量提交连续同向相对位移，降低高频鼠标输入开销与抖动。
3. **TCP 传输层诊断**：新增 `TcpConnectionStats`（基于 Windows `SIO_TCP_INFO`），无侵入采集 RTT、在途字节、重传字节与超时次数并集成至性能趋势图与调试浮窗。
4. **打包后自动同步与测试扩展**：`scripts/build-all.ps1` 支持 `-SyncDir`、`-CloudUrl`、`-NoOpenCloud` 与 `scripts/upload.local.json`；新增 `ReceivedMoveTests` 并扩展分发器与回环单元测试。

---

## v1.5.0

1. **跨屏输入**：按连接隔离发送队列，切屏时按顺序发送切换通知和首次定位。断线时只释放该连接已成功注入的按键和鼠标按钮。
2. **剪贴板与文件传输**：接收端按连接组装图文，完整接收后再写入剪贴板。批量传输在键鼠活跃时动态调整发送速率。
3. **性能诊断**：设置页的“复制快照”增加输入处理、排队、写入和接收耗时的分位数统计。
4. **双语界面**：补全工具提示和错误对话框的翻译。

---

## v1.4.0

1. **中英双语界面与英文文档**：新增语言切换引擎与 `Language` 配置项（支持简体中文 / English / 跟随系统实时热切换），并新增英文说明文档 `README.en.md` 随发布包分发。
2. **跨屏键鼠低延迟优化**：引入独立出站输入分发器（`OutboundInputDispatcher`）、对端会话管理（`PeerSession`）与剪贴板重组器（`ClipboardAssembler`），降低跨屏移动延迟与抖动。
3. **性能诊断、调试浮窗与内置日志查看器**：新增 `DebugMode` 调试开关、实时性能指标与趋势图（`PerformanceDiagnostics` / `FluentPerfChart`）、桌面调试浮窗（`FrmDebugOverlay`）、内置日志查看器（`LogViewerService`）以及 `FluentToast` / `FluentToolTip` 提示组件。
4. **自动化单元测试**：新增 `tests/MouseWithoutBorders.UnitTests` 测试工程覆盖核心模块。

---

## v1.3.0

1. **开源协议切换为 GPL-3.0**：项目整体作品及衍生修改采用 GNU GPL v3.0 开源协议发布，新增 `THIRD_PARTY_NOTICES.md` 完整保留微软上游组件与第三方依赖的 MIT 许可声明，并随发布包一并分发。
2. **界面与托盘状态优化**：精简冗余配对按钮、权限横幅与无效托盘菜单项；托盘图标悬停提示实时显示各电脑连接状态圆点并完善 63 字符截断边界处理。
3. **说明文档完善**：新增深浅双主题主设置窗口、IP 主动配对向导及 6 位验证码确认弹窗的软件预览截图。

---

## v1.2.1

1. **连接与自动重连可靠性修复**：接受连接时避免阻塞式反向 DNS 解析；自动记录已连接局域网设备的可用 IPv4 到 IP 映射表；避免对同一设备发起重复并发连接/解析；修复子网校验与断线状态检测逻辑。
2. **配置持久化增强**：关键配对与设置变更支持同步落盘，程序退出时等待未完成保存任务落盘（`FlushPendingSaves`），并跳过无变化属性的冗余写入。

---

## v1.2.0

1. **中文品牌定名「桌无界」**：产品名正式升级为 **桌无界 (Desk without Borders)**，程序文件名、配置目录与服务标识继续沿用 `DWB` 保持完全兼容。
2. **Windows 11 Fluent Design 界面重构**：新增自绘 Fluent 控件库，全面重构设置窗口、配置向导、IP 配对确认弹窗、电脑矩阵卡片、关于页与系统托盘菜单。
3. **浅色 / 深色 / 跟随系统主题**：新增主题管理引擎与 `ThemeMode` 持久化设置（默认跟随系统），支持配置热重载与 DWM 沉浸式标题栏。
4. **全新品牌与托盘图标**：焕新应用图标与托盘连接状态图标。

---

## v1.1.0

1. **IP 主动配对与 6 位验证码确认**：复用现有 `15101` 端口，基于 `ECDH P-256 + HKDF-SHA256 + AES-256-GCM` 临时加密通道，双方核对 6 位验证码并点击确认后自动同步加密密钥、IP 映射与计算机矩阵。
2. **复用配置向导**：设置窗口「通过 IP 配对...」与系统托盘「通过 IP 配对电脑...」直接复用配置向导且保留现有已配对电脑与连接，同时保留手动密钥配对作为备用模式。
3. **发布包命名简化与卸载清理脚本**：打包命名简化为 `DWB-v1.1.0-x64-lite.zip` / `DWB-v1.1.0-x64-full.zip`，并随包提供 `uninstall.ps1` 一键卸载与旧版残留清理脚本。

---

## v1.0.0

1. **品牌更名与首个正式版**：正式更名为 **DWB (Desk without Borders)**，并发布首个独立正式版本 `v1.0.0`。
2. **可执行文件与服务重命名**：主程序、辅助进程、可选服务分别更名为 `DWB.exe`、`DWBHelper.exe`、`DWBService.exe`，Windows 服务名更名为 `DWB.Service`。
3. **配置与日志路径升级**：配置与日志目录迁至 `%LOCALAPPDATA%\DWB\`（跨屏桌面文件默认保存至 `桌面\DWB\`）；首次启动会自动从旧版 `%LOCALAPPDATA%\MouseWithoutBorders\settings.json` 执行一次性迁移并保留原文件备份。
4. **跨屏切换体验优化**：改用 Windows Raw Input 保持光标停留在离开屏幕的边缘位置。
5. **版本化打包命名**：发布目录与压缩包名称采用简明版本号命名（`DWB-v1.0.0-x64-lite.zip` = 精简版，需 .NET 运行库；`DWB-v1.0.0-x64-full.zip` = 完整版，自带运行库、解压即用）。
