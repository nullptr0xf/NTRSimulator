---
id: ISSUE-0009
title: 点击后 UI 卡死（漏回包）需在分发层统一兜底，不要逐个 handler 打补丁
status: deployed-pending-client-verify
severity: critical
area: framework
created: 2026-12-12
updated: 2026-12-12
evidence: evidence/2026-12-12-1429, evidence/2026-12-12-1500
branch: ai/issue-0009-unified-reply
---

## 现象

1. 14:23:55 点活动层角色列表后「没反应，不能点其他按钮，页面还是可以转动移动」（用户 14:28 补充）。
2. 不是掉线、不是进程崩溃：`SC_Sync` 每 30 秒正常往返直到 14:29 采证结束。
3. 这是同一类问题的**第二次**：ISSUE-0006 是 `CS_StageRecord type=61` 无 default 不回包导致退出后界面点不动，
   当时只给 `StageHandler` 补了 default；这次是 `CS_LobbyFinishEvent` 未实现不回包。

## 共性机制

客户端按「请求 → 回包」配对驱动 UI；任何 `CS_*` 没收到配对 `SC_*`，就停在等待态、按钮全锁，
但渲染线程还活着（能转能移动）。逐个 handler 加 default / 补实现只会不断复发，
**根因在分发层没有「本次请求必须有一个回包」的保证**。

## 已确认的证据

证据原件 `evidence/2026-12-12-1429/`（诊断脚本全量产物 + `summary.md` + 全量盘点表）。

- 14:23:55.989 / 14:24:18.688 两条 `MsgCsLobbyFinishEvent`（`eventId` 2000008 / 2000009，raw 29008），
  均只有 `in` + `evt=unimpl`，**无 `out`**；相邻的 `MsgCsLobbyTriggerEvent` 都有 `MsgScLobbyTriggerEvent` 回包。
- `applog.txt` 两处 `WRN Handler LobbyHandler.HandleLobbyFinishEvent was called for MsgCsLobbyFinishEvent but is not implemented`，
  无异常堆栈；`error` 事件全轨迹 0。
- **全轨迹（6505 行，12-11 19:43:59 ~ 12-12 14:29:19）按 `(conn,seq)` 配对，有 in 无 out 共 10 种 / 108 次**：
  `MsgCsSupportChip` 32、`MsgCsGetGuildSupplyList` 16、`MsgCsNrtPvpInfo` 16、
  `MsgCsStageRecord` 14（type=61，已修）、`MsgCsPlan` 11、`MsgCsGuildApplyList` 11、
  `MsgCsGetGuildBattleMissionInfo` 10、`MsgCsClientDataUpload` 4、
  **`MsgCsLobbyFinishEvent` 2（本次）**、`MsgCsLoveVow` 1、`MsgCsGetGuildScoreRank` 1。
- `unimpl` 事件仅 2 种：`MsgCsLobbyFinishEvent`(2)、`MsgCsLoveVow`(1)。
- 静态扫描 `switch (request.Type)`：`Handlers/ActivityHandler.cs:11` **无 default**（4 case），
  `Handlers/StageHandler.cs:15` 已有 default（19 case，ISSUE-0006 补的）。

## 三类漏回包与统一落点

| 类 | 位置 | 现状 |
|---|---|---|
| 未实现 handler | `NTRSimulator.Common.Proto/tcp/GF2DeobfuscatedTcp.cs` 生成基类抛 `NotImplementedException`；`NTRSimulator.Common/Packets/PacketDispatcher.cs:61,72` 捕获 | 只记 `RpcTrace.Unimplemented` + WRN，**不回包** |
| switch 无 default | `Handlers/ActivityHandler.cs:11` | 未知 type 走完不 Send |
| 分发层其它路径 | `PacketDispatcher.cs:29` 未解析包 drop、`:37` 无 handler drop、`:83` 其它异常只记 `RpcTrace.Failure` | 均不回包；handler 正常返回但自己没 Send 也无保护 |

可用基础设施：`PacketHandlerRegistry.HandlerEntry` 带 `ReplyMsgId`（`PacketHandlerAttribute.RespMsgId`，默认 `MsgNone`）；
`MsgId` 枚举中 `MsgCsLobbyFinishEvent` / `MsgScLobbyFinishEvent` 成对相邻；`MsgIdResolver` 可做 raw id / MsgId 转换；
`Connection.Send` 系列负责实际发送（`sendSequence` 在 `Connection.cs:63` 由 `mainMessage.SequenceId` 赋值）。

## 边界（重要）

