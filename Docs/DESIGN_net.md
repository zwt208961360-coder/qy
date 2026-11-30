# 青云试剑 · 联机设计 (N1 传输层 / N2 同步层 共读)

## 现状(诚实说明)
代码里**没有**写过联机层; 只有架构上的"预留": 多角色(ACTORS, team 'p'/'e')、玩家与 AI 共用同一批动作函数(fireSword/fireWave/raiseGuard/blinkActor/castMist/meleeSlash/ctlStart/qiChannel...), AI 用 aiThink 产出"输入"。但玩家 P 是单例, 输入来自全局 keys/cam, 所以要做一层"控制器抽象"+ 同步。

## 目标
两人联机(以后可扩 4 人):
1. **合作·云海群战**: 房主=陆沉, 客人=林霜(由真人操控, 替换 AI 师姐; 客人用自己的法宝配置: 随身剑+玉盾, 飞剑 3, 青云心法, 神识), 对抗 魇雾真人/血影/鬼手 (AI)。
2. **对战·演武场**: 房主 vs 客人 (同境界筑基, 同配置, 各自 team 不同), 可选带 AI 观战无。
3. 与单机共存: 联机是标题页新按钮「联机」, 不影响现有流程。

## 网络模型: 房主权威 (host-authoritative) + WebRTC DataChannel, 无服务器
- 发行包是从 file:// 直接打开的静态文件, **没有后端**。传输用 WebRTC DataChannel; 信令采用"手动交换连接码"(复制粘贴, 一串压缩后的 SDP, 约 500~1500 字符; 可同时生成二维码? 不需要)。局域网直接连通(host candidates); 跨公网用 STUN (默认 stun:stun.l.google.com:19302 与 stun:stun.qq.com:3478, 允许在 UI 里关闭/改); 仍连不上就提示 "双方在同一局域网/用 VPN(ZeroTier/Radmin)/Tailscale"。
- 开发测试用 **BroadcastChannel('qy-net-dev')** 同源双标签自动配对(不需要复制粘贴), 与 WebRTC 共用同一 API。
- 房主运行完整模拟(现有 stepGame 逻辑); 客人**不模拟**, 只:
  - 以 30Hz 把输入帧发给房主: {seq, t, mv:[x,z], up, down, dash, yaw, pitch, aim:[x,y,z]|null(锁定目标id), held:{shield,lmb...}, events:[动作事件: 'sword'|'wave'|'blink'|'mist'|'jade'|'qi'|'melee'|'ctlStart'...]};
  - 收 20Hz 状态快照, 缓冲 ~100ms 做插值渲染, 本人角色做客户端预测(本地用同样的移动函数先走, 收到快照后平滑校正)。
- 房主对远端角色: 不跑 aiThink/updatePlayer, 而是 `applyRemoteInput(A, input, dt)`, 内部调用与玩家相同的动作函数(奇偶性: 玩家能做的, 远端玩家都能做)。
- 快照(紧凑 JSON 数组或 Float32 二进制; 目标 <3KB/帧): 每个角色 {id, pos, vel, yaw, hp, ling, qi, flags(fly, shieldUp, defKind, dead, bind, cloudBroken, dashing, ctl...), loadout 耐久 summary}, 每把飞行/回收中的法宝 {id, owner, kind, state, pos, dir, dur, flags}, 云团 {id, c, r, life, team}, 场景/战斗状态 {mode, timer, wave}, 一次性事件队列(飘字/音效/粒子/喊话/横幅), 房主侧 bark/对白文本。
- 客人侧 HUD/镜头/神识标记/锁定: 全部本地基于快照渲染; 客人自己的法力/真气/耐久由快照提供; 状态栏/技能冷却用快照里的冷却字段。
- 断线处理: 心跳 ping(每 1s), 超时 6s 判断线, 房主弹出"对方已离线, 继续单人/结束"; 客人回到标题。
- 同步版本号握手: 双方 build id 必须一致(QY.BUILD), 不一致提示"版本不一致"。
- 安全: 不执行对端发来的任何代码, 只解析 JSON/数字, 对输入做范围夹取(防作弊不是目标, 但要防崩溃)。

## 接口约定 (N1 实现 / N2 使用) —— `QY.net`
```
QY.net = {
  role: null|'host'|'guest',            // 连接建立后设置
  state: 'idle'|'hosting'|'joining'|'open'|'closed',
  ping: 0,                              // ms (RTT)
  // 房主: 创建房间 -> 返回 Promise<string> 连接码(offer); 等客人的 answer 码: acceptAnswer(code)
  host(opts) -> Promise<offerCode>, acceptAnswer(answerCode) -> Promise<void>,
  // 客人: join(offerCode) -> Promise<answerCode>  (把 answerCode 发给房主)
  join(offerCode) -> Promise<answerCode>,
  // 开发/同机: 同源 BroadcastChannel 自动配对 (房主 hostLocal(), 客人 joinLocal())
  hostLocal(), joinLocal(),
  send(type: string, payload: any, reliable=true),   // 发送 JSON 可序列化对象; unreliable 用于快照/输入(开 unordered, maxRetransmits=0 的通道)
  on(type, fn(payload, meta)), off(type, fn),
  onState(fn(state, info)),             // open/closed 变化
  close(),
  stats: {sent, recv, bytesIn, bytesOut}
}
```
消息 type 保留: 'hello'(版本握手/昵称/配置), 'input', 'snap', 'ev'(可靠事件), 'chat', 'ready', 'start', 'bye'。
## UI (N1)
标题页新增「联机」按钮 -> 联机面板(金墨风, 与 index.html 现有 HUD 风格一致, 不改既有 id): 选择模式(合作云海群战 / 对战演武场), 「创建房间」(显示连接码 + 复制按钮 + 粘贴客人应答码框) / 「加入房间」(粘贴房主码, 显示应答码 + 复制), 同机测试按钮(hostLocal/joinLocal), 状态/延迟显示, 昵称。连接成功后双方显示"准备", 房主点开始 -> 调用 N2 提供的 `QY.netgame.startCoop()` / `startDuel()` (客人侧由 'start' 消息触发 `QY.netgame.onStart(mode, cfg)`)。游戏内左上角常驻小延迟指示。
## 同步层 (N2)
`QY.netgame`: startCoop(), startDuel(), onStart(mode,cfg), update(dt) (stepGame 里调用), isGuest(), isHost(), 客户端模式下 stepGame 的行为: 不跑权威模拟, 改为 applySnapshot + 视觉更新(沿用现有可视化函数, 用同步来的状态驱动)。
