# MouseWB 实时核心 Rust 重构方案

**状态　设计评审稿，2026-12-25。** 对照桌无界 DWB v1.5.0（`12fad64`）及本次工作区的收发批处理改动。本稿中的 Rust 目录、接口和开关均为拟议设计。现有实现见[鼠标延迟优化记录](mouse-latency-implementation.md)，外部下载限速另见[下载优先方案](download-input-priority-plan.md)。

## 1. 建议先验证一个问题

**BT 满载时，Rust 能否让用户停手后更快看到光标停下，同时保留每次点击的落点？** 先在被控机接收端做小范围试验，主控机、既有协议和用户配置保持兼容。首个交付物是可关闭的对照实验，正式版继续默认使用 C#。

| 决策 | 建议 | 原因 |
| --- | --- | --- |
| 部署方式 | 主程序按需加载同进程 `dwb_realtime.dll`，目标 win-x64 | 可在现有读线程同步处理一个批次，少一次进程通信和额外排队 |
| 第一块迁移 | 接收端连续相对移动的安全分段，随后按测量结果试验批量注入 | 输入、输出和边界条件明确，能先用合成事件核对行为 |
| 后续候选 | 发送调度、切屏状态、钩子与 Raw Input，仅按瓶颈分批迁移 | 涉及按键所有权、桌面和多机控制，越晚接触真实输入，越容易定位差异 |
| 继续由 C# 负责 | WinForms、配置、服务、配对、认证流、剪贴板、文件传输、拖拽业务 | 保留现有用户功能和网络互通，避免同时替换传输协议和运行时 |
| 暂不采用 | 全量重写、常驻独立 Rust 进程、内核驱动、新 UDP 通道 | 会同时引入跨进程唤醒、部署或协议变量，使性能差异难以归因 |

Rust 本身没有追踪式垃圾回收，但同进程的 C# 采集、读取、分配和调度仍会影响事件到达时间。DLL 也不隔离原生崩溃。若主要耗时落在 Wi-Fi 排队、TCP 重传、网卡中断或 Windows 输入调用，缩短一次分段计算很难解决拖尾。此时保留 C#，转向对应瓶颈。[Rust 运行时特性](https://rust-lang.org/)和 [.NET GC 延迟模式](https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/latency)可作为分析依据。

## 2. 当前代码与对照数据

### 2.1 现有事件路径

~~~text
主控机
  WM_INPUT / 低级钩子 → InputHook → Event → Common.SendMessage
  → ControlSession 选定连接 → OutboundInputDispatcher → AuthenticatedStream → TCP
被控机
  TCP → AuthenticatedStream → MessageFrameReader → ReceivedMouseMoves
  → Receiver.ProcessMoves → 去重 → ApplyMoves → 安全分段 → SendInput
  → 读取实际光标位置 → 判断是否回切 → 更新光标与诊断
~~~

- [输入采集](../src/MouseWithoutBorders/Form/frmInputCallback.cs)与[钩子](../src/MouseWithoutBorders/Class/InputHook.cs)已有专用输入线程，保留边缘停靠及连续 5 次缺少原始移动时的钩子回退。切屏决策在 [Event](../src/MouseWithoutBorders/Core/Event.cs)，连接绑定在 [ControlSession](../src/MouseWithoutBorders/Core/ControlSession.cs)。
- [发送队列](../src/MouseWithoutBorders/Core/OutboundInputDispatcher.cs)已使用值类型和 256 项环形缓冲。当前工作区会在积压时把最多 16 条连续移动写入同一记录，保留每条事件。`DWB_TX_BATCH` 与 `DWB_RX_BATCH` 默认开启，`DWB_MERGE_MOVES` 默认关闭。[批处理和合并是独立开关](../src/MouseWithoutBorders/Core/LatencyOptions.cs)。
- [消息读取器](../src/MouseWithoutBorders/Core/MessageFrameReader.cs)复用字节缓冲，但完成一帧仍构造一个 `DATA` 对象。[连接循环](../src/MouseWithoutBorders/Class/SocketStuff.cs)只排空已有完整帧，每轮最多 64 帧或约 2 ms，下一次阻塞读取前提交待处理移动。
- [接收分组](../src/MouseWithoutBorders/Core/ReceivedMouseMoves.cs)的起批门槛为 4 条，容量 16 条。[Receiver](../src/MouseWithoutBorders/Core/Receiver.cs)先核对目标及状态并按对端去重。[批量注入](../src/MouseWithoutBorders/Class/InputSimulation.cs)已在栈上构造多个独立的 `INPUT64` 并一次提交。Rust 需要和这条优化后的路径比较。

