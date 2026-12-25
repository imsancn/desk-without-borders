# 客户端下载文件时鼠标严重延迟 — 优化技术方案

> **进展**　已完成[交叉评审](mouse-latency-optimization-review.md)及本机实施验证。当前默认策略、压测结果和待验证的双机场景见[实施记录](mouse-latency-implementation.md)。
>
> 以下保留 Draft v1.0 原始设计。基线提交为 `4d90184`（`fix: keep mouse cursor at exit edge on machine switch using Raw Input`）及当时工作区未提交变更。路径和行号对应原稿，不代表当前实现。

---

## 1. 背景、问题定义与设计约束

### 1.1 现象与场景分类

当**客户端（被控机）**处于文件下载高负载时，主控端操作客户端鼠标会出现严重延迟、光标慢动作拖尾/漂移甚至短暂卡顿。实际触发路径分为两类：

- **场景 A（外部下载拥塞）**：客户端使用浏览器 / Steam / BT / 局域网拷贝满速下载，打满网络链路或 Wi-Fi 空口导致路由器缓冲膨胀（Bufferbloat）、TCP 丢包重传以及客户端高磁盘 I/O。
- **场景 B（本软件内部传文件 / 剪贴板）**：通过本软件自身剪贴板或拖拽传文件（`15100` 端口大负载 / `15101` 端口分片剪贴板）抢占带宽、AES-GCM 加解密 CPU 时间片与磁盘 I/O。

### 1.2 核心设计约束

1. **线协议 100% 兼容**：保持现有 `MWB\x01`（`AuthenticatedStream` AES-GCM + `32B` / `64B` `DATA` 帧）线协议与端口（`15100` / `15101`）不变；**单端升级即可改善，双端升级获得完整收益**；不新增防火墙端口。
2. **保护 `4d90184` Raw Input 边缘停靠机制**：不破坏 `FrmInputCallback` 的 `WM_INPUT` 相对移动采集、边缘停靠以及钩子回退保护逻辑。
3. **功能零回退**：完整兼容：
   - 相对移动模式（`MoveMouseRelatively = true`）与绝对模式；
   - 多显示器与边缘自动切屏（Easy Mouse）；
   - 跨机拖拽传文件（Drag & Drop）；
   - All-PC 多播模式（`ID.ALL`）；
   - 服务模式（`winlogon` / `Screen-saver` / UAC 高权限桌面）。

---

## 2. 根因分析与源码证据链

以下 7 个瓶颈均已在当前工作区源码中核实（行号对应当前文件状态）：

### 2.1 输入采集线程同步网络发送 + Raw Input 无系统级合并
- **证据**：
  - `src/MouseWithoutBorders/Form/frmInputCallback.cs:112-173`：`WM_INPUT` -> `ProcessRawInput` -> `DispatchRawMouseBuffer` -> `Common.Hook?.ProcessRawMouseMove(dx, dy)`。
  - `src/MouseWithoutBorders/Class/InputHook.cs:233-291`（`DispatchRemoteMouseMove` / `ProcessRawMouseMove`）与 `InputHook.cs:293-404`（`MouseHookProc`）均在 `InputCallback Thread` 上同步调用 `Event.MouseEvent`（`src/MouseWithoutBorders/Core/Event.cs:64-120`）-> `Common.SkSend`（`src/MouseWithoutBorders/Core/Common.cs:905-960`）。
  - `InputHook.cs:371-376`：`pendingHookMoves >= 5` 会触发 `usingHookDeltaFallback = true` 并调用 `Common.ParkMouseCursorForHookFallback()`（`src/MouseWithoutBorders/Core/Common.cs:1643-1660`）。
  - `src/MouseWithoutBorders/Core/Event.cs:118-120` 与 `Event.cs:268-270`：在 `WM_LBUTTONUP` / `WM_RBUTTONUP` 与 `WM_KEYUP` / `WM_SYSKEYUP` 后直接在钩子线程执行 `Thread.Sleep(10)`。
- **影响**：`WM_INPUT` 按硬件原始回报率（1000Hz~8000Hz）触发且无桌面级消息合并；一旦 `SkSend` 因 TCP 拥塞阻塞几十毫秒，不仅直接卡死输入回调，还可能误判 Raw Input 失效并把光标强行拉回主屏中心，破坏 `4d90184` 的边缘停靠语义。

### 2.2 320KB 巨型 Socket 缓冲区放大 TCP 队头阻塞（Head-of-Line Blocking）
- **证据**：
  - `src/MouseWithoutBorders/Class/SocketStuff.cs:1674-1677`：
    ```csharp
    currentSocket.SendBufferSize = Package.PACKAGE_SIZE * 10000;    // 320KB
    currentSocket.ReceiveBufferSize = Package.PACKAGE_SIZE * 10000; // 320KB
    currentSocket.NoDelay = true;
    currentSocket.SendTimeout = 500;
    ```
  - `src/MouseWithoutBorders/Core/AuthenticatedStream.cs:22-24`：单帧开销为 `HeaderSize (2B) + Payload (32B) + TagSize (16B) = 50B`。
