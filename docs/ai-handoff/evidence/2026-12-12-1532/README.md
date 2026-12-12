# 2026-12-12 15:32 采集：活动层角色列表仍点不动，0009 兜底未命中

用户原话：「还是点不动」。本次为 ISSUE-0009 部署（14:58 上线）后的第一次实测。

## 结论先说

0009 的修复**没有被触发过**，所以它不可能修好这个现象：

- 兜底只在 handler 抛 `NotImplementedException`（且是生成的抽象基类 stub）时介入。
- 本次实测全程 `unimpl` 计数为 **0**，`Fallback reply` 日志为 **0**。
- 客户端这次点角色列表走的是 `CS_LobbyCancelEvent` + `CS_LobbyTriggerEvent`，这两个 handler 都是**已实现**的（`LobbyHandler.cs:1700/1707`），回包照常发出。
- 更关键：有 **7 个包在 `PacketDispatcher` 更早的一层就被丢掉了** —— `!packet.IsResolved`（这个 build 的 proto 里根本没有该 msg id），直接 `return`，那一层完全没有兜底。

## 实测时间线（2026-12-12 15:31，conn 127.0.0.1:58311）

| 时间 | 事件 | 证据 |
|---|---|---|
| 15:31:18 | 登录，level 60 / 240 体力正常 | `rpc-pairs.txt` seq 1 |
| 15:31:20–21 | 启动第二批请求，**4 个包被 drop**：10650、12655、29054、10378 | `server-log-excerpt.txt` WRN 行 |
| 15:31:34 | 进入活动层/宿舍，批量初始化 seq 175–198 | `rpc-pairs.txt` |
| 15:31:34 | **3 个包被 drop：29054(seq183)、29780(seq190)、29760(seq191)** | seq 183/190/191 在 trace 里整段缺失 |
| 15:31:45 | 用户点角色列表：`CS_ClientDataUpload`(199) 零回包；`CS_LobbyCancelEvent`(200) 回显；`CS_LobbyTriggerEvent`×3(201–203) 回显 eventId | `rpc-pairs.txt` |
| 15:31:46 → 15:32:03 | **17 秒客户端零请求**（界面等状态） | trace 空档 |
| 15:32:03 | 用户点整备室，`CS_ControlRoomInfo` 正常回包（说明 TCP 没断、主界面可操作） | seq 204 |
| 15:32:32 | 客户端断开 | `server-log-excerpt.txt` 末行 |

## 七个被丢弃的包（全部空 payload）

| raw msg id | 时刻 | 位置 | seq |
|---|---|---|---|
| 10650 | 15:31:20 | 启动批 | — |
| 12655 | 15:31:21 | 启动批 | — |
| 10378 | 15:31:21 | 启动批 | — |
| 29054 | 15:31:21 / **15:31:34** | Lobby 批，紧跟 `CS_LobbyBuffInfo`(29102) 之后 | **183** |
| 29780 | 15:31:34 | 紧跟 `CS_ControlRoomScheme`(21999) 之后 | **190** |
| 29760 | 15:31:34 | 紧接 29780 | **191** |

六个包的线上字节一律是 `xx xx 00 00`（长度字段 = 0），即**无参 GET 型请求**。选证明细见 `schema-gap-packets.md`。

## 为什么这解释「按钮全锁、画面能转」

1. 客户端 15:31:34 拉活动层初始化数据，其中 3 条请求没拿到回包。
2. 15:31:45 用户点角色列表时，客户端**没有发起任何新的数据请求**（只有埋点上报 + 事件取消/触发）——说明它用的是本地已有状态。
3. 本地状态缺这 3 条 → 角色卡片的按钮 enable 条件判不出来 → 全部锁死；3D 场景渲染不依赖这些数据，所以画面照转。
4. `CS_LobbyTriggerEvent` 回包只有 `ABAPKEKAPCJ{eventId}` 回显，`INCNFOFGJFB`（`RepeatedField<uint>`）为空，客户端拿不到「事件已开始/已结束」的推进信号，点了也不会推进。

## 附带确认的事实

- 线上 DLL（15:32 时）：Common `25fc7a6e…`、GameServer `aa422ba8…`，即 c71c856 那版（0009 已含）。
- `NTRSimulator.Common/Protocol/MsgId.cs` 与 `GF2Deobfuscated.cs` 的枚举都不含 10650 / 12655 / 10378 / 29054 / 29760 / 29780 —— 这不是「handler 没写」，是**协议号在 schema 里就不存在**。
- Lobby 段编号在 29053（`SC_LobbyClaimAllLove`）之后直接跳到 29100（`CS_LobbySaveEvent`）；29754（`SC_LobbyWeddingAsmrClaimReward`）之后跳到 29900（`CS_RedDotInfo`）。缺口位置与客户端发包位置吻合，说明客户端版本比本 build 的 proto 新。
- 同样的 6 个 id 在 12-11 19:38、12-12 13:13、14:19 的会话里都出现过（`evidence/2026-12-12-1419`、`1429`）。即这是**长期存在**的 schema 缺口，不是今天新出现的。

## 本次处置

新增 ISSUE-0011，并在 `fork/ai/issue-0011-schema-gap-ack` 上做了一次**可回滚的最小 ACK 实验**（不含业务语义）：

- `Connection.SendRawReply(seq, rawMsgId, payload)`：允许按原始 msg id 直接发空包。
- `PacketDispatcher.SchemaGapAcks`：白名单 `29054→29055`、`29760→29761`、`29780→29781`，命中则回空包代替丢弃。

这不是「实现功能」，只是让客户端不再无限等回包，用来 A/B 判断卡死是不是由这三个缺口造成。若实测无效，直接回滚到 `backup-2026-12-12-1535/`。

## 复现与核对方式

```powershell
# 线上是否触发 ACK
Select-String -Path "$env:LOCALAPPDATA\NTRSimulator\applog.txt" -Pattern "acknowledged with empty"
# 是否还有缺口包被丢
Select-String -Path "$env:LOCALAPPDATA\NTRSimulator\applog.txt" -Pattern "no protobuf mapping"
```