### 2.2 本次 C# 基线

在 Windows x64、.NET SDK 11.0.101 下构建 Release 测试项目。三轮使用同一套默认参数，均通过 **51/51** 项。工作区包含尚未提交的批处理和诊断改动，单独检出上述提交不会得到相同测试集。构建 0 错误，2 条 NU1900 警告，NuGet 漏洞数据源不可达。未编译 Rust，也未对真实桌面注入输入。

| 轮次 | 独立 TCP 负载 p99 | 并发传 100 MiB p99 | 192 次移动后点击，逐条处理 | 同一序列，批处理 |
| --- | ---: | ---: | ---: | ---: |
| 1 | 0.087 ms | 0.108 ms | 116.22 ms | 80.13 ms |
| 2 | 0.126 ms | 0.116 ms | 116.27 ms | 80.12 ms |
| 3 | 0.074 ms | 0.108 ms | 116.42 ms | 80.16 ms |

前两列来自 [SyntheticInput](../tests/MouseWithoutBorders.UnitTests/LoopbackTests.cs) 的 1 kHz、1500 帧本机回环，从入队前计时到读出完整帧为止。它跳过了真实输入采集、接收端分段与系统注入，**无法衡量首阶段 Rust 代码的收益**。

后两列来自同文件的 `MeasureBurstRecovery`。释放被阻塞的发送端后才开始计时，桌面调用用「每条 0.40 ms 加每次调用 0.20 ms」的固定开销模拟。三轮中批处理将写入次数从 195 降到 15，模拟注入次数从 192 降到 12。仅少调用 180 次就能解释约 36 ms 的差值。实机性能与 Rust 的影响需要另测。

已还原依赖后，在仓库根目录复现当前 C# 对照组。压力测试只连本机临时端口。

~~~powershell
dotnet build tests/MouseWithoutBorders.UnitTests/MouseWithoutBorders.UnitTests.csproj -c Release --no-restore --disable-build-servers -m:1
dotnet run --project tests/MouseWithoutBorders.UnitTests -c Release --no-restore --no-build -- --stress
~~~

## 3. 实验架构与职责边界

~~~mermaid
flowchart TD
    A["C# 认证、解帧、分组、去重"] --> B{"允许批量相对移动？"}
    B -->|否| C["原 C# 路径"]
    B -->|是| D{"进程启动时选择模式"}
    D -->|managed| C
    D -->|shadow| E["C# 和 Rust 比较可提交前缀"]
    E -->|仅 C# 执行| C
    D -->|native_rx| F["Rust 分段并提交一批相对移动"]
    F -->|已知提交数| G["C# 核对游标、切屏、处理剩余事件"]
    F -->|提交结果未知| H["停用原生路径，终止受影响会话"]
    C --> G
~~~

**默认模式 `managed`。** 建议新增仅供试验的进程启动参数 `DWB_RT_ENGINE=managed|shadow|native_rx`。未知值一律走 C#。输入过程中不切换状态所有者。`DWB_RX_BATCH=0` 时强制跳过原生分段和注入。不开启任何下载器联动，也不改 qWAVE、线程优先级或传输限速。

| 边界 | 唯一负责人 | 约束 |
| --- | --- | --- |
| TCP、握手、消息和文件通道 | C# | 同一连接只有一个读者和一个写者。Rust 不接收套接字、配对密钥或未验证的网络数据 |
| 候选批次 | C# | 按连接组装、按 [PeerSession](../src/MouseWithoutBorders/Core/PeerSession.cs) 去重后才传给 Rust。对端身份、会话代次与取消权保留在调用侧 |
| 连续相对移动 | 每个批次只允许一个执行者 | `shadow` 仅对比纯函数。`native_rx` 只在符合条件时调用 Rust，其他情况进入原有 C# 代码 |
| 键盘、按键、滚轮、绝对定位、All-PC、拖拽 | C# | [InputState](../src/MouseWithoutBorders/Core/InputState.cs) 保持唯一按下与释放账本。原生试验不接管这些事件 |
| 切屏和实际光标位置 | C# | 每批返回后读取真实位置，按 [ScreenNavigation](../src/MouseWithoutBorders/Core/ScreenNavigation.cs) 判断边缘，保持 100 ms 防抖、负坐标和屏角规则 |
| 调试与界面 | C# | 读取计数、耗时和失败原因。热路径不做原生到托管的同步回调，不记录输入内容 |