- **影响**：320KB 发送缓冲可积压 **6400+ 个历史鼠标包**。下载造成丢包重传时，TCP 队头阻塞会把后续新坐标堵在旧包之后；网络恢复后客户端又必须逐帧执行 `SendInput` 回放历史轨迹，表现为数秒“慢动作漂移/拖尾”。

### 2.3 全局 `TcpSocketsLock` 锁内阻塞 I/O + 双连接重复发包
- **证据**：
  - `src/MouseWithoutBorders/Core/Common.cs:924-945`：在 `lock (sk.TcpSocketsLock)` **锁内**直接同步调用 `sk.TcpSend(t, data)`（单连接 `SendTimeout = 500ms`）。
  - 同一段遍历所有满足 `t.MachineId == (uint)data.Des || (data.Des == ID.ALL && ...)` 的 `Connected` 连接；两台机器间常同时存在 client（`A=>B`）与 server（`B=>A`）两条连接，因此单包实际被发送 **2 次**。
  - `src/MouseWithoutBorders/Core/Receiver.cs:29-78`：接收端靠 `QUEUE_SIZE = 50` 的 `RecentProcessedPackageIDs` 环形数组去重，但对 `PackageType.ClipboardText` / `PackageType.ClipboardImage` **未做去重**（`Receiver.cs:56`）。
- **影响**：拥塞时全局连接表锁被长占，拖慢心跳与状态查询；双发使小包流量、AES-GCM 加密次数与锁竞争直接翻倍，且多连接下剪贴板分片存在并发重入隐患。

### 2.4 切屏边缘探测在钩子线程做同步网络写（`TestSend`）
- **证据**：
  - `src/MouseWithoutBorders/Core/Event.cs:93` -> `Event.PrepareToSwitchToMachine`（`Event.cs:157-171`）-> `Common.IsConnectedTo`（`src/MouseWithoutBorders/Core/Common.cs:854-886`）-> `Common.TestSend`（`Common.cs:821-852`）。
  - `TestSend` 在持有 `TcpSocketsLock` 的情况下同步发送 `PackageType.Hi` 并调用 `t.MessageStream.Flush()`（`Common.cs:835`）。
- **影响**：鼠标贴边准备切屏时，钩子线程仍直接阻塞于同步网络写，绕开了后续针对 `SkSend` 的异步化改造。

### 2.5 接收端逐包系统调用、无效跨线程 UI 投递与线程优先级偏低
- **证据**：
  - `src/MouseWithoutBorders/Core/AuthenticatedStream.cs:263-275`：`ReadRecord()` 无内部读缓冲，每 32B 鼠标帧执行 2 次 `transport.ReadExactly`（2 次 `recv` 系统调用），且重传恢复后无法探测并合并缓冲中已就绪的连续移动帧。
  - `src/MouseWithoutBorders/Class/CustomCursor.cs:71-147`：`ShowFakeMouseCursor` 即便在 `Setting.Values.DrawMouse == false`（或 `ci.flags == 1` 物理光标可见）且 `Common.MouseCursorForm == null` 时，每收到 1 个鼠标包仍调用 `Common.DoSomethingInTheInputCallbackThread(..., false)` 触发一次跨线程 `BeginInvoke`（`CustomCursor.cs:127`）。
  - `src/MouseWithoutBorders/Class/SocketStuff.cs:1070-1092`（`StartNewTcpServer`）与 `SocketStuff.cs:1448-1556`（`StartNewTcpClientThread`）：消息接收线程为默认 `ThreadPriority.Normal` 且设为 `ApartmentState.STA`。

### 2.6 配置锁 `_loadingSettingsLock` 持锁同步写盘阻塞鼠标热路径
- **证据**：
  - `src/MouseWithoutBorders/Class/Setting.cs:301-355`：`SaveSettingsToJson()` 在持有 `lock (_loadingSettingsLock)`（第 329 行）期间同步调用 `_settingsUtils.SaveSettings(...)`（第 341 行）执行磁盘写入。
  - 鼠标收发热路径频繁读取 `TransferFile`（`Setting.cs:497-506`）、`EasyMouse`（`Setting.cs:573-577`）、`BlockMouseAtCorners`（`Setting.cs:597-601`）、`HideMouse`（`Setting.cs:836-840`）、`MoveMouseRelatively`（`Setting.cs:888-892`）、`DrawMouse`（`Setting.cs:1142-1146`），每个 getter 均需获取 `_loadingSettingsLock`。
- **影响**：当客户端下载文件占满磁盘 I/O（机械盘或高负载 SSD）时，一次配置落盘即可直接阻塞鼠标线程。