- **无条件回包 ≠ 伪造回包**：PROTOCOL.md §5 要求「所有 `CS_*` 必须无条件回包，巨型 switch 必须有 default」；
  补的是**对应 SC 类型的空消息**，不填业务数据、不假装成功、不改状态。
  PROTOCOL.md:120 禁止的是「为让界面看起来对而伪造业务回包」（例如无条件发解锁包导致动画重复播放），两者不冲突。
- `RpcTrace` 的 `unimpl` / `error` 记录必须保留，兜底不能把诊断信息吞掉；兜底本身建议在 trace 里可辨认（例如新增 `evt=fallback`）。
- 不为通过验收而把 `ActiveIds` 塞满、不改 ISSUE-0008 的活动开放集合、不动 ISSUE-0010 的配置设计。

## 验收标准

- [ ] 全轨迹「有 in 无 out 的 `CS_*`」归零（采集员用 `rpc-trace.jsonl` 按 `(conn,seq)` 配对复核）
- [ ] 点活动层角色列表（或任何未实现入口）后：不卡死、其它按钮仍可点、页面不再停在等待态
- [ ] `applog.txt` 仍如实记录未实现 / 异常，`unimpl`/`error` 诊断不丢失；新增兜底可辨认
- [ ] 现有 13 个默认活动、`CS_StageRecord` 全 type 回包、登录/整备室/休息室链路不回退
- [ ] `dotnet build NTRSimulator.sln -c Release` 0 error；`error` 事件不新增
- [ ] 顺手给 `ActivityHandler.HandlePlanActivity` 补 `default`（ISSUE-0008 Kickoff 已列为候选点），
      但**不要**写成 0009 的根因

## Kickoff 提示词（可直接贴给编码 AI）

> 仓库 `https://github.com/nullptr0xf/NTRSimulator`（.NET 8 + PostgreSQL 游戏私服）。
> 先读 `AGENTS.md`、`docs/ai-handoff/README.md`、`PROTOCOL.md`、`STATUS.md`、`DOMAIN-NOTES.md`，
> 再做 `docs/ai-handoff/issues/ISSUE-0009-activity-layer-hang-unified-reply.md`，
> 并读它引用的 `evidence/2026-12-12-1429/summary.md`（含全量漏回包盘点表）。
>
> 基线：从 `ai/issue-0004-dorm-counters` 切，别从 main 切。
>
> 背景（采集员 14:23–14:29 真机实测 + 全轨迹盘点，不要重复验证）：
> 1. 用户点活动层角色列表后「没反应、不能点其他按钮、页面还能转动移动」。`SC_Sync` 正常往返，
>    不是掉线也不是客户端崩溃，是 UI 在等一个永远不来的回包。
> 2. 直接触发者：`MsgCsLobbyFinishEvent`（raw 29008，`eventId` 2000008/2000009）两条只有 `in` + `evt=unimpl`、
>    无 `out`；相邻的 `MsgCsLobbyTriggerEvent` 都有回包。`applog.txt` 有两条
>    `Handler LobbyHandler.HandleLobbyFinishEvent ... but is not implemented` WRN，无异常堆栈，error 事件 0。
> 3. 这不是孤例：全轨迹 6505 行按 `(conn,seq)` 配对，有 in 无 out 共 10 种 / 108 次（完整表见证据 summary），
>    `unimpl` 2 种，`switch(request.Type)` 无 default 的还有 `ActivityHandler.cs:11`。
>    ISSUE-0006 已经因为 `CS_StageRecord type=61` 给 `StageHandler` 补过 default，属于同类问题的第二次复发。
>
> 你要做的（**核心是在分发层统一兜底，不要逐个 handler 打补丁**）：
> - 落点 `NTRSimulator.Common/Packets/PacketDispatcher.cs`：保证每个已解析、已匹配的 `CS_*` 请求
>   处理结束后至少有一个配对 `SC_*` 回包。覆盖四类路径：
>   `NotImplementedException`（:61/:72）、其它异常（:83）、无 handler（:37）、未解析包（:29），
>   以及 handler 正常返回但自己没有 `Send` 的情况。
> - 回包用**对应 SC 类型的空消息**：`PacketHandlerRegistry.HandlerEntry.ReplyMsgId` 来自
>   `PacketHandlerAttribute.RespMsgId`（默认 `MsgNone`，需确认映射来源；`MsgId` 枚举里 CS/SC 成对相邻，
>   `MsgIdResolver.TryGetRawMsgId` 可反查）。严禁填业务数据、严禁 `ActiveIds` 之类状态被改。
> - 保留 `RpcTrace.Unimplemented` / `Failure` 记录与 `applog` 的 WRN/ERR；兜底本身建议在 trace 中可辨认。
> - 顺手给 `Handlers/ActivityHandler.cs:11` 的 switch 补 `default` 无条件回包；`StageHandler` 已有 default，别重复改。
> - 在 Resolution 里写清：兜底覆盖了哪些路径、CS→SC 映射怎么来的、哪些情况仍可能漏回包（如 `ReplyMsgId=MsgNone` 且无可用映射）。
>
> 边界：
> - PROTOCOL.md §5 要求所有 `CS_*` 无条件回包；PROTOCOL.md:120 禁止的是「为让界面看起来对而伪造业务回包」，
>   补空回包不违反它。别把兜底写成「返回假数据成功」。
> - 不改 ISSUE-0008 的活动开放集合、不动 ISSUE-0010 的配置设计、不动 ISSUE-0006 战勋/成就与 0007 皮肤落库。
> - 不提交 `tcp/`、`bin/`、`obj/`、`Resources/Tables/*.bytes` 与原始日志。
>
> 验收：`dotnet build NTRSimulator.sln -c Release` 0 error；push `ai/issue-0009-unified-reply`；
> 回填本 issue 的 `## Resolution` 与 `STATUS.md`；不要合并 main。运行时验证由采集员做。