首版沿用既有读取线程。每批最多一次跨语言调用，不增加收包队列、独立运行时、定时凑批或每条移动一次的反向回调。C# 调用前检查连接是否有效以及是否处于拖拽、按下、跨机控制等状态，检查失败即保留现有处理方式。不得持有连接表、按键账本或 UI 锁调用原生代码。

## 4. 首个原生接口

### 4.1 输入与返回值

建议 Rust 使用 [`cdylib`](https://doc.rust-lang.org/reference/linkage.html)，导出固定宽度的 C ABI。下面是评审用的头文件草案。第一阶段只需版本查询和分段函数。提交函数通过第二阶段评审后再启用。

~~~c
#include <stdint.h>

typedef struct {
    uint32_t size;
    uint32_t reserved;
    int32_t cursor_x, cursor_y;
    int32_t left, top, right, bottom;
} DwbMoveContextV1;

typedef struct {
    int32_t x, y, wheel_delta, message;
} DwbMouseV1;

typedef struct {
    uint32_t requested;
    uint32_t inserted;
    uint32_t win32_error;
    uint32_t reserved;
} DwbSubmitResultV1;

uint32_t dwb_rt_abi_version(void);
int32_t dwb_rt_plan_relative_v1(const DwbMoveContextV1 *ctx,
                                const DwbMouseV1 *moves, uint32_t count);
int32_t dwb_rt_submit_relative_v1(const DwbMoveContextV1 *ctx,
                                  const DwbMouseV1 *moves, uint32_t count,
                                  DwbSubmitResultV1 *result);
~~~

- 版本 v1.0 返回 `0x00010000`。启动时按所选模式逐项验证导出、版本、结构大小和固定向量。未知版本先退回托管路径。v1 的三个结构分别为 32、16、16 字节，均按 4 字节对齐。三端用 `sizeof` 和字段偏移断言核对，特别检查 [MOUSEDATA](../src/MouseWithoutBorders/Core/MOUSEDATA.cs) 的 0、4、8、12 字节偏移。
- Rust 用 [`#[repr(C)]`](https://doc.rust-lang.org/reference/type-layout.html) 和 `extern "C"`。C# 用 [`LibraryImport`](https://learn.microsoft.com/en-us/dotnet/standard/native-interop/best-practices) 和可直接传递的结构，标明同一调用约定。值类型连续内存仅在本次调用有效。Rust 不保存指针、不跨模块释放内存。禁止直接传 `DATA` 引用、托管数组对象、字符串、语言枚举和布尔值。第一阶段无长期原生句柄。
- `ctx.size=32`，保留位为零，屏幕右、下边界不包含端点。调用方保证内存有效、长度匹配、输出独立。原生入口先检查空指针、对齐、长度 1–16、结构版本和输入类型，再构造借用切片。仅允许纯相对 `WM_MOUSEMOVE`，滚轮字段须为 0。遇到不适用数据由 C# 执行原路径，避免截断或强制修正。
- 分段函数只返回 `0..count` 的可处理前缀长度。负数表示参数或内部错误。它不读系统时钟，不调用 Win32，不缓存上次光标。`shadow` 模式直接比较同一快照的两次计算结果，执行始终采用 C# 结果。

### 4.2 行为等价的具体判据

相对移动沿用线上的 ±100000 编码。传到 Rust 的 X、Y 均为已编码值，按 [ReceivedMouseMoves.Decode](../src/MouseWithoutBorders/Core/ReceivedMouseMoves.cs) 解码一次。保留每个增量，按原顺序形成独立输入。分段计算用 64 位中间量，规则与 `InteriorRun` 一致。

1. 分别计算光标到 X、Y 两侧最近有效像素的距离。光标或桌面范围不可用时，走原有逐条路径。
2. 在累计位移任一轴发生方向反转之前截断，零增量不清除已知方向。
3. 每纳入一个候选增量，若任一轴满足 `16 + 16 × abs(累计位移) >= 该轴边距`，将该条和后续移动留给下一步。该预留量来自现有实现，需要实机验证不同指针加速设置。
4. 安全前缀不足 2 条时先由 C# 处理一条，再读真实光标位置。一次计算不预测整个桌面的最终光标位置。

以下用例使用 1920×1080 桌面，Y 坐标为 500、垂直位移为 0。表中为解码后的水平增量，测试夹具须编码后再调用接口。

| 起始 X | 事件 | 预期 |
| ---: | --- | --- |
| 500 | `+1, +2, -1, -2` | 第一段长度 2，方向反转前停下 |
| 500 | `+1, 0, -1, 0` | 第一段长度 2，零位移不能掩盖反转 |
| 32 | `+1, +1, +1, +1` | 第一段长度 0，验证等号边界 |
| 33 | `+1, +1, +1, +1` | 第一段长度 1，逐条处理首事件 |
| 500 | 16 个 `+1` 后跟左键按下 | 16 个移动顺序不变，按下事件留给 C#，不得提前 |

### 4.3 有副作用的调用与恢复

`native_rx` 只调用一次 `dwb_rt_submit_relative_v1`，在原生内部完成分段、构造及提交。只允许已有的相对移动类型，使用与 [InputSimulation](../src/MouseWithoutBorders/Class/InputSimulation.cs) 相同的本机标记 `0x44574201` 和独立的 `INPUT`。对照 x64 结构大小、标志、坐标、输入顺序和应用侧回送过滤。保留单条、WinRT、绝对移动及键鼠按键的 C# 路径。

| 原生状态 | C# 处理 |
| --- | --- |
| 1，确认未调用系统接口 | 使用 C# 逐条路径。参数异常另行计数。每次至少消费一条，避免无限重试 |
| 0，调用结果已知且全部成功 | 校验 `2 ≤ requested ≤ count` 和 `inserted == requested`，只推进该前缀，刷新真实位置并继续 |
| 0，调用结果已知但只插入 k 条 | 按当前 `TrySubmit` 的前缀语义仅推进 k 条，剩余改为逐条处理，本批不再调用原生。k 为 0 时不得反复提交同一批 |
| 负数、返回计数矛盾或提交后异常，结果未知 | 禁止重放本批。停用原生后端，沿当前连接失败处理和会话代次检查执行恢复。只清理该连接持有的输入，不影响其他目标 |

[SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) 返回插入数量，不能单凭错误码确认是否受 UIPI 阻止。部分成功时的前缀假设必须单列验证。若无法判定已完成部分，按结果未知处理。与当前实现一致，注入完成后由 C# 处理 `GetCursorPos`、切屏、光标显示和诊断。对断线发生在调用中的情况，只记录已返回的提交结果，停止后续提交，禁止在新会话补发。

### 4.4 加载、故障与回退

- `managed` 完全不加载 DLL。其他模式由主程序从自身已安装目录的确定路径加载，显式绑定已核验的模块，加载失败时不再按名称搜索。版本、位数、导出或自检不符都退回 C#，诊断仅记录一次原因。默认不在登录、屏保和服务桌面试验。[.NET 原生库加载规则](https://learn.microsoft.com/en-us/dotnet/standard/native-interop/native-library-loading)
- 所有导出统一拦截可展开的 Rust panic，禁止异常穿过 ABI。`catch_unwind` [无法捕获直接终止进程的 panic](https://doc.rust-lang.org/std/panic/fn.catch_unwind.html)，也不能把非法内存访问变成安全回退。启动原生试验前记录未清理标志，正常退出后清除。遇到异常退出，下次启动强制 C# 并提示。验收时用隔离测试子进程模拟。
- 模块在进程内保持加载。故障时只禁用新调用，避免在回调或工作线程尚未退出时卸载。后续有状态阶段用 `SafeHandle` 封装句柄，先停新输入、取消等待、按原所有权释放按下状态，再等待后台线程退出并销毁资源。禁止在钩子线程等待关闭。
- 不对注入、I/O 或可能等待的调用使用 [SuppressGCTransition](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.suppressgctransitionattribute)。诊断信息只记录模式、版本、计数、耗时、失败类别。真实输入轨迹、按键码、剪贴板和凭据均不写日志。

## 5. 分阶段实施与停止条件

下面按可独立合入、可独立关闭的变更拆分。首批范围为 R0 和通过实测立项的 R1。每一阶段均可停留在当前方案，不以迁移代码行数为目标。

| 阶段 | 改动与交付 | 继续条件 |
| --- | --- | --- |
| R0　先定位耗时 | 固定可复现的 C# 基线。给接收端分段、生成原生记录、系统调用、读回光标各自计时，记录每批长度与回退原因。为同等功能准备 C# 优化对照 | 真实拥堵下确实存在可优化的本机处理耗时。若主要是网络或驱动排队，优先处理对应问题 |
| R1　无副作用对照 | 提取原有纯函数作为 C# 参考，加入 Rust 纯逻辑、ABI、自检、合成回放和 `shadow`。不改 Windows 输入行为 | 正确性差异为零，跨语言开销可接受。按实测候选批次占比估算上限，若无法带来可感知改善，到此停止 |
| R2　被控端有限试用 | 仅启用相对移动批次的原生提交。用测试替身覆盖 0、部分、全部和未知结果。先在普通用户桌面灰度 | 达到第 6 节收益和可靠性目标后，才讨论默认启用。原生路径不稳定时仅撤销 R2 |
| R3　发送调度候选 | 若发送端有显著排队或分配开销，先用同一事件序列比较出队决策，随后试验将每连接队列和记录打包整体交给 Rust | 必须优于相同批处理策略的 C#，且不引入第二条写路径。若瓶颈在套接字写入，停止迁移队列 |
| R4　输入线程候选 | 仅当采集停顿有明确证据时试验原生输入线程，连同快捷键、切屏和本地拦截判定一并验证 | 真实桌面、快捷键、跨屏拖拽、服务桌面与恢复行为通过独立验收。任何输入失控风险均保留 C# 采集 |

### R3 与 R4 的所有权约束

- **发送队列只有一份。** R3 先做离线回放。接入时每条新连接固定一个队列实现，移交包括普通消息、切屏事务、矩阵、图文、探测与完成通知的全部顺序。Rust 负责队列，C# 原有写线程提取完整批次并调用唯一的 `AuthenticatedStream.Write`。托管图文内容及完成通知使用带代次的数字令牌引用，由宿主在成功、拒绝、取消和断线时恰好释放一次。不得把新旧队列串联。保留多生产者语义，不能直接假定只有输入线程写入。
- **兼容当前行为。** [消息格式](../src/MouseWithoutBorders/Core/DATA.cs)仍为 32/64 字节，保持标识、校验、时间戳与认证记录边界的兼容性。保留定位帧、切换代次、All-PC 整个手势固定接收者、256 项容量、普通输入至少 32 项释放余量、500 ms 过期处理和未知写入不重试。图文组沿用 8 KiB 打包、最多穿插 80 个鼠标事件及粘贴顺序。文件和大图文仍走单独通道。
- **钩子同步决定放行或拦截。** 不能把决定异步发回 C# 后再补救。R4 应将热键与布局等合成带版本的只读快照，原生线程对事件作出同步决定，只向 C# 投递低频通知。切屏目标、首帧定位和下一次点击必须使用同一控制代次。如果做不到，继续保留当前钩子。绝不同时安装两套活跃钩子做对照测试。
- **Raw Input 只能有一个注册方。** 同一进程每个设备类别仅有一个接收窗口。首选保留宿主注册，在同一输入线程转交已解析数据。若最终迁移消息循环，按进程启动配置二选一，由宿主明确管理注册和注销。保留五次回退判定、退出边缘停靠、`SendInput` 标记及可选 WinRT 回送识别。注销钩子后须等待在途回调退出。[Raw Input 注册规则](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerrawinputdevices)、[低级钩子线程要求](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelmouseproc)、[钩子注销语义](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-unhookwindowshookex)
- **传输层保留。** 即使完成 R4，网络读写仍受托管线程调度影响。仅在证据表明该部分显著拖累实际操作时，另行评审整条消息连接的迁移，包括握手、双向状态、缓冲、取消、旧端互通和清理。本方案不拆分同一条认证流的所有权。

## 6. 如何决定 Rust 是否值得保留

### 6.1 测量口径

1. 主控机分别统计钩子、Raw Input 回调、入队到出队、实际写入。被控机分别统计完整帧就绪至开始处理、分段、互操作总耗时、系统注入、读取位置及下一次切屏判断。单机统一使用高精度单调时钟，跨机器不直接相减。不要将各段 p99 相加。
2. 扩展[现有性能快照](../src/MouseWithoutBorders/Core/PerformanceDiagnostics.cs)，增加 `requested_mode`、`active_mode`、原生版本、符合条件的移动数 / 总移动数、每批条数、调用次数、分段不一致数、部分提交数及回退原因。区分每批和每事件统计，保留零批次的运行结果。比较相同诊断设置，另外测诊断关闭时的开销。
3. 在同一时间轴核对 [dotnet-trace](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/dotnet-trace) 的 GC、分配和线程争用，以及 [WPR/WPA](https://learn.microsoft.com/en-us/windows-hardware/test/wpt/windows-performance-recorder) 的调度、DPC、ISR 和磁盘活动。结合[连接统计](../src/MouseWithoutBorders/Core/TcpConnectionStats.cs)的 RTT、重传增量与在途字节。读取不到统计时标记为未知。不要把 Ping 或一次写入返回当成对端已执行输入。
4. 在可重复的停手动作下，用同一外部时间源记录鼠标停止到远端最后一次可见移动的时间。可使用高帧率录像，记录帧率和时间分辨率。没有真实双机数据时，只报告内部指标。

### 6.2 对照与验收

| 测试 | 方法 | 拟议验收标准 |
| --- | --- | --- |
| 确定性回放 | 原 C#、等价优化后的 C# 与 Rust 使用相同合成序列。覆盖 1/2/3/4/15/16/17 条、反向、零位移、负坐标、极端整数、屏角和失效布局 | 分段、动作顺序、按键状态、编码与回退决策零差异。对不同批长分别测整次跨语言调用，包含准备参数的成本 |
| 故障与互通 | 缺 DLL、错误 ABI、无效输入、注入部分成功、权限不足、断线重连、排队超时、粘贴和拖拽、跨代次迟到。旧端与试验端互换主被控 | 已确认事件无重复或丢失，无残留按下状态。故障不重放未知事件，清理符合现有保护规则，未启用时兼容纯托管安装包 |
| 当前回归 | [现有测试入口](../tests/MouseWithoutBorders.UnitTests/Program.cs)、[接收用例](../tests/MouseWithoutBorders.UnitTests/ReceivedMoveTests.cs)、[发送用例](../tests/MouseWithoutBorders.UnitTests/DispatcherTests.cs)及新增 ABI 测试 | 原有全部通过。实验测试必须断言实际加载了指定后端及调用次数，不能因静默退回 C# 获得假阳性 |
| 双机实测 | 有线和 Wi-Fi 分开，空闲、BT 仅下载、仅做种、双向满载、DWB 传 100 MiB、并发即时图文。固定上下载速率、批处理、线程优先级和 qWAVE。每组 A/B 交替至少 5 对，每次 60 秒 | 报告每轮 p50/p95/p99、最长停顿、超过 1 ms 的钩子次数、吞吐、CPU 和重连。用相同机器、轨迹、指针加速设置和目标程序 |
| 长时间运行 | 1000 Hz 为主，有条件另测高回报率。反复切屏、睡眠唤醒、网络切换及异常退出，至少连续运行 2 小时 | 队列、线程、句柄和内存不持续增长，无卡键、重复点击、误切屏或非预期控制权丢失 |

**建议发布门槛，尚未验证。** 先明确主指标为受影响场景的可见拖尾 p95。每个场景每种实现至少 100 次停手，按配对轮次比较。建议至少 4/5 轮方向一致，合并样本的 p95 较最佳 C# 对照改善至少 20%，且绝对改善至少 5 ms 并超过测量分辨率。空闲场景输入处理 p99 增量不超过 0.1 ms，CPU 时间与文件吞吐相对退化均不超过 5%，正确性问题一票否决。若原本无可见拖尾、符合条件的批次极少，或收益只出现在微基准中，保持 C# 默认并暂停后续迁移。

### 6.3 怎样读结果

| 实测表现 | 下一步 |
| --- | --- |
| 接收端安全前缀计算和构造输入耗时集中，且经常出现连续积压 | 推进 R1、R2，比较整批耗时和实际拖尾 |
| `SendInput` 或桌面响应耗时占主导 | 优先核对批次大小、桌面权限与目标应用负载。同一个系统调用改由 Rust 发起仍有同样的等待 |
| 大量停顿与 GC 对齐，但主要分配在创建 `DATA` 或图文解码 | 先优化 C# 值类型解帧或分配策略，检查对象是否跨帧存活，避免复用仍被接收批次引用的对象 |
| 本地处理时间短，TCP 重传、无线争用或 DPC 同步升高 | 保留当前事件核心，转入网络与驱动诊断。单独评估[下载时优先键鼠](download-input-priority-plan.md)，避免与语言试验同时启用 |

## 7. 仓库落点与打包

拟新增以下文件，优先保持一个 Rust crate，按模块隔离纯逻辑、Win32 和 FFI。暂不引入异步框架。R1 只依赖标准库。R2 按需引入 Windows API 绑定，并核对许可证和发布依赖。

~~~text
native/dwb-realtime/
  Cargo.toml                  cdylib + rlib，库名 dwb_realtime
  Cargo.lock                  固定依赖
  rust-toolchain.toml         固定已验收的工具链
  include/dwb_realtime.h      带版本的 ABI 合约
  src/{lib,ffi,planner}.rs    导出边界及纯逻辑
  src/windows/input.rs        R2 专用的系统调用封装
src/MouseWithoutBorders/
  Core/RealtimeEngine.cs      模式选择、能力检查、单批路由和回退
  Class/NativeRealtime.cs     加载、结构声明与 LibraryImport
tests/MouseWithoutBorders.UnitTests/
  RealtimeEngineTests.cs      ABI、行为等价、故障和模式命中
  Fixtures/Realtime/          合成事件、预期动作和屏幕布局
~~~

- 维持 [Directory.Build.props](../Directory.Build.props) 的 .NET 11、win-x64 和既有 Windows 支持范围。Rust 使用 [`x86_64-pc-windows-msvc`](https://doc.rust-lang.org/rustc/platform-support/windows-msvc.html)。Rust 2024 版的导出符号按[不安全属性规则](https://doc.rust-lang.org/edition-guide/rust-2024/unsafe-attributes.html)声明。仅 FFI 参数验证后的内存借用与 Win32 封装允许局部 `unsafe`，每处写清有效期和前置条件。
- 普通 [解决方案](../MouseWithoutBorders.slnx)构建和纯 C# 测试不依赖 Cargo。新增显式实验构建选项后，才执行锁定依赖的 Rust 测试与 Release 构建，将同一 DLL 复制到主程序和测试宿主的输出目录。显式请求原生构建时，缺工具链或缺 DLL 应让构建失败。运行时安装包缺 DLL 则按第 4 节回退。
- 现有[打包脚本](../scripts/build-all.ps1)会依次发布主程序、Helper 和 Service 到同一输出目录。拟在三个项目发布完成后、压缩前单独复制并校验 DLL。在 lite 和 full 包上检查依赖、版本、纯 C# 启动和启用试验两条路径。只有主程序加载该库，Helper 和 Service 不直接加载。保留无 DLL 的基线包，回退无需重配设备。
- 原生试验不触发上传、发布或安装。符号单独留存供定位问题，第三方依赖清单随实验包一并核对。

## 8. 首批工作清单

- [ ] **PR 1　测量与回放。** 固定 C# 对照版本和当前批处理参数，补收包后至系统调用的分段计时。新增可重复的模拟注入器，直接驱动生产分段入口。验证相同手势的调用次数和输出顺序。采集 BT 满载与空闲样本，判断 R1 的收益上限。
- [ ] **PR 2　Rust 分段对照。** 创建最小 crate、头文件、C# 包装层和合成事件夹具。打通 `managed` 与 `shadow` 两种模式，核对分段差异、指针布局、调用成本及无 DLL 回退。此时没有任何原生代码发出系统输入。
- [ ] **评审点。** 提交一张每种批长的耗时对比表、一张实际候选批次占比表，以及代表性卡顿的时间线。明确继续 R2、先优化 C# 或转向网络排队三者中的选择。没有证据支持 R2 时，不扩大改动面。