### 2.7 本软件内部文件/剪贴板传输抢占资源与历史截断 Bug
- **证据**：
  - `src/MouseWithoutBorders/Class/Program.cs:231`：将整个进程设为 `ProcessPriorityClass.RealTime`。
  - `src/MouseWithoutBorders/Core/Clipboard.cs:509`（`SendClipboardDataUsingTCP`）、`Clipboard.cs:636`（`GetRemoteClipboard`）、`src/MouseWithoutBorders/Class/SocketStuff.cs:1894`（`AcceptConnectionAndSendClipboardData`）、`src/MouseWithoutBorders/Core/Receiver.cs:324`（`ClipboardAsk`）：全部运行在默认 `.NET ThreadPool` 上，继承 `RealTime` 优先级。
  - `src/MouseWithoutBorders/Core/Clipboard.cs:1269`：剪贴板/文件 Socket 缓冲区为 `1024000`（1MB）；`src/MouseWithoutBorders/Core/Common.cs:111`：`NETWORK_STREAM_BUF_SIZE = 1024 * 1024`（1MB，每次读写分配进入 >85KB 大对象堆 LOH）；`src/MouseWithoutBorders/Core/ReceivedDestinationFile.cs:27`：`new FileStream(stagingPath, FileMode.CreateNew)` 使用默认 4KB 缓冲且未指定 `FileOptions.SequentialScan`。
  - `src/MouseWithoutBorders/Core/Clipboard.cs:367`：`CheckClipboardEx` 每次剪贴板变更强制执行阻塞式全量 `GC.Collect()`。
  - `src/MouseWithoutBorders/Core/Clipboard.cs:42, 45, 480-488, 502-545`：`<= 1MB`（`MAX_CLIPBOARD_DATA_SIZE_CAN_BE_SENT_INSTANTLY_TCP`）的文本/图片按 `DATA_SIZE = 48` 字节切分为最多 **21,845 个包** 直接塞入 `15101` 鼠标通道。
  - `src/MouseWithoutBorders/Core/Clipboard.cs:557-596`：`ReceiveClipboardDataUsingTCP` 在循环读取分片时，把穿插到达的合法 `Mouse`/`Keyboard` 包也计入 `++unexpectedCount > 100`（第 589 行）；1000Hz 鼠标移动 0.1 秒即强制 `done = true` 提前截断，导致解码失败且剩余分片反复重入触发异常风暴。
  - `src/MouseWithoutBorders/Core/Clipboard.cs:1005-1022`：`ReportProgress()` 每次读缓冲即跨线程调用 `Common.MainForm.SetTrayIconText(text)`（底层 `Shell_NotifyIconW`），无时间节流。

---

## 3. 关键架构取舍与被否决方案

以下 5 项为前序评审中明确修正/否决的设计，请 Codex 重点审视取舍是否合理：

1. **暂缓 UDP 鼠标移动通道（留作可选 Phase 3）**：
   - 在本工具核心的**相对移动模式**（`MoveMouseRelatively`）下，若 UDP 直发 `(dx, dy)`，丢包会永久丢失位移距离，必须改造协议携带 `(epoch, seq, cumulativeX, cumulativeY)` 累计位移；
   - 移动走 UDP、点击走 TCP 会产生**跨通道乱序**（TCP 拥塞时 `WM_LBUTTONDOWN` 滞后于后续 UDP 移动包到达，导致点在新位置上误操作），必须引入跨通道序号栅栏与接收端暂存队列；
   - 新增 UDP 端口还会触发 Windows 防火墙拦截与双端同步升级门槛。
   - **决策**：首轮优先落地单端口 100% 兼容的双端合并 + QoS 方案；只有实测在极端丢包 Wi-Fi 下仍不达标时再启动 Phase 3 UDP 扩展。
2. **弃用 `SocketOptionName.TypeOfService`，改用 Windows QWave (`qwave.dll`)**：
   - Windows `tcpip.sys` 默认忽略应用层 `IP_TOS`（除非用户修改注册表 `DisableUserTOSSetting = 0`）；
   - 本项目使用 `AddressFamily.InterNetworkV6` + `DualMode = true`（`SocketStuff.cs:1460`），直接设置 IPv4 `TypeOfService` 可能抛异常或对映射地址无效；
   - QWave API 原生支持 DualMode Socket，无需注册表即可同时打上 802.11e WMM 空口优先级与 DSCP。
3. **只收小发送端 `SendBufferSize`（16KB），不把接收端 `ReceiveBufferSize` 砍到 8KB**：
   - `15101` 端口复用了心跳、Matrix 与短剪贴板同步，8KB `SO_RCVBUF` 易引发 TCP Zero-Window 吞吐骤降，且**并不能丢弃已入队的旧鼠标包**；
   - **决策**：发送端 `16KB` `SO_SNDBUF` 让反压尽早回到应用层合并槽；接收端保留 `64KB` `SO_RCVBUF` 并配合用户态批量排空合并。
4. **不把 `SendClipboardDataUsingTCP` 全量切换至现有 `SendClipboardBeat`（15100 懒拉取）**：
   - 现有 `SendClipboardBeat` 仅在收到 `PackageType.MachineSwitched` 且未超过 `BIG_CLIPBOARD_DATA_TIMEOUT = 30000ms`（`Clipboard.cs:41`、`Receiver.cs:288-292`）时才触发拉取，且 All-PC 多播模式不会发送 `MachineSwitched`；盲目全量切换会破坏“复制 30 秒后切屏粘贴”与多播文本同步。