## 采集员部署验收（2026-12-12 15:00）

**编码员已交付**：`fork/ai/issue-0009-unified-reply @ c71c856`（`a6fb7c8` 代码 + `c71c856` 文档），
基于 `a067efe`，与采集分支 `920d236` 运行源码一致；9 文件 +207/-27。详见 `evidence/2026-12-12-1500/meta.txt`。

范围是**统一框架 + 精确注册**，不是「所有 `CS_*` 必有回包」：
- `PacketDispatcher` 注入 `IEnumerable<PacketFallbackReply>`，合并两个 `NotImplementedException` catch，
  仅在「已解析、已注册、handler 方法声明类型是生成抽象基类」时 `TrySendFallback`；
  发送前校验 `declaredResponseId` 与 `MsgIdResolver.TryGetRawMsgId`，并保留 `unimpl` 诊断。
- `Connection.SendFallbackReply(seq, msg)` 使回包沿用请求序号。
- `GameServerExtensions` 当前**只注册一条**：`MsgCsLobbyFinishEvent → MsgScLobbyFinishEvent`，
  回原 `EventId`，不发奖励、不写进度/存档。
- `ActivityHandler` 的 switch 补了 default：`SC_PlanActivity { Type = request.Type }`（空集合），
  已知类型不变。未涉及 0008 / 0010 的开放或展示规则。
- 已实现的 override、其它异常、未知包、未注册消息仍是原行为。编码员指出旧统计
  10 类/108 次与逐项 11 类/118 次矛盾且含已修请求，**不以历史总数归零作验收标准**。

**Windows 侧已验（全绿）**
- `dotnet build NTRSimulator.sln -c Release`：exit 0，0 error / 77 warning（与基线一致）。
  干净 worktree 会 393 error，原因是 gitignore 的 44MB 协议生成产物缺失，属环境 gotcha 非代码缺陷。
- `dotnet run --project scripts/tests/ActivityReplyCheck -c Release`：`4 loopback reply checks passed.`
  （两次 EventId/序号回显、未知 type 空列表、type=5 仍是 `[50063,500261,50064]`、无额外回包）。
- 同一次构建的两个 DLL 一起换上：Common `d39a5369…`、GameServer `8efeee0f…`；
  旧 DLL 备份 `app/backup-2026-12-12-1450/`，旧日志备份 `applog-pre-issue0009.txt`。
- 14:58:22 服务端 pid 18068 启动，443/80/7001/55432 全监听，启动日志 0 FTL/0 error，
  活动档期 13 个；客户端尚未重登，`rpc-trace.jsonl` 仍为部署前基线 6505 行 / 14:29:19。

**待用户实测（唯一卡点）**：重登 → 点活动层角色列表 → 报「其它按钮能否继续点 + 大概几点」。
采集员随后按编码员 Windows 验收第 3 条比对同 `(conn,seq)` 的
`MsgCsLobbyFinishEvent` / `MsgScLobbyFinishEvent`：EventId 相同且只有一次回复；
仍存在对应 `unimpl` 诊断属预期。另进一个原本可用的活动确认无回退。

## Resolution（编码员填）

- 根因：
- 改动文件：
- 我能证明的：
- 需要实测验证的：
