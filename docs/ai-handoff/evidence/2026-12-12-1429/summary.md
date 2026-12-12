# 2026-12-12-1429  活动层角色列表点击卡死 / 漏回包统一兜底盘点

## 用户描述

14:28 反馈：「点完之后没反应，我不能点其他按钮了，页面还是可以转动移动的」，并问这类问题能不能统一解。
即 UI 处于等待回包态，进程未崩、连接未断（`SC_Sync` 一直正常往返）。

## 我看到的

- 采集到 RPC 1200 条，其中 handler 抛异常 0 条；被调用但**未实现**的 RPC：1 个（`unimpl.txt`）：
  `MsgCsLobbyFinishEvent x2 (raw 29008)`。
- 关键时间线（14:23:55 起，之后到 14:29 只有 `CS_Sync`/`SC_Sync`）：

```
12-12 14:23:55.989 in  seq=212  MsgCsLobbyFinishEvent  { "eventId": 2000008 }
12-12 14:23:55.991 in  seq=212  evt=unimpl  LobbyHandler.HandleLobbyFinishEvent :: { "eventId": 2000008 }   <- 无 out
12-12 14:23:56.022 in  seq=213  MsgCsLobbyTriggerEvent { "HIOILHEPJCK": 2000009 }
12-12 14:23:56.022 out seq=213  MsgScLobbyTriggerEvent { ... }                                            <- 有回包
12-12 14:24:18.688 in  seq=214  MsgCsLobbyFinishEvent  { "eventId": 2000009 }
12-12 14:24:18.688 in  seq=214  evt=unimpl                                                             <- 无 out
12-12 14:24:18.689 in  seq=215  MsgCsLobbyTriggerEvent { "HIOILHEPJCK": 2000012 }
12-12 14:24:18.689 out seq=215  MsgScLobbyTriggerEvent { ... }
12-12 14:24:19 ~ 14:29  仅 CS_Sync / SC_Sync（每 30s），无任何游戏 RPC
```

- `applog.txt` 两处 `WRN Handler LobbyHandler.HandleLobbyFinishEvent was called for MsgCsLobbyFinishEvent but is not implemented`
  （14:23:55、14:24:18），无异常堆栈；`error` 事件全轨迹 0。

## 全量盘点（统一解的依据）

`rpc-trace.jsonl` 全轨迹 6505 行（12-11 19:43:59 ~ 12-12 14:29:19），按 `(conn, seq)` 配对，
**有 in 无 out 的 `CS_*` 共 10 种 / 108 次**：

| 次数 | msg | 首次 |
|---|---|---|
| 32 | MsgCsSupportChip | 12-11 19:44:00.142 |
| 16 | MsgCsGetGuildSupplyList | 12-11 19:44:00.136 |
| 16 | MsgCsNrtPvpInfo | 12-11 19:44:00.290 |
| 14 | MsgCsStageRecord | 12-11 19:44:00.289 `{type:61}`（ISSUE-0006 已修） |
| 11 | MsgCsPlan | 12-11 20:38:30.627 `{type:22}` |
| 11 | MsgCsGuildApplyList | 12-11 20:38:31.426 |
| 10 | MsgCsGetGuildBattleMissionInfo | 12-11 20:38:30.601 |
| 4 | MsgCsClientDataUpload | 12-11 20:42:36.946 |
| 2 | **MsgCsLobbyFinishEvent** | **12-12 14:23:55.989**（本次卡死） |
| 1 | MsgCsLoveVow | 12-11 20:42:09.842 |
| 1 | MsgCsGetGuildScoreRank | 12-12 13:13:37.996 |

`unimpl` 事件只有 2 种：`MsgCsLobbyFinishEvent`(2)、`MsgCsLoveVow`(1)。
静态扫描 `switch (request.Type)`：`ActivityHandler.cs:11` **无 default**（4 个 case），
`StageHandler.cs:15` 已有 default（19 个 case，ISSUE-0006 补的）。

漏回包分三类，统一发生在**分发层**：
1. handler 未实现 → `NTRSimulator.Common.Proto/tcp/GF2DeobfuscatedTcp.cs` 生成的基类抛 `NotImplementedException`，
   `NTRSimulator.Common/Packets/PacketDispatcher.cs:61,72` 捕获后只记 `RpcTrace.Unimplemented` + WRN，**不回包**。
2. `switch` 无 default → 未知 type 直接走完不 Send（ActivityHandler）。
3. `PacketDispatcher.Dispatch` 的其它无回包路径：`:29` 未解析包 drop、`:37` 无 handler drop、`:83` 其它异常只记 error、
   以及 handler 正常返回但自己没 Send 的情况。
   `PacketHandlerRegistry.HandlerEntry` 带 `ReplyMsgId`（来自 `PacketHandlerAttribute.RespMsgId`，默认 `MsgNone`），
   `MsgId` 枚举里 `MsgCsLobbyFinishEvent` / `MsgScLobbyFinishEvent` 成对相邻，`MsgIdResolver` 可做 raw/MsgId 转换。

## 判断

属于**客户端等待回包的 UI 卡死**，不是掉线、不是回包字段错、不是客户端崩溃。
共性：任何 `CS_*` 没有配对 `SC_*`，客户端就不解锁按钮，但渲染线程还在（页面能转能移动）。
所以逐个给 handler 打补丁会不断复发（0006 → 0009 已是第二次），正确落点是分发层的统一兜底。

## 交付物（供用户挑选活动用，只读取证）

- `activity-catalog-full.csv`：**602 行全量活动**（`ActivityListData` + `activity_catalog.csv` 官方档期 +
  `LangPackageTableCnData` 中文名 + 图标 + 是否在 13 个默认集），602 行全部有中文名。
- `activity-entrance-list.csv`：**52 行主页推荐位**（`ActivityEntranceData`，含 `f3`/`f4` 500xx、文本 id、
  中文名、图片资源、`f11` 期数）。第 12 期 = `2201 火花之罪`；第 23 期 = `4201 热寂悖论`、
  `3601 忒弥斯棋局`、`4001 金翅雀与橄榄枝`。
- 入口 f3/f4（500xx）与活动 id（6xxxx）**零交集**，印证 ISSUE-0008 的「两套编号」结论。

## 结论 / 待办

→ 见 ISSUE-0009（框架层统一兜底）、ISSUE-0010（全量活动池 + 主页推荐位自选）
