# 鼠标延迟优化实施记录

已完成代码改动、本机回归与 TCP 回环压测。真实有线和 Wi-Fi 下载场景、Windows 交互桌面与服务桌面仍待双机验收。实施依据为[原始设计](mouse-latency-optimization-plan.md)和[交叉评审](mouse-latency-optimization-review.md)。评审中的行号及复现实验对应改动前的源码。

## 解决了哪些问题

### 输入发送与切屏

- [输入回调](../src/MouseWithoutBorders/Class/InputHook.cs)读取[不可变配置](../src/MouseWithoutBorders/Class/InputSettings.cs)和已发布的连接表，提交值类型消息。正常鼠标移动不等待网络写入、磁盘保存或界面刷新。配置文件写入和重试使用独立的锁。只有完整的四格布局才连同排数和循环选项一起生效。
- [发送队列](../src/MouseWithoutBorders/Core/OutboundInputDispatcher.cs)按已认证的连接隔离。一个对端只选一条主连接。切换通知和首次绝对定位在同一把队列锁内入队，定位前不会插入点击、滚轮和按键。快捷键切换仍按原行为只发送定位。保留 WM_INPUT 相对移动、切出边缘停靠和连续 5 次缺少 Raw Input 时的钩子回退。
- [模拟输入](../src/MouseWithoutBorders/Class/InputSimulation.cs)为 SendInput 事件设置本机标记。钩子核对注入标志和指针宽度的额外信息，避免真实按键被当成回送事件。可选 WinRT 移动路径只在 100 ms 内匹配一次已注入的移动，仍需在实际桌面验证与其他辅助输入软件的交互。对应接口见 [MSLLHOOKSTRUCT](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-msllhookstruct)、[KBDLLHOOKSTRUCT](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-kbdllhookstruct) 和 [InjectedInputMouseInfo](https://learn.microsoft.com/en-us/uwp/api/windows.ui.input.preview.injection.injectedinputmouseinfo?view=winrt-28000)。
- [控制会话](../src/MouseWithoutBorders/Core/ControlSession.cs)绑定本次切换和实际连接。A→B→A→B 时，第一次去 B 的延迟回调不能撤销第二次控制。All-PC 从第一个按下到最后一个释放固定接收者，新连接从下一次手势开始。断线清理只释放该连接成功注入的按下事件。Explorer 拖拽用本次按下的编号匹配辅助窗口回调，辅助窗口失联时延迟释放最多约 1 秒。
- 每条发送队列有 256 个位置，普通输入至少预留 32 个位置给释放事件。写入结果未知、无安全容量或输入已排队 500 ms 时终止受影响的连接，放弃尚未完成的输入。单机控制回到本机，其他目标的发送线程可以继续。该选择可能中断手势，可避免向备用连接重放一次已经生效的点击。系统 TCP 缓冲区中已发出的数据无法撤回。

### 接收与剪贴板

- 保留 15101 消息、15100 批量传输、原有身份验证、32/64 字节帧及配对分流。每条消息连接只有一个[读取器](../src/MouseWithoutBorders/Core/MessageFrameReader.cs)。第一次读取可以等待，随后只取已缓存的完整消息，半帧留到下次。每轮最多 64 帧或约 2 ms，按顺序逐帧处理。两条已认证连接共享[同一对端的去重窗口](../src/MouseWithoutBorders/Core/PeerSession.cs)。移动和其他消息分开计数，分别最多保留 4096 和 1024 个编号，最长 10 秒。
- [即时图文](../src/MouseWithoutBorders/Core/ClipboardAssembler.cs)按连接组装，只在完整结束标记处去重和提交。类型冲突、超长、超过 30 秒未收到新片、内容版本失效或断线时丢弃。发送时冻结一次内容，所有目标复用同一份字节。压缩文本按实际字节数判断。保留 **1 MiB 即时发送上限**和 **30 秒懒拉取窗口**，保证 16 KiB 到 1 MiB 的图文仍能在 All-PC 和快捷键切换时直接送达。
- 旧端收到第 101 个穿插消息可能截断图文。发送端每次打包最多 8 KiB 的完整消息，同组最多穿插 80 个鼠标事件，按键、切屏定位和下一组复制等到结束帧后再发。低速链路连续发送大图时可能排队，严重时会触发上述连接保护。
- 文本格式和系统剪贴板操作在界面 STA 线程完成，位图先从接收流复制。可能触发粘贴的 V 或 Insert 按下时，若前一笔即时写入仍在进行，该对端的读取线程最多等待一次 250 ms。鼠标移动、松键及其他设备不主动等待写入。超时会记录日志并放行，系统剪贴板被长时间占用时仍可能粘贴旧内容。批量拉取没有远端提交确认。

### 文件传输与诊断

- [批量传输](../src/MouseWithoutBorders/Core/BulkTransfer.cs)使用最多 8 条专用后台线程，文件与内存图文都按 64 KiB 分块。只在发送端按对端的输入活动控制速率。活跃时初始预算为 8 MiB/s 或近期测得速率的 70%，每 125 ms 根据实际吞吐及排队、写入压力调整，范围 0.5 至 64 MiB/s。连续约 150 ms 没有输入后撤销限速。预算按每次传输计算。进度以 250 ms 为间隔刷新，保留最终状态、长度和结束标记检查、临时文件提交与取消清理。
- 设置页的“复制快照”会输出[性能诊断](../src/MouseWithoutBorders/Core/PerformanceDiagnostics.cs)。分别观察低级鼠标钩子、远程 Raw Input 处理、各对端排队、实际写入和接收处理的最近 4096 次采样，包含 p50、p95、p99、最大值和超过 1 ms 的次数。低级钩子包含向后传递耗时。接收堆积字节包括内核及程序缓存，折算的帧数是估算值。记录测试前先重置峰值。

## 可切换策略

[环境变量](../src/MouseWithoutBorders/Core/LatencyOptions.cs)在进程启动时读取。对照测试只改测试进程的环境，每次改一项并重启相关进程。没有更改 Windows 服务、防火墙或用户配置格式。

| 变量 | 默认行为 | 对照值 |
| --- | --- | --- |
| `DWB_INPUT_PRIORITY` | 进程 Normal，输入线程 Highest，消息读写 AboveNormal，批量线程 BelowNormal | `0` 将这些线程调至 Normal |
| `DWB_TUNE_BUFFERS` | 消息发送 16 KiB、接收 64 KiB，批量收发各 128 KiB | `send` 只改消息发送缓冲，`0` 沿用原缓冲大小。消息超时与 NoDelay 保留 |
| `DWB_PACE_TRANSFERS` | 15100 发送端在有输入时让出带宽 | `0` 关闭限速 |
| `DWB_MERGE_MOVES` | 逐事件发送，保留指针加速、反向触边及拖动路径 | `1` 仅积压至少 8 项且无按下状态时尝试合并相邻移动。同一目标、模式和控制代次内，绝对移动取末点，相对移动只累加同方向共线增量，越界拆分。定位帧不参与 |
| `DWB_QWAVE` | 关闭 | `1` 对已连接的消息套接字尝试 [qWAVE](../src/MouseWithoutBorders/Class/SocketQos.cs)，失败回退普通 TCP。未在真实网络或服务桌面验证 |

## 本机验证

Windows，.NET SDK 11.0.101。在已还原依赖的仓库根目录执行以下命令。[测试项目](../tests/MouseWithoutBorders.UnitTests/Program.cs)是可执行程序。默认测试不需要真实设备，`--stress` 额外使用本机临时回环端口、临时密钥和临时文件，不注入系统输入，不读写系统剪贴板。

```powershell
dotnet build MouseWithoutBorders.slnx -c Debug --no-restore --disable-build-servers -m:1
dotnet run --project tests/MouseWithoutBorders.UnitTests -c Debug --no-build --no-restore
dotnet build MouseWithoutBorders.slnx -c Release --no-restore --disable-build-servers -m:1
dotnet run --project tests/MouseWithoutBorders.UnitTests -c Release --no-build --no-restore -- --stress
```

- Debug 离线 39 项全部通过，覆盖线格式、原生输入布局、模拟输入识别、配置写入暂停及失败、重载、切屏和拖拽、矩阵发布、慢连接隔离和失效、拆包、去重、图文组装、传输取消、进度、界面合并与延迟统计。
- [回环压测](../tests/MouseWithoutBorders.UnitTests/LoopbackTests.cs)共 44 项，含上述 39 项。另测 IPv4、IPv6、双栈握手与断读，独立 TCP 负载，100 MiB 文件空闲和输入期间的全量逐字节校验，两个接收端各自收到 10 KiB 文本、512,054 字节 BMP 并紧跟 Ctrl+V。测试实际解压、解码，并用延迟任务模拟界面写入完成。
- 另有一条真实 TCP 连接在认证后停止读取，接收窗口设为 4096 字节，发送 1 MiB 图文和随后的按键。该连接超时后丢弃待发按键，后续入队失败。健康连接在慢连接超时前按序读完 120 帧。默认配置下慢连接从开始入队到退出用时 553.7 ms，健康连接收完用时 2.85 ms。回退配置下分别为 522.3 ms 和 3.12 ms。
- [读取边界](../tests/MouseWithoutBorders.UnitTests/MessageReaderTests.cs)覆盖分片间穿插 0、100、101、1000 个合法移动，按旧端分两次读取 32 字节的方式检查 16 KiB 与 1 MiB 各自前后 1 字节及边界本身。1 MiB 加 1 字节由即时队列拒绝，另有批量通道测试。旧版程序的完整互通仍需实机验证。

### 构建与回环复测

Debug 和 Release x64 全量重建均为 0 错误。各有 4 条兼容库已有的 [WFO2000 警告](../src/Compat/SettingsLibrary/MouseWithoutBordersProperties.cs#L32-L41)。本机仅运行 x64 布局检查。Debug 默认参数、Release 默认参数，以及 Release 同时关闭缓冲调整、线程提优和传输让路的回退参数均通过 44/44 项。

| 最新一轮 Release | 独立 TCP 入队到读帧 p99（ms） | 文件并发入队到读帧 p99（ms） | 100 MiB 文件并发总耗时（s） | 停手后恢复（MiB/s） |
| --- | ---: | ---: | ---: | ---: |
| 默认 | 0.334 | 0.176 | 1.856 | 435.7 |
| 三项同时关闭 | 0.298 | 0.164 | 0.241 | 输入期间已传完 |

两种配置每个场景均按顺序收到 1500 个合成消息。回退配置的 p99 略低，但文件只与部分输入并发。本轮默认配置的文件空闲吞吐为 417.2 MiB/s，活跃期间约 1.5 秒内源端读出 10.2 MiB。限速带来的文件传输时间增加很明显。是否值得在目标网络上使用，需要与实际鼠标拖尾一起评估。

### 七轮参数对照

在补充布局、粘贴顺序、输入标记和双接收端测试之前，使用 Release 连续执行七轮，每轮当时的 39 项均通过。每个负载场景用 1 kHz 合成 1500 个消息，按序校验移动和按钮。延迟从**开始入队到回环对端读出完整帧**，不含真实钩子、系统注入和显示。独立 TCP 负载模拟本机竞争。文件场景用实际传输代码，输入约 1.5 秒。恢复速率按最后一次输入 150 ms 后首个源文件读块至接收完成计算。

| 配置 | 独立 TCP p99（ms） | 文件并发 p99（ms） | 空闲传输（MiB/s） | 输入期间读源文件（MiB） | 恢复后（MiB/s） | 并发文件总耗时（s） |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 默认 1 | 0.244 | 0.229 | 402.1 | 8.7 | 409.5 | 1.872 |
| 原缓冲 | 0.234 | 0.236 | 402.9 | 10.2 | 362.9 | 1.896 |
| 仅改消息发送缓冲 | 0.249 | 0.247 | 377.6 | 9.8 | 396.3 | 1.875 |
| 默认 2 | 0.245 | 0.278 | 372.9 | 9.2 | 401.8 | 1.878 |
| 关闭传输让路 | 0.403 | 0.245 | 381.0 | 100.0 | 已完成 | 0.273 |
| 关闭线程提优 | 0.257 | 0.245 | 383.5 | 7.7 | 398.8 | 1.878 |
| 默认 3 | 0.309 | 0.204 | 400.7 | 8.9 | 382.3 | 1.896 |

三轮默认参数中，入队调用最长 0.075 ms，入队到读帧最长 0.640 ms。关闭传输让路时，文件在输入结束前已经传完，本轮文件场景有两次超过 1 ms，最长 2.765 ms。各轮负载重叠时长不同，数据只说明限速生效及停手后吞吐恢复，无法据此判断默认缓冲和线程优先级在物理网络上更优。此表中的“原缓冲”仍使用新代码，不能作为旧版程序的延迟基线。

## 还需双机验收

1. 在同一硬件和布局下记录升级前后、仅升级发送端、仅升级接收端和双端升级。分别用有线与 Wi-Fi，比较空闲、浏览器或 Steam 跑满下载、DWB 拖拽 100 MiB 文件、低速连接。记录两端快照，观察停手后最后一次注入与可见拖尾。每次钩子超过 1 ms 都应单独排查。跨机器测时需要校准时钟或使用同一外部时间源。
2. 使用 1000 Hz 鼠标进行画圈、快速反向、拖窗、跨屏拖文件和连续点击。验证多屏负坐标、屏角阻止、循环矩阵、首个点击或滚轮、快速往返切屏、Raw Input 丢失与恢复、切出光标停靠。All-PC 中断开慢机并重连，检查其余目标、修饰键及拖拽释放。
3. 在即时切换、复制后 2 分钟切换、快捷键直切和 All-PC 下验证真实文本、富文本及图片粘贴。分别检查剪贴板忙碌、复制覆盖、取消和旧端互通。
4. 验证睡眠唤醒、锁屏、登录和屏保桌面、管理员窗口、服务模式以及 qWAVE 可用与不可用时的回退。反复建连和传输后检查线程与句柄回落。