5. **严禁在 `Task.Run` / `new Task().Start()` 内修改 `ThreadPriority.BelowNormal`，且不采用固定限速**：
   - 修改 `ThreadPool` 工作线程优先级会永久污染全局线程池，且长耗时同步传输易耗尽线程池；
   - 固定令牌桶限速会拖慢空闲时的拖拽大文件速度；
   - **决策**：文件/剪贴板传输改用显式创建的独立后台线程（`BelowNormal`）+ **输入感知自适应让路（Input-Aware Pacing）**。

---

## 4. 详细技术设计方案

### Phase 1：鼠标输入热路径与传输层改造（核心止血，单端生效，双端最佳）

#### 4.1 发送端保序异步通道与原地移动合并（新增 `OutboundInputDispatcher`）
- **不可变值类型帧模型**：
  - 废除异步路径上对静态可变 `Event.MousePackage` / `Event.KeybdPackage`（`Event.cs:26-27`）的共享复用。
  - 定义 `readonly struct OutboundInputItem`，区分类型：
    - `RelativeMouseMove`（保存未编码的 `rawDx, rawDy`）
    - `AbsoluteMouseMove`（保存归一化后的 `x, y`）
    - `SwitchAnchorMouseMove`（切屏首帧初始定位，**禁止被后续普通移动合并吞没**）
    - `MouseButtonOrWheel`（点击、释放、滚轮、侧键）
    - `Keyboard`（键盘按下/抬起）
    - `ControlPacket`（`HideMouse`、`MachineSwitched`、`NextMachine`、`ExplorerDragDrop` 等）
- **原始增量累加规则（规避 `±100000` 编码叠加 Bug）**：
  - 当前 `InputHook.cs:256-257` 在调用 `Event.MouseEvent` 前已对 `dx, dy` 加上 `±Event.MOVE_MOUSE_RELATIVE`（`±100000`，即使 `dx == 0` 也会编码为 `+100000`）。若在编码后相加会变成 `±200000`，导致接收端光标瞬移 10 万像素。
  - **改造**：`InputHook` 向 `Event.MouseEvent` 传递未加 `MOVE_MOUSE_RELATIVE` 的原始 `(rawDx, rawDy)`（或携带显式 `bool isRelative`），**仅在后台发送线程出队序列化 32B 帧时**才执行 `rawDx < 0 ? rawDx - Event.MOVE_MOUSE_RELATIVE : rawDx + Event.MOVE_MOUSE_RELATIVE`。
  - 相邻 `RelativeMouseMove` 合并时累加 `sumDx += rawDx; sumDy += rawDy`（带饱和钳制，如 `[-32768, 32767]`）；若正负抵消后 `sumDx == 0 && sumDy == 0`，出队时直接跳过不发。
- **严格保序与零额外延迟规则**：
  - 带锁环形缓冲区（建议容量 `256`）+ `ManualResetEventSlim` 驱动单后台发送线程（`IsBackground = true`, `Priority = ThreadPriority.Highest`）。
  - 发送线程空闲时，首包入队**立即唤醒发送（0ms 定时器延迟）**；仅当发送线程正阻塞在上一帧 `SkSend` 上时，新到 `MouseMove` 若与**当前队尾未取走元素**同 `Des` 且同移动类型（同为 `RelativeMouseMove` 或同为 `AbsoluteMouseMove`），才原地合并至队尾。
  - 任何点击、释放、滚轮、键盘或切屏控制包均作为独立不可合并项追加到队尾，保证“移动先到位、点击后生效”。
  - 移除 `Event.cs:118-120` 与 `Event.cs:268-270` 在钩子线程上的 `Thread.Sleep(10)`（如需保留兼容释放间隔，仅放在后台发送线程且仅当后续无紧随释放帧时微休眠，绝不阻塞钩子线程）。
  - 发送线程独占复用预分配序列化缓冲（按字段偏移直接写入 `byte[64]` / `Span<byte>`，消除 `DATA.Bytes` 热路径 `new byte[]` 与 `GCHandle.Alloc`）。
  - `SocketStuff.Close()` / `ReopenSockets()` 时调用 `Clear()` 清空未发队列，防止重连后重放旧位移。
- **溢出策略**：极端断流导致队列达到容量 `256` 时，对可合并的 `MouseMove` 优先合并或丢弃最旧移动帧，绝不阻塞钩子线程，也不丢弃 `BUTTONUP` / `KEYUP` / 控制帧。

#### 4.2 钩子线程彻底剥离网络 I/O
- 在 `Common.cs` 新增纯内存非阻塞判活 `Common.HasConnectedSocketTo(ID remoteMachineID)`：仅在 `lock (sk.TcpSocketsLock)` 内检查是否存在 `!t.IsRetired && t.Status == SocketStatus.Connected && t.MachineId == (uint)remoteMachineID`（或 `remoteMachineID == Common.MachineID`）。
- `Event.PrepareToSwitchToMachine`（`Event.cs:171`）改调 `Common.HasConnectedSocketTo(newDesMachineID)`，不再于钩子线程触发 `TestSend` 同步写 `Hi` 包与 `Flush()`；保留 `Common.IsConnectedTo` 供后台巡检与剪贴板握手使用。
- 切屏发出的 `HideMouse` / `MachineSwitched` / `NextMachine` 同样投递进 `OutboundInputDispatcher`，确保与移动/按键严格保序。

