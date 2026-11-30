# 青云试剑 · Unity 联机说明 (Qingyun.Net)

传输: Netcode for GameObjects 2.1 + Unity Transport 2.3, 房主权威(房主 = 服务器 + 玩家0), 默认 IP:端口直连(UDP 7777)。
只使用自定义命名消息(CustomMessagingManager), 不使用 NetworkObject/预制体/场景同步, 所以**不需要手动做任何预制体**。

## 代码结构 (Assets/_Qingyun/Net)
- `Pure/` 纯 C#(无 UnityEngine), 由 `C:\QingyunUnity\NetTests` 用 dotnet 测试: 二进制编解码 `WireCodec`(输入帧/快照/事件)、`Quant` 量化、`ControlCodec`/`Handshake`(版本握手、花名册)、`Endpoint`(IP:端口解析)、`SnapshotBuffer`(100ms 插值+时钟估计)、`PredictionReconciler`(预测校正)。
- `NetSession`: 房主/加入、连接审批(版本不一致 -> 中文拒绝原因)、昵称、ping/RTT(房主每秒 ping, 花名册带 RTT)、超时(8s)、事件。
- `NetGameDirector`: 房主 60Hz 模拟 / 20Hz 快照; 客人 30Hz 输入、插值渲染、预测校正。
- `INetGameBridge`: Game 层实现的接口(生成玩家、应用输入、产出/应用快照、事件、模式开始/结束、断线)。
- `LobbyView`: OnGUI 大厅(无需 Canvas/预制体)。`NetBootstrap`: 运行时用代码创建 NetworkManager+UnityTransport+上述组件。
- `NetDemo`: 不依赖 Game 层的联机冒烟测试(圆点+WASD+空格出剑)。
- `UGS/`: 可选 Unity Relay(join code), 仅在定义 `QY_UGS` 且装好 UGS 包时编译。

## 接入 Game 层
```csharp
var rt = Qingyun.Net.NetBootstrap.EnsureRuntime(myBridge /*INetGameBridge*/, true);
// 标题页「联机」按钮: rt.Lobby.Visible = true;  进入对局由房主在大厅点「开始」, 双方收到 OnModeStart。
```
消息: 输入 `qy.in`(UnreliableSequenced) / 快照 `qy.snap`(<=1100 字节用 UnreliableSequenced, 否则 ReliableFragmentedSequenced) / 事件 `qy.ev`、花名册 `qy.roster`、准备 `qy.ready`(可靠) / `qy.ping``qy.pong`。
一次性动作(出剑/闪身等)带 16 位序号, 在每个输入帧里重复发送直到快照 `AckActionSeq` 确认, 房主按序号去重, 丢包不丢动作。
位置量化 0.1m(±3276m), 速度 0.01, 气血/灵力/真气 0.1(≤6553), 状态计时 0.025s(≤6.375s)。6 角色+40 法宝+3 云团约 0.9KB。

## 本机测试
1. 快速冒烟: 新建空场景, 挂 `NetDemo` 组件(或启动参数 `-qynetdemo`)。
2. 两个实例: 构建一个 exe + 编辑器同时运行; 或 Multiplayer Play Mode(Unity 6 自带虚拟玩家) / ParrelSync 克隆工程。
3. 实例 A: 昵称 -> 「创建房间」(端口 7777)。实例 B: 房主填 `127.0.0.1:7777`(同机)或房主显示的局域网 IP -> 「加入」 -> 「准备」。A 点「开始」。
4. 验证版本握手: 把 B 的 `NetSession.BuildIdOverride` 设成别的值, 加入应被拒绝并提示「版本不一致」。

## 端口与防火墙
- 房主需放行 **UDP 7777**(Windows 防火墙首次运行弹窗选「允许」, 或手动入站规则)。
- 局域网/VPN(ZeroTier、Radmin、Tailscale): 客人填房主在该网络里的 IP。
- 公网: 路由器做 UDP 7777 端口映射到房主机器, 客人填公网 IP; 做不到就用 VPN 或 Relay。
- 若 IP 列表选错网卡, 点「刷新 IP」或手动告诉对方正确地址。

## 可选 Unity Relay (QY_UGS)
1. Package Manager 安装 `com.unity.services.relay`(会带上 core/authentication), 并在 Project Settings > Services 关联 Unity 项目。
2. Project Settings > Player > Scripting Define Symbols 加 `QY_UGS`。
3. 大厅出现「Relay 创建房间 / Relay 加入」: 房主得到房间码(join code), 客人输入码加入。此部分未经 Unity 内验证。
Lobby 服务未接入(join code 已足够两人联机)。

## 需要在 Unity 里手动做的
- 无需预制体/场景对象。Package 已在 manifest(NGO 2.1.1, transport 2.3.0)。
- 如有编译错误, 对照报告里的「NGO API 假设」逐项核对; 若 `UnityTransport.ConnectTimeoutMS` 等不存在, 在 Scripting Define 加 `QY_NO_UTP_TIMEOUTS`。
- 项目 Active Input Handling 任意(IMGUI 大厅与演示不依赖输入系统)。

## 3v3 自定义房间 (云海正邪)
模式 `NetGameMode.Arena3v3`, 大厅里选「云海正邪 3v3」创建房间即可, 房间界面 `RoomView` 由 `NetBootstrap` 自动创建。
- 新消息(全部可靠): `qy.room`(房间全量状态, 房主→客人)、`qy.rcmd`(房间指令, 客人→房主)、`qy.chat`(聊天, 经房主转发)、`qy.res`(结算)。
- 房主在 `NetSession.Room`(纯 C# `RoomModel`)里校验所有指令; 客人只持有 `RoomState` 副本。
- 设计、规则、Game 层必须实现的接口见 `Docs/ROOM_3V3.md` (`INetTeamGameBridge`)。
- 本机保存的法宝配置: `Application.persistentDataPath/qy_loadouts.json`。
- 测试: `C:\QingyunUnity\NetTests` 新增 `RoomTests.cs` (配置校验、座位/AI/锁定/平衡、开局流程、编解码、胜负、聊天限速)。
- NetDemo 仍只演示 2 人模式; 3v3 需要 Game 层实现 `INetTeamGameBridge` 后才能真正开打(没有实现时「开始」会提示并取消倒计时)。
