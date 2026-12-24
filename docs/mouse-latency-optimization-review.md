# 鼠标延迟优化方案交叉评审

**建议修订后实施。** 优先移除输入线程上的同步网络调用，按目标隔离发送，并修复剪贴板截断。建议保留现有 TCP 协议，暂缓 UDP 扩展。以下三项会影响用户操作，实施前需要调整。

| 原稿建议 | 可能造成的回归 | 首版处理 |
| --- | --- | --- |
| 相对移动求和，正负抵消就跳过 | 漏掉中间触边，改变点击落点 | 保留逐事件语义，分开测试批量读取与移动合并 |
| 超时后换连接重发同一包 | 点击重复或按下与释放颠倒 | 固定每个目标的写连接，结果未知时中断控制并恢复输入状态 |
| 即时剪贴板降至 16 KiB | 其他电脑可能一直拿不到图文 | 保留 1 MiB 阈值，先修复组装和发送调度 |

评审对象为 [Draft v1.0](mouse-latency-optimization-plan.md)。原稿基线为 `4d90184`，本次核对的是 `aedb175`（DWB v1.1.0）和 2026-12-24 工作区。后者含未提交的主题和界面改动，配置代码行号按该工作区标注。当前版本已在 15101 上增加 [IP 配对分流与前缀回填](../src/MouseWithoutBorders/Class/SocketStuff.cs#L1050-L1067)。本次只评审设计和验证计划，保留现有端口、线格式和 Raw Input 边缘停靠行为。

## 已验证的边界

用 .NET SDK 11.0.101 执行 `dotnet build MouseWithoutBorders.slnx -c Release --no-restore --disable-build-servers -m:1`，4 个项目构建成功。基线有 4 条 [WFO2000 警告](../src/Compat/SettingsLibrary/MouseWithoutBordersProperties.cs#L32-L41)。最新工作区另指定临时输出目录复建，0 错误，5 条警告，多出 1 条 [WFO3002](../src/MouseWithoutBorders/Form/Settings/SettingsForm.Designer.cs#L12)。[解决方案](../MouseWithoutBorders.slnx) 当前没有测试项目。

另用独立进程加载本次构建的 `DWB.dll`，直接调用现有方法。记录层测试使用内存双工流，输入耗尽时让底层读取立即报告缺数据。未启动 DWB 界面、连接真实电脑或注入系统输入。

| 实验 | 当前实现的结果 | 对方案的影响 |
| --- | --- | --- |
| [PreProcess](../src/MouseWithoutBorders/Core/Receiver.cs#L39-L81) 依次收到 A、B 发往同一目标的 `Keyboard(Id=500)` | A 通过，B 被过滤 | 仅按 Id 去重会误丢其他机器的输入 |
| A 的 500 号包之后插入 49 个不同编号的移动，再尝试重复 500 号包。再插入第 50 个移动，重试一次 | 第一次被过滤，第二次通过。重复的 `ClipboardText` 两次都通过 | 50 是全局条数，不能保证去重持续时间 |
| 用 [ReadMessageFrame](../src/MouseWithoutBorders/Class/SocketStuff.cs#L818-L847) 读取 64 B 剪贴板消息 | 单条 64 B 记录和两条 32 B 记录均能解出。拆分时只提供第一条完整的 50 B 传输记录，仍尝试再次读底层流 | 完整记录不足以保证完整消息就绪。当前发送器通常一次写整帧，拆分是接收兼容性测试 |
| 用内存 `IIOProvider` 暂停配置写入，预热后另起 9 个线程分别读取第 6 节的六项、MachineId 和两项矩阵配置 | 写入暂停时完成 0/9，放行后完成 9/9。未访问用户配置文件 | 即使六项全部绕过锁，读本机 ID 和探边仍可能等待写盘 |

这些实验验证了现有代码行为。外部下载时各瓶颈的实际占比、qWAVE 效果和双机延迟仍需测量。

## 1. 切屏、队列与输入顺序（清单 1，§4.1–4.3）

### 切屏由多个线程发起

[Event.PrepareToSwitchToMachine](../src/MouseWithoutBorders/Core/Event.cs#L157-L233) 先写新目标、坐标和计数并触发 `EvSwitch`，随后处理拖拽、通知旧机隐藏、修改当前目标、通知新机。[接收线程](../src/MouseWithoutBorders/Core/Receiver.cs#L199-L205) 也能直接调用它。[快捷键和 All-PC](../src/MouseWithoutBorders/Core/MachineStuff.cs#L1026-L1068)、[心跳](../src/MouseWithoutBorders/Core/MachineStuff.cs#L725-L735)、[发送失败](../src/MouseWithoutBorders/Core/Common.cs#L962-L979) 都能改目标。[Helper](../src/MouseWithoutBorders/Core/Helper.cs#L88-L125) 与 [InputHook](../src/MouseWithoutBorders/Class/InputHook.cs#L209-L230) 在不同分支消费可变的定位状态。[EvSwitch](../src/MouseWithoutBorders/Core/Common.cs#L112) 是自动重置事件，不能保存每次切换的坐标和顺序。

**建议让输入线程串行提交切换。** 其他线程送入请求，携带连接实例、来源和预期旧目标。把新旧目标、定位坐标及坐标系、切换代号和必要的拖拽参数一次捕获。邻机计算直接返回目标和坐标，避免再读共享的 [newDesMachineIdEx](../src/MouseWithoutBorders/Core/MachineStuff.cs#L203-L218)。先提交连续的控制项与首个绝对定位，再允许新目标的输入入队。保留旧机的释放和隐藏动作，不能按“目标已变化”一概清空。每台机器内部保序，跨机器无法承诺到达先后。

- **切屏后先点击。** [非移动事件](../src/MouseWithoutBorders/Class/InputHook.cs#L398-L404) 也会消费唯一的 [定位计数](../src/MouseWithoutBorders/Class/MouseLocation.cs#L15-L18)，但 [按钮注入](../src/MouseWithoutBorders/Class/InputSimulation.cs#L356-L390) 不带移动标志。首事件是按键、点击或滚轮时也要先发一次定位，去掉下一次回调的重复消费。线上没有锚点标志，接收端不能保证认出锚点，首版保留绝对移动的原始顺序。
- **快速往返。** A→B→A→C 后，B 的迟到失败不能把 C 拉回本机。只有连接实例、目标和切换代号仍匹配才允许回退。[重连](../src/MouseWithoutBorders/Core/Common.cs#L1347-L1365) 时取消旧发送器，禁止已出队项重新查找新的 `Common.Sk`。迟到的 `NextMachine` 要核验当前控制目标和连接。A→B→A→B 重用同一连接时，线上没有切换代号，无法完全辨别旧请求，100 ms 防抖也无法解决。
- **锁屏和拖拽。** [全机锁屏快捷键](../src/MouseWithoutBorders/Class/InputHook.cs#L629-L651) 临时进入 All-PC、发按下与释放、退出并锁本机。入队时固定目标集合，桌面退出前在钩子外安排有界发送与失败处理。保留 [ExplorerDragDrop 对 Src 的特殊用法](../src/MouseWithoutBorders/Core/DragDrop.cs#L373-L387)，不能统一重写为本机。

### 仍有绕过异步队列的同步路径

[单行布局的 LiveMachineMatrix](../src/MouseWithoutBorders/Core/MachineStuff.cs#L953-L962) 在探边时逐台调用 [IsConnectedTo → TestSend](../src/MouseWithoutBorders/Core/Common.cs#L821-L886)，早于 `Event.cs` 里的判活。[拖拽](../src/MouseWithoutBorders/Core/DragDrop.cs#L390-L439) 和快捷键切换也有直接发送。即使新判活只读表，后台 [剪贴板握手](../src/MouseWithoutBorders/Core/Clipboard.cs#L1304-L1318) 仍可能持同一把表锁发包，[连接清理](../src/MouseWithoutBorders/Class/SocketStuff.cs#L2333-L2384) 也会在锁内关闭套接字。

把已认证连接、矩阵和在线状态发布为只读路由快照，输入线程只读快照。后台探测先取连接引用，锁外写入，再按实例核对结果。保留握手中的身份与连接校验、广播的矩阵过滤及 `exceptDes`。过期快照只允许触发受保护的失败回退。

### 队列过载必须有确定结果

单个发送线程在 All-PC 中被一台慢机阻塞，健康目标也会等待。建议每台远端独立有界队列和串行写入器，合并范围限于同一连接、切换代号、目标、模式和连续移动段。锁内只操作队列及唤醒状态，发送、回调和等待放在锁外。若使用 `ManualResetEventSlim`，判空与重置必须和入队通知协调，避免丢失唤醒。

256 项全是不可合并事件时，有限容量、永不阻塞、永不丢失无法同时成立。禁止删除点击前唯一的移动或切屏定位。为已接纳的按下预留释放空间，先限制重复按下。仍耗尽则中止该目标的控制并回到本地，记录故障。接收端按来源跟踪本程序注入且未释放的键和鼠标按钮，断开时只清理该来源仍持有的状态。现有 [ReleaseAllKeys](../src/MouseWithoutBorders/Core/InitAndCleanup.cs#L207-L237) 有 2 秒节流且只处理修饰键，旧接收端无法保证完整恢复。

## 2. 非阻塞排空与位移合并（清单 2，§4.5）

**首版只消费内存里已经完整的消息。** [Socket.Available](https://learn.microsoft.com/en-us/dotnet/api/system.net.sockets.socket.available) 只报告套接字排队字节数，[DataAvailable](https://learn.microsoft.com/en-us/dotnet/api/system.net.sockets.networkstream.dataavailable) 只说明有数据可读。仅当记录头已在手、没有其他读者且中间层没有未计入的数据时，原稿的字节数相加才可估算一条记录是否齐全。当前还有 [PrefixedStream](../src/MouseWithoutBorders/Core/AuthenticatedStream.cs#L335-L383)、[未消费明文](../src/MouseWithoutBorders/Core/AuthenticatedStream.cs#L199-L224) 和会循环补读的 [ReadEx](../src/MouseWithoutBorders/Class/Extensions.cs#L18-L30)。不要把探测与一次可能阻塞的常规读取拼在一起。

1. 每条连接一个读取者。普通读取允许短读并循环补齐，保留跨次剩余字节。批量路径提供 `TryReadBufferedMessage`，不得触发底层读取。缓存不足时先注入累计移动，再回普通读取。
2. 先用已认证的剩余明文。需要下一条记录时，缓冲不足 2 B 就停止排空。读出长度后先拒绝超过 16 KiB 的值，再判断是否已有 `2 + length + 16` B。完整记录按原顺序验证一次，保留 [握手确认](../src/MouseWithoutBorders/Core/AuthenticatedStream.cs#L142-L150)、[结束标记](../src/MouseWithoutBorders/Core/AuthenticatedStream.cs#L209-L218) 与 [截断处理](../src/MouseWithoutBorders/Core/AuthenticatedStream.cs#L263-L290)。不得提前推进序号或丢失半帧。
3. 按 [IsBigPackage](../src/MouseWithoutBorders/Core/DATA.cs#L124-L132) 组装 32/64 B 消息。保留部分消息，统一执行校验、连接有效性检查和去重，每包只预处理一次。遇到非移动、不同来源或模式、达到帧数或时间预算时，先提交前面的移动再处理边界项。回调不得持有流锁。

**暂缓默认合并相对移动。** 假设右边界为 1919，从 1918 先走 +5 再走 −5，逐步钳制会触边并可能切屏，即使不切屏也会回到 1914。合并为零会停在 1918，完全漏掉 [单像素边缘检测](../src/MouseWithoutBorders/Core/MachineStuff.cs#L239-L256)。此外 [SendInput 回退路径](../src/MouseWithoutBorders/Class/InputSimulation.cs#L231-L252) 的相对移动受 [Windows 指针速度与加速阈值](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-mouseinput) 影响。同向求和也可能改变实际落点。

先验证不合并的基线，再单独试验积压时的合并。只对无拖拽、无按键按下且允许损失中间轨迹的移动启用。遇到反向、转折和切屏时分段。发送端不知道远端边界和加速状态，若要求轨迹等价就保留逐事件注入。原始增量使用宽整数累计，超界分拆并仅编码一次，饱和截断与“总位移恒等”冲突。

## 3. 主备切换与去重（清单 3，§4.3）

**不接受写超时后立即在备连接重发输入。** 先经旧连接发 `Down`，再经新连接发 `Up`，两者 Id 不同，即便去重无限长也可能先释放再按下。[输入注入锁](../src/MouseWithoutBorders/Core/Common.cs#L482-L496) 只能串行执行，无法还原跨连接顺序。[现有发送代码](../src/MouseWithoutBorders/Core/Common.cs#L918-L960) 会遍历全部匹配连接，只有两条都连接成功时才会双发。

- 每个目标固定一条输入写连接。首次选择时可优先客户端连接，新连接出现时不抢占活跃流。保留备用连接的接收能力。明确还未开始写的项可在安全切换点改投，已尝试写且结果未知的输入不盲重发。发生中断时停止旧输入序列、恢复按键状态并重新定位，接受可能丢失在途输入的代价。无对端确认时无法承诺跨连接恰好一次执行。
- 为兼容旧端双发，按认证对端和本地连接组生命周期维护去重集合。同一对端同时在线的两条连接共用一个窗口，全部断开后更新代号。连接身份取 [握手登记的 MachineId](../src/MouseWithoutBorders/Class/SocketStuff.cs#L1691-L1718)，不能只取可被复用的包头 `Src`。[包号](../src/MouseWithoutBorders/Core/Common.cs#L920) 也会被其他目标和控制消息消耗，不能等待连续编号。
- 1000 包/秒时 256 个唯一包只覆盖约 256 ms，8000 包/秒时约 32 ms。建议用有容量及时间上限的哈希集合加淘汰队列，按测得的双路到达差调整。键、按钮、滚轮和控制包单独保留，避免被移动挤出。窗口扩大无法修复旧接收端或重建因果顺序。

## 4. qWAVE 与连接生命周期（清单 4，§4.4）

**作为可关闭的实验项。** [QOSCreateHandle](https://learn.microsoft.com/en-us/windows/win32/api/qos2/nf-qos2-qoscreatehandle) 要求版本 1.0。失败返回 0，立即读取系统错误码。文档列举了资源禁用、服务依赖失败等情况，没有为 SYSTEM、winlogon 或服务禁用保证统一的结果。DLL 或入口缺失、初始化失败、绑定失败都应继续普通 TCP，按原因限频记录，休眠恢复后重建。不要为启用此优化更改服务或防火墙配置。

[QOSAddSocketToFlow](https://learn.microsoft.com/en-us/windows/win32/api/qos2/nf-qos2-qosaddsockettoflow) 允许已连接 TCP 省略目标地址，并明确限制 IPv4/IPv6 混合地址。分别测试原生 IPv4、IPv6 和 [DualMode](../src/MouseWithoutBorders/Class/SocketStuff.cs#L1460-L1461) 上的映射地址。挂载成功也不能保证路由器或 AP 提供 WMM 优先调度。[Control 类型](https://learn.microsoft.com/en-us/windows/win32/api/qos2/ne-qos2-qos_traffic_type) 会同时标记同一连接上的剪贴板流量，802.1p 还有适用条件。只在普通消息连接完成认证后尝试绑定。

每连接独占一个 QoS 句柄和流最容易管理。正常关闭时先在套接字有效期间 [移除流](https://learn.microsoft.com/en-us/windows/win32/api/qos2/nf-qos2-qosremovesocketfromflow)，再关闭套接字并释放句柄。异常或取消时让 [Retire](../src/MouseWithoutBorders/Class/SocketStuff.cs#L143-L164) 立即中断 I/O，由 [连接所有者的 finally](../src/MouseWithoutBorders/Class/SocketStuff.cs#L1634-L1644) 统一释放一次。[QOSCloseHandle](https://learn.microsoft.com/en-us/windows/win32/api/qos2/nf-qos2-qosclosehandle) 会移除该句柄的所有流，异常路径无需再使用已关闭的 SOCKET 数值。挂载、移除及关闭要协调所有权，避免并发调用和在全局锁内等待。

## 5. 剪贴板分流与穿插输入（清单 5，§4.9）

**兼容版本保留 1 MiB 即时阈值，先修复接收循环。** [即时文本和图片](../src/MouseWithoutBorders/Core/Clipboard.cs#L478-L553) 始终发给 `ID.ALL`，与复制时是否处于 All-PC 无关。只在普通模式降阈值，仍会破坏“先复制再进入 All-PC”、热键直切和已在目标机时的同步。现有自动拉取既有 [收到 MachineSwitched](../src/MouseWithoutBorders/Core/Receiver.cs#L277-L295)，也有 [切回本机](../src/MouseWithoutBorders/Core/Event.cs#L219-L230)，但 [快捷键切换](../src/MouseWithoutBorders/Core/MachineStuff.cs#L1026-L1045) 并不发该通知。新发送端也不能把旧接收端的 30 秒变成 10 分钟。

| 方案 | 评审意见 |
| --- | --- |
| 对每台机器主动推送 15100 | 可做后续实验，需冻结内容、目标和版本，验证单向可达性、[接收互斥与 3 秒等待](../src/MouseWithoutBorders/Core/Clipboard.cs#L748-L756)。[现有发送方法](../src/MouseWithoutBorders/Class/SocketStuff.cs#L1973-L1980) 会优先读取当前拖拽文件，不能直接复用来推送之前的图文 |
| 仅非 All-PC 降到 16 KiB | 仍依赖下一次切换。广播期间模式和接收端版本可变，不建议 |
| 见到 Clipboard 通知就拉取 | [文件与目录](../src/MouseWithoutBorders/Core/Clipboard.cs#L405-L431) 也用同一通知。没有内容类型与版本时无法仅拉图文，可能引入额外文件传输或用陈旧内容覆盖新复制 |

建议让主接收循环成为唯一读者。[现有分片循环](../src/MouseWithoutBorders/Core/Clipboard.cs#L557-L621) 在第 101 个穿插事件后提前结束，随后仍尝试解码。它还绕开 [主循环的连接和消息检查](../src/MouseWithoutBorders/Class/SocketStuff.cs#L1800-L1825)。无效帧多已在 `ReadMessageFrame` 抛错，仅修改计数条件覆盖不了中断情形。

将上述接收方法原样放入临时测试程序，用内存队列替代网络，用计数替代输入注入和剪贴板写入。在两个不同的 48 B 文本分片间插入 0 或 100 包时，两片都到达解码入口。插入 101 或 1000 包时，只收到第一片就调用了解码，队列分别剩 2 和 901 包。这个实验只验证分片控制流，未执行真实解压或系统粘贴。

1. 每连接维护一个组装状态。同类型分片追加，其他合法消息正常处理，只有收到 `ClipboardDataEnd` 才提交。超时、类型冲突、断开、取消和超过大小上限时放弃整组，必要时丢弃到结束标记再同步。1 MiB 需要 21,846 个 48 B 分片，最后一片含填充，另有结束帧。文本分流按压缩后的有效长度计算，[GetBuffer](https://learn.microsoft.com/en-us/dotnet/api/system.io.memorystream.getbuffer) 返回的容量可能更大。
2. 发送端同一目标一次只允许一个剪贴板序列，绑定同一连接至结束，按需生成分片。中断不能把半段续到新连接。旧端双发按连接分别组装，不能逐片跨连接去重后再拼接。完整结果再按对端和本次传输的包号范围抑制重复提交。两次复制不得合并成同一次。
3. **旧接收端仍会在第 101 个穿插包处截断。** 未知版本按旧端处理。单连接上要保证一组分片从首片到结束之间，其他消息合计不超过 100，连心跳和探测也计入。所有写入必须经过同一调度器。限制穿插会增加输入等待，优先在输入空闲时启动大组传输，并测试连续输入下的最坏等待。无法同时保证旧端不截断和输入永不排队。
4. 如果两条已认证连接同时可用，可单独试验把整组图文固定到空闲的第二条连接。键鼠及其控制帧始终留在原连接。要测复制后立刻粘贴的顺序、断流及只剩单向连接的表现。跨连接缺少提交确认，不能默认启用此策略。延长懒拉取有效期前，还需让本机新复制撤销旧的待拉取通知，避免覆盖更新的内容。

## 6. 设置快照与锁序（清单 6，§4.6）

**六项运行时逐项写入均走属性，整组装载绕过 setter。** 在 `src` 下核对了属性名、底层字段名和整对象替换点。以下是运行时写入入口，另有 [默认值初始化](../src/Compat/SettingsLibrary/MouseWithoutBordersProperties.cs#L188-L204) 和 JSON 反序列化。

| 属性 | 属性外的写入入口 | 底层写入位置 |
| --- | --- | --- |
| EasyMouse | [输入快捷键](../src/MouseWithoutBorders/Class/InputHook.cs#L617)、[命令](../src/MouseWithoutBorders/Core/CommandEventHandler.cs#L93)、[生成新密钥](../src/MouseWithoutBorders/Class/Program.cs#L415-L425)、[下拉框](../src/MouseWithoutBorders/Form/frmMatrix.cs#L1168)、[重新配置向导](../src/MouseWithoutBorders/Form/frmMatrix.cs#L1339-L1355) | [EasyMouse.Value](../src/MouseWithoutBorders/Class/Setting.cs#L613-L635)，可能触发保存 |
| MoveMouseRelatively | [设置页](../src/MouseWithoutBorders/Form/frmMatrix.cs#L1190) | [MoveMouseRelatively](../src/MouseWithoutBorders/Class/Setting.cs#L928-L945) |
| DrawMouse | [设置页](../src/MouseWithoutBorders/Form/frmMatrix.cs#L1196) | [DrawMouseCursor](../src/MouseWithoutBorders/Class/Setting.cs#L1182-L1199) |
| HideMouse | [设置页](../src/MouseWithoutBorders/Form/frmMatrix.cs#L1156) | [HideMouseAtScreenEdge](../src/MouseWithoutBorders/Class/Setting.cs#L876-L893) |
| TransferFile | [设置页](../src/MouseWithoutBorders/Form/frmMatrix.cs#L890) | [TransferFile](../src/MouseWithoutBorders/Class/Setting.cs#L537-L560)，setter 未持配置锁。[本仓库的 GPO 实现](../src/Compat/GPOWrapperStub.cs#L21) 固定返回未配置 |
| BlockMouseAtCorners | [设置页](../src/MouseWithoutBorders/Form/frmMatrix.cs#L1150) | [BlockMouseAtScreenCorners](../src/MouseWithoutBorders/Class/Setting.cs#L637-L654) |

**需要统一写入时机。** [首次加载和文件重载](../src/MouseWithoutBorders/Class/Setting.cs#L158-L214) 都调用 [ApplyLoadedSettings](../src/MouseWithoutBorders/Class/Setting.cs#L230-L301)，在生产路径由 `_reloadLock` 串行化，替换 `_settings` 和 `_properties` 时未与 setter 共用 `_loadingSettingsLock`。[无文件监视器的构造函数](../src/MouseWithoutBorders/Class/Setting.cs#L407-L416) 也直接赋值。旧对象的写入与新对象发布可能交错，六个独立的 `volatile` 值还可能来自不同版本。

1. 采用一个只含不可变值的快照。把首次初始化、第二构造路径、重载和各 setter 纳入同一套发布规则，包括 TransferFile。在短临界区提交新配置、生成版本并一次 `Volatile.Write` 发布。每次输入处理只取一次快照。读文件后重新检查版本，防止覆盖读取期间发生的本地更新。
2. [Common.MachineID](../src/MouseWithoutBorders/Core/Common.cs#L249) 每次访问仍会进入 [MachineId](../src/MouseWithoutBorders/Class/Setting.cs#L1388-L1423) 的锁。保留首次生成、持久化和 [ID 冲突重分配](../src/MouseWithoutBorders/Class/SocketStuff.cs#L2341-L2347) 语义，发布已经确定的运行时 ID。探边还依赖 [矩阵布局](../src/MouseWithoutBorders/Class/Setting.cs#L567-L611)、全屏例外和快捷键。把这些路径纳入阻塞测试。
3. [矩阵读写](../src/MouseWithoutBorders/Core/MachineStuff.cs#L901-L944) 会按 `McMatrixLock → _loadingSettingsLock` 取锁，[配对设置写入](../src/MouseWithoutBorders/Class/Setting.cs#L781-L811) 也可能按 `_pairingKeyLock → _loadingSettingsLock` 保存。持配置锁时只计算变化，释放后再做主题通知、光标处理、矩阵失效、密钥检查、重连和广播。不能把整个重载回调包进配置锁。原来依赖读取 DrawMouse 时等待写者的 [矩阵比较](../src/MouseWithoutBorders/Class/Setting.cs#L267-L281) 要改为显式的版本检查。
4. [保存任务](../src/MouseWithoutBorders/Class/Setting.cs#L313-L381) 虽在后台落盘，仍持配置锁跨越 [原子替换和重试](../src/Compat/SettingsLibrary/SettingsUtils.cs#L61-L100)。用独立串行写入器处理不可变 JSON，保留保存序号、防自触发和失败回滚。实测 [Properties.Clone()](../src/Compat/SettingsLibrary/MouseWithoutBordersProperties.cs#L234-L239) 返回原对象，不能把该引用传到后台再序列化。

## 7. 文件传输让路（清单 7，§4.7–4.8）

**保留 150 ms 作为首轮试验值。不要逐块固定休眠，也不要按单次 Write 耗时推算链路速度。** 如果等待恰好等于参数，每 32 KiB 等 2 ms 的上限约为 15.6 MiB/s，16 KiB 等 3 或 4 ms 分别约为 5.2 或 3.9 MiB/s。某次写入很快可能只是本地缓冲还有空间，阻塞很久也可能已经完成了限速。按耗时追加同等休眠会重复惩罚慢链路。

在本机 Windows 10.0.26300、.NET 11.0.1、普通优先级线程上，用 `Stopwatch` 计时。每组预热 5 次、测量 128 次，未主动调整系统定时精度。[Windows 的等待时长受时钟分辨率和调度影响](https://learn.microsoft.com/en-us/windows/win32/api/synchapi/nf-synchapi-sleep)。

| 请求与拟用块大小 | 实测等待 p50 | 实测等待 p95 | 仅按平均等待折算的速率 |
| --- | ---: | ---: | ---: |
| Sleep(2)，32 KiB | 15.98 ms | 16.28 ms | 2.01 MiB/s |
| Sleep(3)，16 KiB | 16.01 ms | 16.32 ms | 0.98 MiB/s |
| Sleep(4)，16 KiB | 15.81 ms | 16.27 ms | 1.00 MiB/s |
| 未触发的 WaitOne(2)，32 KiB | 15.81 ms | 16.17 ms | 1.97 MiB/s |

表中未计网络、磁盘和加解密，不能外推为真实文件吞吐。可取消等待有助于退出，超时精度仍需测量。

**建议先在 15100 的发送端控制总量。**

1. 在真实输入入队和有效远端输入到达时更新时间，用单调时钟。不要让本程序注入的回声、心跳或旧积压反复延长活跃窗口。区分本机用户操作和目标连接的输入，避免一台电脑永久压低全网传输。
2. 每个采样窗口统计有效字节、输入排队时间、最老待发项年龄及写入阻塞占比。窗口可先试 100–250 ms。进入活跃期时根据近期可用吞吐保守降低发送预算，输入积压增大就继续缩减，连续平稳再逐步恢复。没有吞吐样本时先限制突发量。单独的本地排队指标看不到路由器下行排队，需同时做真实链路对照。
3. 按已发字节和单调时钟计算下一发送时刻，扣除已经消耗的读写时间。只在提前用尽预算时进行可取消等待。限制可积攒的额度，避免一次长等待后集中补发。接收端先正常排空，双端同时固定等待会额外压低吞吐。空闲 150 ms 后解除主动限制，验收以同链路空载对照为准。
4. 覆盖 [文件循环和内存图文两条发送路径](../src/MouseWithoutBorders/Class/SocketStuff.cs#L2239-L2277)。后者目前一次写完整数组，[记录层](../src/MouseWithoutBorders/Core/AuthenticatedStream.cs#L169-L180) 内部再按 16 KiB 切分。只修改文件循环会漏掉大图文。缓冲区按传输租借、在 `finally` 归还并清除内容，按实际有效字节发送。保留 [结束标记、长度校验、取消检查](../src/MouseWithoutBorders/Core/Clipboard.cs#L1165-L1207) 及 [临时文件提交与清理](../src/MouseWithoutBorders/Core/ReceivedDestinationFile.cs#L18-L47)。进度可按 250 ms 合并，成功状态等校验和提交完成后再显示。

**外部下载不经过这些循环。** 让路只处理 DWB 自身占用的带宽。针对浏览器、Steam 等下载，首先测输入回调、发送积压和接收注入，分别判断本地阻塞与网络排队。不能用内部传输改善推断外部下载场景也已解决。

## 实施前还需修正的假设

- **输入频率和休眠。** [RAWMOUSE](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rawmouse) 允许移动事件合并，[采集代码](../src/MouseWithoutBorders/Form/frmInputCallback.cs#L156-L174) 也过滤绝对和零增量。应实测回调与发包频率。[左右键抬起](../src/MouseWithoutBorders/Core/Event.cs#L116-L121) 确实睡眠 10 ms。但 [键盘回调传入的是 Flags](../src/MouseWithoutBorders/Class/InputHook.cs#L432-L458)，[键盘休眠分支](../src/MouseWithoutBorders/Core/Event.cs#L267-L271) 却比较 [窗口消息号](../src/MouseWithoutBorders/Core/WM.cs#L42-L56)。常规松键是 [LLKHF_UP 位](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-kbdllhookstruct)，不能把每次松键都计入 10 ms 收益。
- **帧大小。** [WriteMessageFrame](../src/MouseWithoutBorders/Class/SocketStuff.cs#L746-L763) 按数组长度写入。直接复用整个 64 B 缓冲发送 32 B 鼠标包会让尾部变成下一帧。应显式传有效切片，保持魔数、校验和、字段偏移、键盘时间戳及 [DATA 联合布局](../src/MouseWithoutBorders/Core/DATA.cs#L24-L73)。用旧序列化输出逐字节对照。接收端仍有数组和对象分配，避免把局部改动称为全链路零分配。
- **套接字。** 320,000 B 除以 50 B 是容量估算，不能据此认定实测积压 6400 帧。16 KiB 也能容纳约 327 条等长记录。保留 NoDelay，分别测现值、仅减发送缓冲、再减接收缓冲三组的队列年龄、超时和剪贴板吞吐。[KeepAlive](https://learn.microsoft.com/en-us/windows/win32/winsock/so-keepalive) 处理空闲连接，无法代替写入超时和积压治理。
- **UI 等待。** [Helper.MainFormDot](../src/MouseWithoutBorders/Core/Helper.cs#L200-L219) 会在 [输入钩子](../src/MouseWithoutBorders/Class/InputHook.cs#L314-L322) 和接收路径被调用。跨线程时 [InvokeInFormThread](../src/MouseWithoutBorders/Core/Common.cs#L430-L478) 每轮休眠 16 ms 并可能处理嵌套消息。单改假光标无法保证回调小于 1 ms。[假光标](../src/MouseWithoutBorders/Class/CustomCursor.cs#L71-L149) 若已排队显示、尚未创建窗体，随后隐藏请求看到 null 就返回，会留下旧光标。建议只投递一次刷新，让窗体所属线程读取最新显隐和坐标，处理更新与退出竞态。
- **线程优先级。** 支持移除 [RealTime](../src/MouseWithoutBorders/Class/Program.cs#L228-L235)，先试 Normal 进程加输入线程提级。按 [Windows 基础优先级表](https://learn.microsoft.com/en-us/windows/win32/procthread/scheduling-priorities)，High 进程的 BelowNormal 线程仍是 12，普通进程的普通线程是 8。.NET 当前实现会在 [工作项返回后](https://github.com/dotnet/runtime/blob/main/src/libraries/System.Private.CoreLib/src/System/Threading/ThreadPoolWorkQueue.cs#L920-L930) 尝试 [恢复线程优先级](https://github.com/dotnet/runtime/blob/main/src/libraries/System.Private.CoreLib/src/System/Threading/Thread.cs#L229-L261)。原稿所称的永久污染过于绝对。采用专用工作线程的主要理由是隔离长时间同步 I/O。限制并发，保留取消、身份上下文和接收互斥。[项目的 Thread 封装](../src/MouseWithoutBorders/Core/Thread.cs#L20-L105) 没有 IsBackground。
- **剪贴板线程。** 单独验证移除 STA，把 [DataObject 构造和填充](../src/MouseWithoutBorders/Core/Clipboard.cs#L1464-L1510) 一并放到 UI 线程。异步 [SetImage](../src/MouseWithoutBorders/Core/Clipboard.cs#L1550-L1579) 还要保证 [图像所依赖的流仍有效](https://learn.microsoft.com/en-us/dotnet/api/system.drawing.image.fromstream?view=net-8.0)，或先复制出独立图像。

## 落地顺序与验收

先记录旧版基线，再分三批变更。每批单独测量，保留关闭新策略的方式。

1. **修复已复现的问题。** 增加跨对端同号测试、剪贴板单读者组装、配置写入隔离。移除主动全量 GC，减少重复 UI 投递并检查隐藏光标的时序。
2. **隔离慢连接。** 路由快照、切屏串行化、每目标发送队列、断连恢复和非阻塞批量读取一起验证。先保持逐事件注入和原始协议。检查输入回调栈无网络写入、同步 UI 等待或配置落盘等待。
3. **用对照试验选参数。** 分别开关移动合并、缓冲区调整、文件让路、优先级和 qWAVE。若只有外部下载场景仍然拖尾，先区分主机积压和链路排队，再决定是否需要新的传输协议。

| 回归组 | 最小用例 | 通过条件 |
| --- | --- | --- |
| 切屏和首事件 | A→B→A，A→B→A→B，覆盖 100 ms 防抖内外。首次直接点击、键盘、滚轮。多屏负坐标、屏角、拖拽、Raw Input 失效后恢复 | 有效切换只定位一次，点击落在目标处。被拒绝的切换不改变目标。旧回调不覆盖新目标，退出边缘停靠保留 |
| 慢机和压力 | All-PC 中一台写入暂停 500 ms，另一台正常。填满 256 个非移动项并触发重连、关机或桌面切换 | 正常目标无需等慢机超时。没有旧输入重放、重复点击、残留按下或悬挂写线程 |
| 读缓冲和去重 | 只到 1 B 头、10/50 B、缺最后 1 B、64 B 跨两条记录、连续多帧、结束标记、异常截断。第 64/65 帧插入点击。双路迟到、两端同号、包号回绕 | 可选排空阶段底层读取次数为 0。合法消息只处理一次，边界前先提交移动，异常不提交残帧 |
| 剪贴板 | 分片间插 0/100/101/1000 包。缺结束标记、连续两次复制、旧端双发。按有效长度测 16 KiB 和 1 MiB 各自的前后 1 B。先复制再进 All-PC、热键直切、2 分钟后切屏 | 升级接收端只提交完整内容一次，新复制不被旧结果覆盖。旧接收端单列超限结果，未满足兼容要求时不默认开启激进穿插 |
| 配置和 UI | 模拟写入暂停、重载与快捷键并发、矩阵更改、主题切换。先排队显示假光标再立刻隐藏 | 输入看到完整版本，写入暂停不阻塞读取，无锁序反转、残留窗体或旧设置覆盖 |
| 真实链路 | 有线及 Wi-Fi，分别空闲、外部下载、DWB 传 100 MiB、低速链路。新旧端四种组合。禁用 qWAVE、睡眠恢复、服务桌面和配对分流 | 对照第 6.3 节逐项验收。记录停手后最后一次注入的拖尾时间、活跃和空闲吞吐、取消耗时、连接和句柄是否回落 |

每组保留相同硬件、布局和输入轨迹，记录钩子耗时、每目标等待时间、发送阻塞、接收至注入耗时的 p50、p95、p99 和最大值。原稿要求单次回调小于 1 ms，应另列超限次数和对应调用路径。单机阶段用单调时钟，跨机测量先校准时钟或用同一外部时间源。不要直接相减两台机器的 `TickCount64`。记录计数与时长即可，无需记录键值或剪贴板内容。