#### 4.3 `SkSend` 锁外发送、单连接优选与快速故障切换
- 在 `lock (sk.TcpSocketsLock)` 内**仅做目标快照**（按 `MachineId` 分组，最多 `MachineStuff.MAX_MACHINE = 4` 台）：每台远端仅选 1 条 `primary`（优先 `IsClient == true` 且未 `IsRetired`）与最多 1 条 `fallback`（`IsClient == false`），**微秒级释放 `TcpSocketsLock`**。
- 对 `data.Des == ID.ALL` 同样按 `MachineId` 去重，杜绝双连接下重复广播同一包。
- 在锁外对每台目标执行 `sk.TcpSend(primary, ...)`；若失败则立即 `primary.Retire()`，并在本次调用内无缝尝试 `fallback` 重发；仅当主备均失败时才执行断连回退逻辑。
- 为消息 Socket 启用 TCP KeepAlive（`KeepAlive = true`、`TcpKeepAliveTime = 5`、`TcpKeepAliveInterval = 1`、`TcpKeepAliveRetryCount = 3`），加速半开死连接收敛。

#### 4.4 Socket 缓冲区调优与 Windows QWave QoS
- `SocketStuff.RunTcpConnection`（`SocketStuff.cs:1674-1677`）调整为：
  - `SendBufferSize = 16 * 1024`（16KB）
  - `ReceiveBufferSize = 64 * 1024`（64KB）
  - `NoDelay = true`
  - `SendTimeout = 500`
- 新增 `SocketQosHelper`：P/Invoke 封装 `qwave.dll`（`QOSCreateHandle`、`QOSAddSocketToFlow` 使用 `QOSTrafficTypeControl`、`QOSRemoveSocketFromFlow`、`QOSCloseHandle`）。
  - 连接建立后 best-effort 挂载 QoS 流；`qwave` 服务不可用或 API 失败时静默降级并仅记录一次日志，不影响连接建立。
  - 注意 `DualMode` IPv6 Socket 连接 IPv4-mapped 地址时的地址族处理与 Socket 关闭时的流释放顺序。

#### 4.5 接收端内部读缓冲、批量排空合并与热路径减负
- **`AuthenticatedStream` 内部读缓冲**（`src/MouseWithoutBorders/Core/AuthenticatedStream.cs`）：
  - 增加 `32KB` 内部读缓冲 `transportReadBuffer`（维护 `readBufOffset` / `readBufCount`），`ReadRecord()` 优先从内存缓冲切分 `2B big-endian length + ciphertext + 16B tag`，不足时仅调用一次底层 `transport.Read` 批量填充，大幅降低每帧 `recv` 系统调用次数。
  - 新增非阻塞探测方法 `bool TryPeekHasCompleteRecord()`：仅当**当前缓冲与可读字节足以完整构成下一条 AES-GCM 记录**时才返回 `true`（具体严格边界条件见第 7 章评审点 #2）。
- **接收端批量排空合并（Receive-Side Drain & Coalesce）**（`SocketStuff.RunTcpConnection` / `Receiver`）：
  - 当收到针对本机的 `PackageType.Mouse` 且 `dwFlags == WM_MOUSEMOVE` 时，在 `TryPeekHasCompleteRecord()` 返回 `true` 且未达单批上限（如 `64` 帧）的条件下循环读取后续记录：
    - 若下一帧通过去重且仍是针对本机的同模式 `WM_MOUSEMOVE`，直接合并（相对模式解码后累加 `sumDx, sumDy`，绝对模式覆写最新 `X, Y`）；
    - 若下一帧为非 `WM_MOUSEMOVE`（点击、键盘、切屏、剪贴板等），**立即先执行已合并的 `WM_MOUSEMOVE` 注入与边缘检测，再顺序处理该非移动帧**，严格维持因果序。
  - **边缘切屏兼容性**：`Receiver.cs:150-160` 在 `InputSimulation.MoveMouseRelative(sumDx, sumDy)` 后调用 `GetCursorPos(ref lastXY)` 再执行 `MoveToMyNeighbourIfNeeded(lastXY.X, lastXY.Y, Common.MachineID)`；Windows 会将光标钳制在虚拟桌面边界像素，大步长移动到达边缘时仍会精确落在切屏阈值内。
- **`CustomCursor.ShowFakeMouseCursor` 零开销短路**（`src/MouseWithoutBorders/Class/CustomCursor.cs:71-147`）：
  - `Common.MouseCursorForm` 读写改用 `Volatile.Read` / 线程安全读取；
  - 入口增加快速判断：若 `!Setting.Values.DrawMouse && Common.MouseCursorForm == null` 直接 `return`；
  - 若 `Setting.Values.DrawMouse == true` 但 `GetCursorInfo` 显示 `ci.flags == 1`（物理光标可见）且 `Common.MouseCursorForm == null`，同样直接 `return`，消除常态下每包跨线程 `BeginInvoke`。
