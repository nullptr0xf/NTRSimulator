---
id: ISSUE-0011
title: 六个客户端请求在 schema 缺口层被直接丢弃，分发兜底没有覆盖这一层
status: deployed-pending-client-verify
severity: critical
area: framework
created: 2026-12-12
updated: 2026-12-12
branch: ai/issue-0011-schema-gap-ack
---

## 已知现象

2026-12-12 15:31 实测（ISSUE-0009 部署后）：活动层角色列表点击后按钮仍然全锁，
画面可转、心跳正常。用户原话「还是点不动」。

**0009 不是这次的原因，且本次完全没被触发：**

- 全程 `unimpl` 诊断 0 条，`Fallback reply` 日志 0 条。
- 客户端这次走的是 `CS_LobbyCancelEvent`(29013) + `CS_LobbyTriggerEvent`(29006)×3，
  两个 handler 都是已实现的 override，回包照常发出。
- 真正的问题在更早一层：`PacketDispatcher.Dispatch` 开头的
  `if (!packet.IsResolved) { … return; }` —— 这个 build 的 proto 里根本没有该
  msg id，包在进入 handler、进入兜底、进入 trace 之前就被丢掉了。

## 证据

`evidence/2026-12-12-1532/`：`README.md`（时间线＋结论）、`rpc-pairs.txt`（配对轨迹）、
`server-log-excerpt.txt`（服务端日志）、`schema-gap-packets.md`（编号缺口对照）。

七个被丢弃的包，payload 全为 0（无参 GET 型请求）：

| raw msg id | 时刻 | seq | 上下文 |
|---|---|---|---|
| 10650 | 15:31:20 | — | 启动批 |
| 12655 | 15:31:21 | — | 启动批 |
| 10378 | 15:31:21 | — | 启动批 |
| 29054 | 15:31:21 / 15:31:34 | **183** | 紧跟 `CS_LobbyBuffInfo`(29102) 之后 |
| 29780 | 15:31:34 | **190** | 紧跟 `CS_ControlRoomScheme` 之后 |
| 29760 | 15:31:34 | **191** | 紧接 29780 |

`MsgId.cs` 与 `GF2_deobfuscated.proto` 的枚举里，
29053（`SC_LobbyClaimAllLove`）之后直接跳到 29100（`CS_LobbySaveEvent`），
29754（`SC_LobbyWeddingAsmrClaimReward`）之后直接跳到 29900（`CS_RedDotInfo`）。
29054 / 29760 / 29780 都落在这两个空洞里 —— 客户端版本比本 build 的 proto 新。
同样的编号在 12-11 19:38、12-12 13:13、14:19 的会话里都出现过，是长期缺口。

为什么表现为「按钮全锁」：15:31:45 用户点角色列表时，客户端**没有发起任何新的
数据请求**（只有埋点上报与事件取消/触发），说明它用的是 15:31:34 那批初始化数据。
其中 3 条没回包 → 角色卡按钮的 enable 条件判不出来 → 全锁；3D 场景不依赖这些
数据，所以画面照转。随后 `CS_LobbyTriggerEvent` 回包只有 `ABAPKEKAPCJ{eventId}`
回显、`INCNFOFGJFB`（`RepeatedField<uint>`）为空，客户端拿不到推进信号，
点了也不推进。

## Resolution（本分支所做，属实验性探针，不含业务语义）

- `Connection.SendRawReply(sequenceId, rawMsgId, payload)`：允许按原始 msg id
  直接发一个包（`BasePacket.FromIMessageBytes` 不要求有 protobuf 类型）。
- `PacketDispatcher.SchemaGapAcks`：白名单 `29054→29055`、`29760→29761`、
  `29780→29781`（沿用本 schema 里 CS 偶数 / SC = CS+1 的成对规律），
  命中则回**空 payload** 代替丢弃，并记录
  `Raw msg id … acknowledged with empty …` 日志。
- **不做**的事：不猜消息内容、不构造业务字段、不扩大到未经验证的编号、
  不改变已解析消息的任何行为。10650 / 12655 / 10378 暂不处理（周边整段无枚举，
  语义完全未知，且不在活动层链路上）。

本探针只回答一个问题：卡死是不是这三个缺口造成的。是 → 进入下面的「真正修复」；
否 → 回滚 `app/backup-2026-12-12-1535/`，转去查 `SC_LobbyTriggerEvent` 的回包内容。

## 下一步（若 ACK 有效）

空包只能临时解开等待，客户端拿到的仍是空数据。真正修复需要补齐 schema：

1. 拿到与本客户端版本匹配的 proto（或从客户端资源里反解 `29054/29055`、
   `29760/29761`、`29780/29781` 的 message 定义）。
2. 按定义生成 handler 并返回真实数据（例如 29054 落在
   `LobbyMiniGamePay` / `LobbyClaimAllLove` 之后，语义大概率属 Lobby 好感度或
   MiniGame 状态族）。
3. 回归：`CS_LobbyTriggerEvent` 的 `INCNFOFGJFB` 到底该填什么，需要对照官方
   抓包确认，否则事件触发仍不会推进。

## 回滚

```
copy app\backup-2026-12-12-1535\NTRSimulator.Common.dll   app\
copy app\backup-2026-12-12-1535\NTRSimulator.GameServer.dll app\
```
然后 `run_bg.cmd` 重启。备份里是 0009 版本（Common `25fc7a6e…` / GameServer `aa422ba8…`）。