- **接收线程优先级提升与去 STA**：
  - 将 `StartNewTcpServer`（`SocketStuff.cs:1091`）与 `StartNewTcpClientThread`（`SocketStuff.cs:1555`）线程优先级设为 `ThreadPriority.AboveNormal`；
  - 将 `Clipboard.SetClipboardData`（`Clipboard.cs:1418-1467`）中 `new DataObject()` 的创建移入 `Common.DoSomethingInUIThread` 回调内部（确保 OLE `DataObject` 在主 UI STA 线程构造），随后可安全移除接收线程多余的 `ApartmentState.STA`。

#### 4.6 热路径 `Setting` 读取无锁化
- 在 `src/MouseWithoutBorders/Class/Setting.cs` 中，为键鼠热路径读取的属性（`EasyMouse`、`MoveMouseRelatively`、`BlockMouseAtCorners`、`TransferFile`、`DrawMouse`、`HideMouse`）维护 `volatile` 缓存快照；
- 在 `ApplyLoadedSettings` 与各属性 `setter` 中同步更新快照；GPO 检查结果在启动时缓存（或低频刷新，避免热路径反复跨模块查询）；
- 确保热路径彻底脱离 `_loadingSettingsLock`，不受 `SaveSettingsToJson()` 同步写盘影响。

---

### Phase 2：内部文件与剪贴板传输资源隔离

#### 4.7 进程与线程优先级分层
- `src/MouseWithoutBorders/Class/Program.cs:231`：进程优先级从 `ProcessPriorityClass.RealTime` 调整为 `ProcessPriorityClass.High`。
- 明确优先级层级：
  - `InputCallback Thread` & `OutboundInputDispatcher`：`ThreadPriority.Highest`
  - `15101` 消息接收线程：`ThreadPriority.AboveNormal`
  - `15100` 文件/大剪贴板收发与 `SendClipboardDataUsingTCP`：改为显式创建的专用后台线程（`IsBackground = true`, `Priority = ThreadPriority.BelowNormal`），严禁在 `Task.Run` / `new Task().Start()` 内修改线程池线程优先级。

#### 4.8 输入感知自适应让路（Input-Aware Pacing）、缓冲池化与移除 `GC.Collect()`
- 在 `Common.cs` 新增 `LastInputActivityTick`（`long`，在收/发键鼠事件时通过 `Volatile.Write(ref ..., Environment.TickCount64)` 更新）。
- `Clipboard.cs:1269`：15100 端口文件/剪贴板 Socket 的 `SendBufferSize` / `ReceiveBufferSize` 从 `1024000` 收敛为 `128 * 1024`（128KB）。
- `WriteClipboardPayload` 与 `ReceivePayload`：废弃 `new byte[Common.NETWORK_STREAM_BUF_SIZE]`（1MB LOH 分配），改用 `ArrayPool<byte>.Shared.Rent(64 * 1024)`；`ReceivedDestinationFile`（`ReceivedDestinationFile.cs:27`）使用 `64KB` 缓冲与 `FileOptions.SequentialScan`。
- **自适应让路规则**：文件/大剪贴板循环每读写 `32KB`，检查 `Environment.TickCount64 - Volatile.Read(ref Common.LastInputActivityTick) < 150`；
  - 若 `< 150ms`（用户正在操作键鼠），主动 `Thread.Sleep(2)` 让出空口、CPU 与磁盘队列；
  - 若 `>= 150ms`（键鼠空闲），零休眠 **100% 满速传输**。
- 删除 `Clipboard.CheckClipboardEx`（`Clipboard.cs:367`）中的 `GC.Collect()`。
- `Clipboard.cs:1005-1022` 的 `ReportProgress()` 增加 `250ms` 时间戳节流（传输完成时强制刷新最终状态）。

#### 4.9 修复主通道剪贴板穿插鼠标包截断 Bug 与阈值分流
- 修复 `Clipboard.ReceiveClipboardDataUsingTCP`（`Clipboard.cs:569-596`）：穿插到达的合法控制/输入包经 `Receiver.ProcessPackage(data, tcp)` 消费后**不再递增 `unexpectedCount`**；仅对 `PackageType.Invalid` / `Error` / 未知包递增，彻底修复边传剪贴板边移动鼠标超过 100 次导致的截断与重入雪崩。
- 将 `MAX_CLIPBOARD_DATA_SIZE_CAN_BE_SENT_INSTANTLY_TCP`（`Clipboard.cs:42`）从 `1MB` 降至 `16KB`；将 `BIG_CLIPBOARD_DATA_TIMEOUT`（`Clipboard.cs:41`）从 `30_000ms`（30 秒）放宽至 `600_000ms`（10 分钟）。

---

## 5. 涉及文件与改动矩阵

| 文件（仓库相对路径） | 阶段 | 核心改动点 | 线协议兼容 |
| :--- | :---: | :--- | :---: |
| `src/MouseWithoutBorders/Core/OutboundInputDispatcher.cs`（新增） | Phase 1 | 单消费者保序发送线程、原始增量合并、零 GC 预分配序列化缓冲、队列清空与饱和丢弃策略 | 兼容 |
| `src/MouseWithoutBorders/Class/SocketQosHelper.cs`（新增） | Phase 1 | 封装 `qwave.dll` Best-Effort QoS 流挂载/释放，支持 DualMode 与服务缺失静默降级 | 兼容 |
| `src/MouseWithoutBorders/Class/InputHook.cs` | Phase 1 | 传递未加 `±100000` 的原始 `(rawDx, rawDy)` 与 `SwitchAnchor` 标记，保护 `4d90184` 回退逻辑 | 兼容 |
| `src/MouseWithoutBorders/Core/Event.cs` | Phase 1 | 改为入队 `OutboundInputDispatcher`，去掉静态 `DATA` 共享复用与钩子线程 `Thread.Sleep(10)`，切屏判活改调非阻塞 `HasConnectedSocketTo` | 兼容 |
| `src/MouseWithoutBorders/Core/Common.cs` | Phase 1/2 | 新增 `HasConnectedSocketTo` 与 `LastInputActivityTick`；`SkSend` 改为锁外 I/O + 按 `MachineId` 单连接优选与主备回退 | 兼容 |
| `src/MouseWithoutBorders/Class/SocketStuff.cs` | Phase 1/2 | `SendBufferSize=16KB` / `ReceiveBufferSize=64KB`、TCP KeepAlive、挂载 QoS、接收线程 `AboveNormal`、连接关闭清队列；15100 线程独立 `BelowNormal` | 兼容 |
| `src/MouseWithoutBorders/Core/AuthenticatedStream.cs` | Phase 1 | 增加 `32KB` 内部读缓冲与非阻塞 `TryPeekHasCompleteRecord()` | 兼容 |
| `src/MouseWithoutBorders/Core/Receiver.cs` | Phase 1/2 | 支持连续同模式 `WM_MOUSEMOVE` 批量排空合并；评估扩大去重窗口；`ClipboardAsk` 改用独立 `BelowNormal` 线程 | 兼容 |
| `src/MouseWithoutBorders/Class/CustomCursor.cs` | Phase 1 | `DrawMouse == false` 或物理光标可见且表单未创建时零开销短路，消除每包 `BeginInvoke` | 兼容 |
| `src/MouseWithoutBorders/Class/Setting.cs` | Phase 1 | 为热路径读取属性维护 `volatile` 缓存快照，彻底脱离 `_loadingSettingsLock` | 兼容 |
| `src/MouseWithoutBorders/Class/Program.cs` | Phase 2 | 进程优先级从 `RealTime` 调整为 `High` | 兼容 |
| `src/MouseWithoutBorders/Core/Clipboard.cs` | Phase 2 | 独立 `BelowNormal` 线程、128KB 缓冲、`ArrayPool` 64KB 分块、输入感知让路、移除 `GC.Collect()`、250ms 托盘节流、修复 `unexpectedCount`、阈值 `16KB` 与超时 `10min`、`DataObject` 移入 UI STA 线程 | 兼容 |
| `src/MouseWithoutBorders/Core/ReceivedDestinationFile.cs` | Phase 2 | `FileStream` 缓冲调至 `64KB` + `FileOptions.SequentialScan` | 兼容 |

---

## 6. 验证方案与回归测试矩阵

### 6.1 构建检查
- `dotnet build MouseWithoutBorders.slnx -c Release`

### 6.2 建议补充的核心单元测试
1. **`OutboundInputDispatcherTests`**：
   - 连续相对移动合并时正负抵消归零（`(+5,-3) + (-5,+3) -> 跳过发送`）；
   - `±100000` 编码仅在序列化时施加一次，绝不二次叠加；
   - `SwitchAnchorMouseMove` 不被后续 `RelativeMouseMove` 覆盖吞没；
   - `Move -> ButtonDown -> Move -> ButtonUp -> KeyDown -> KeyUp` 严格保序，中间移动可合并但不跨越按键边界。
2. **`AuthenticatedStreamReadBufferTests`**：
   - TCP 粘包（一次到达多帧）、半帧拆包（仅到达 header 1B / header+半包 payload / 缺 tag 末字节）下 `ReadRecord()` 完整性与 `TryPeekHasCompleteRecord()` 零阻塞准确性。
3. **`ReceiverMouseCoalescingTests`**：
   - 连续相对 `WM_MOUSEMOVE` 批量合并后总位移恒等；
   - 夹杂 `WM_LBUTTONDOWN` 时精确分段执行（先应用前半段合并位移，再执行点击）；
   - 单批合并上限（64 帧）下不饿死控制帧。
4. **`ReceiveClipboardInterleavedMouseTests`**：
   - 主通道接收剪贴板分片期间穿插 1000 个合法 `Mouse` 包，不触发 `unexpectedCount > 100` 提前截断，且数据完整还原。

### 6.3 端到端压测与验收标准
1. **外部满载下载压测**：客户端通过浏览器/Steam/局域网拷贝满速下载（分别测 Wi-Fi 与有线），主控端以 1000Hz 鼠标在客户端快速画圈、拖拽窗口、连续点击按钮：
   - 无肉眼可见的秒级拖尾回放；
   - `InputCallback Thread` 单次回调耗时 `< 1ms`，不误触发 `usingHookDeltaFallback` / `ParkMouseCursorForHookFallback()`；
   - 边缘来回切屏不丢焦点、光标停靠在退出边缘（`4d90184` 行为保持）。
2. **内部大文件传压测**：跨机拖拽 100MB 文件传输期间快速移动鼠标流畅无顿挫，停手 `> 150ms` 后文件自动恢复满速传输；托盘进度文本更新平稳不卡 Explorer。
3. **剪贴板与多播回归**：复制 `10KB` 文本、`500KB` 图片分别在即时切换、等待 2 分钟后切换、以及 All-PC 多播模式下验证粘贴完整性。

---

## 7. 请 Codex 重点交叉评审的问题清单（Review Checklist）

请 Codex 结合当前仓库源码，重点挑刺并给出明确结论或改进建议：

1. **切屏状态同步竞态**：`Event.MouseEvent`（`InputCallback Thread`）更新 `MachineStuff.desMachineID` / `SwitchLocation` 与异步 `OutboundInputDispatcher` 发送 `HideMouse` / `MachineSwitched` / 首帧 `SwitchAnchorMouseMove` 之间，是否存在跨线程可见性或包序反转边界（特别是快速往返切屏 `A -> B -> A` 场景）？
2. **`AuthenticatedStream.TryPeekHasCompleteRecord()` 无阻塞严密性**：在 AES-GCM 记录层（`2B big-endian length + ciphertext + 16B tag`）下，若底层 `NetworkStream` 仅到达了半条记录（如仅到了 `10B`，而完整记录需 `50B`），只看 `NetworkStream.DataAvailable` 会导致下一次 `ReadRecord()` 阻塞等待剩余 `40B`。请核查以下严格判定是否严密无死锁：
   - 将已到达的字节尽量以非阻塞方式（检查 `transportReadBuffer` 剩余字节 + `Socket.Available`）先比较 `totalAvailable >= HeaderSize`；若已知 `HeaderSize` 且 `buffered >= HeaderSize`，解析 `length` 后要求 `totalAvailable >= HeaderSize + length + TagSize` 才返回 `true`（或在仅 `transportReadBuffer` 内已完整容纳下一帧时才返回 `true`，不直接窥探 `Socket.Available`？需权衡系统调用与实时性）。
3. **`SkSend` 主备切换与接收端去重窗口交互**：当 `primary` 连接写超时/半开触发 `Retire()` 并立即在 `fallback` 连接重发同一 `data.Id` 时，若 `primary` 实际上已把字节推入了对端内核缓冲区，接收端 `Receiver.PreProcess` 当前 `QUEUE_SIZE = 50`（`Receiver.cs:29`）在 1000Hz 高吞吐下仅能覆盖 50ms 历史，是否足以防止点击/按键双执行？是否应将 `QUEUE_SIZE` 扩至 `256`（或对非移动帧单独保留更长去重窗口）？
4. **QWave 在服务模式与精简系统下的兼容性**：在 Windows Service 模式（`winlogon` 桌面 / `SYSTEM` 账户）或 `QWAVE` 服务被禁用时，`QOSCreateHandle` 的行为如何？`SocketStuff.Close()` 时 `QOSRemoveSocketFromFlow` 与 `connectionSocket.Dispose()` 的先后顺序是否存在阻塞或句柄泄漏风险？
5. **`MAX_CLIPBOARD_DATA_SIZE_CAN_BE_SENT_INSTANTLY_TCP` 下调至 `16KB` 对 All-PC 多播模式的影响**：`16KB~1MB` 之间的图片/文本在 All-PC 多播模式下原先走主通道广播；下调阈值后由于多播模式不会发送 `MachineSwitched`，懒拉取不会被触发。是否应：
   - 在 All-PC 激活期保留 `15100` 主动推送（`clientPushData = true`），或
   - 仅在非 `ID.ALL` 场景下调阈值，抑或在 `ClipboardBeat` 到达时由多播接收端按需主动拉取？
6. **`Setting` 热路径 `volatile` 快照一致性审计**：请核查仓库内所有修改 `EasyMouse`（包括 `InputHook.cs` 快捷键切换）、`MoveMouseRelatively`、`DrawMouse`、`HideMouse`、`TransferFile`、`BlockMouseAtCorners` 的代码路径，是否存在绕过 `Setting.Values` 属性 setter 直接修改 `_properties` 导致缓存脏读的路径？另外 `ApplyLoadedSettings` 与 `_loadingSettingsLock` 的内存可见性/锁序（注意 `Setting.cs:433` 注释提及与 `McMatrixLock` 的锁序约束）是否完全安全？
7. **输入感知自适应让路（Input-Aware Pacing）参数合理性**：`150ms` 活跃窗口与“每 `32KB` 休眠 `2ms`”（理论上限约 `15 MB/s`）在千兆有线环境下合适，但在实际有效吞吐仅 `5 MB/s` 的拥塞 2.4GHz Wi-Fi 下可能仍占满链路。是否建议根据**单次 `stream.Write` 耗时**动态缩放休眠时间，或调整为每 `16KB` 休眠 `3~4ms`（并结合 `WaitHandle` 可取消睡眠避免关闭连接卡顿）？
