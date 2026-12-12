---
id: ISSUE-0008
title: 主界面「火花之罪」活动入口点击无反应（客户端零 RPC，活动开放态未下发）
status: open
severity: major
area: activity
created: 2026-12-12
updated: 2026-12-12
evidence: evidence/2026-12-12-1338, evidence/2026-12-12-1419
branch:
---

## 现象

1. 主界面左侧活动推荐位有三个条目（13:34:32 与 14:15 截图为同一张图）：新手考核、`重启艾莫号 D12579`、
   `忒弥斯棋局 D12877`；后两个带橙色感叹号。用户把点不动的入口称作「火花之罪」，配置表中对应
   文本 id `12774` / 活动 `61801` / 推荐位 `2201`（第 12 期），详见下方逆向表。
2. 点「火花之罪」后没有任何反应，不进入活动页面，也没有报错提示。
3. 点后界面仍可正常操作（不是 ISSUE-0006 那种彻底卡死）。

## 复现步骤

1. 登录 → 主界面 → 活动推荐位
2. 点「火花之罪」条目
3. 观察：无跳转、无提示

## 预期

- 点击后进入「火花之罪」活动页面（或至少给出「活动未开放」一类明确反馈）。
- 若该活动在服务端被判定为开放，客户端应发出对应 `CS_*` 请求且服务端无条件回包。

## 已确认的证据

采集于 2026-12-12 13:33–13:35，截图时间 13:34:32，证据原件 `evidence/2026-12-12-1338/`（`summary.md` / `rpc.txt` / `server-tail.txt` / `requests.txt`）。

- **点击前后服务端零游戏 RPC**（关键，决定本 issue 的分类）。13:33:00–13:35:59 窗口只有 5 条 `in`：

```
12-12 13:33:20.102 in MsgCsSync { }
12-12 13:33:43.373 in MsgCsGunWeaponModGetContinuouslyPolarization { }  <- 整备室，与活动无关
12-12 13:33:50.107 in MsgCsSync { }
12-12 13:34:20.117 in MsgCsSync { }
12-12 13:34:50.127 in MsgCsSync { }
```

- `applog.txt` 同窗口只有 HTTP 健康类请求（`POST /index`、`GET /flexible_config`），13:34:54 客户端断开；
  期间 `SC_Sync` 每 30 秒正常往返。
- 诊断脚本产物：handler 异常 0、未实现 RPC 0、`error` 事件 0、`unimpl.txt` 为空。
- 配置表逆向结论（详见 `summary.md`）：

| 项 | 值 |
|---|---|
| 「火花之罪」本地化文本 id | 12774（`LangPackageTableCnData`） |
| 活动条目 | `ActivityListData` `id=61801`，`f2=9`，`f3.msg.f1=12774`，档期 1751925600–1756673999，`Icon_Activity_Alva` |
| 官方档期 | `activity_catalog.csv:275` = `61801,9,2025-07-08 06:00,2025-09-01 04:59`（已过期） |
| 推荐位入口 | `ActivityEntranceData` `id=2201`，`f3=50052`，`f4=500156`，`f5/f6.msg.f1=12774`，`Img_RecentActivitie_Alva`，`f11=12` |
| 入口类 id | 50052 / 500156 / 50063 / 50064 / 500261 均不在 `ActivityListData`（602 行）中 |

- 服务端 13:13:25.436 下发的 `SC_PlanActivity`：`type=6` 的 `activeIds`/`activityPlan` 是
  `DefaultActivityIds` 的 13 个 id（63409, 69992, 60015, 63301, 63410, 63402, 60003, 63401, 69999, 69997, 63408, 69993, 69995），
  **不含 61801**；`type=5` 硬编码 `[50063, 500261, 50064]`，**不含 50052 / 500156**；`type=4` 空、`type=13` = [51079]。
- `activity.json` 当前 `{"mode":"always","anchor":"","rollingDays":21,"ids":[]}`，`ids` 为空 → 走 `DefaultActivityIds`。
- `SC_ActivityBackInfo` 是硬编码的一组值（`IAPDLJKLLNM=1`、`openTime=1779500060`、`version=2`），与本入口无明显对应。

## 对照组实测（14:14，用户已配合完成）

证据原件 `evidence/2026-12-12-1419/`（诊断脚本全量产物 + 填好的 `summary.md`，含完整配置表逆向表）。

- 用户反馈「可以进入，但活动列表变成 新手考核 / 重启艾莫号 D12579 / 忒弥斯棋局 D12877，火花之罪呢」。
  14:14:18~14:14:24 重登后，`CS_PlanActivity` type=4/5/6/13 **全部有回包**，与 13:13 那次登录逐条一致：
  type=6 仍是 13 个 `DefaultActivityIds`，type=5 仍是 `[50063, 500261, 50064]`，type=13 仍是 `[51079]/[51080]`。
  服务端进程 13:13:08 起未重启，`activity.json`（12-11 19:11）与 `activity_catalog.csv`（12-11 19:07）未改，
  → **不是服务端换档期**。
- 14:14:25.109 `CS_GetSimCafeWarmUpInfo {themeId:3601}`、14:14:25.112 `CS_ThemeMiniGameInfo {themeId:3601, FNEFKKLJMDN:21005}`
  以及 14:14:34 的重复请求，证明能进入的是 `ActivityEntranceData` `3601`。
- 新增逆向（本轮）：

| 项 | 值 |
|---|---|
| 3601 | `f3=50064`、`f4=500261`、`f5/f6.msg.f1=10684`（「忒弥斯棋局」）、`Img_RecentActivitie_Welrod`、**`f11=23`** |
| 63401 | `ActivityListData` 中 `f3.msg.f1=10684` 的活动，**在 13 个默认下发 id 里**，`Icon_Activity_Welrod` |
| type=5 集合 | 50064/500261 正是 3601 的 f3/f4；50063 是 3501 的 f3（f11=20）→ 整体指向**第 23 期** |
| 2201 | 火花之罪推荐位，**`f11=12`**（第 12 期，往期），`f3=50052`、**`f4=500156`** |
| `f11` 语义 | `ActivityEntranceData` 52 行中 `f11` 从 1 到 23，是「第几期」；500xx 的 f3/f4 与期数绑定 |
| 「新手考核」/「重启艾莫号」 | 文本 id 100391 / 100367，不在 `ActivityListData` 的 f3 标题字段，属客户端其它 UI/表 |

- **主线假设收敛（仍待编码员确认）**：`ActivityEntranceData` 按 `f11` 期数渲染推荐位，服务端 `type=5`
  只下发当前期（第 23 期）的 500xx 集合；往期第 12 期（2201 / 50052 / 500156 / 活动 61801）不在
  `type=5` 也不在 `type=6` 集合里，所以既点不动、也不会出现在当前活动列表。用户看到的「变成这个」
  与「火花之罪消失」是同一件事，不是服务端动态轮换。
- **笔误更正**：13:38 把 2201 的 `f4` 误记为 `500142`（实为 2101 的 f4），本 issue 与 STATUS /
  SESSION-BRIEF 已统一更正为 `500156`；Kickoff 提示词同步更正，避免误导编码员。

## 已排除（不要再查）

- **不是漏回包 / 无 default 导致 UI 卡死**：客户端压根没发 `CS_*`，与 ISSUE-0006 的 `CS_StageRecord type=61` 机制不同。
- **不是掉线**：`SC_Sync` 正常往返，TCP 连接直到 13:34:54 用户主动结束才断开。
- **不是 handler 异常 / 未实现 / 回包字段错**：诊断产物三项均为 0。
- **不是档期服务读表失败**：日志无 `Activity {Id} is not present in ActivityListData` 警告，13 个已下发 id 都能取到档期。
- **不是 `activity.json` 配置错误**：`mode=always` 按设计把 `ids`（此处为空→默认集）的活动拉到 2099，逻辑正常，问题在集合内容。

## 线索（代码位置 / 逆向结论）

- `Handlers/ActivityHandler.cs:9` `HandlePlanActivity`：`switch (request.Type)` 只有 case 4/5/6/13，**无 default**。
  case 6 调 `BuildPlanActivity()`，从 `Services/ActivityScheduleService.cs` 的 `Build()` 生成 `ActivityPlan`，
  `IsOpen(window, now)` 决定进 `ActiveIds` 还是 `NextIds`。
- `Services/ActivityScheduleService.cs:44` `DefaultActivityIds`（13 个）；`LoadRows()` 从 `ActivityListData` 缓存档期；
  `always` 分支把 `closeTime` 设为 `Permanent=4102415999`、`openTime = min(表档期, now)`。
- `app/activity_catalog.csv` 是官方档期目录（含 61801 那一行），`activity.json` 的 `ids` 可指向其中任意活动 ID，
  改完保存即生效、不用重启（见 `_readme` 与 `Services/ActivityScheduleWarmup.cs`）。
- `ActivityEntranceData` 的 `f3`/`f4` 是入口/章节类 id（500xx），与 `ActivityListData` 的活动 id（6xxxx）是两套编号；
  `SC_PlanActivity` type=5 下发的正是 500xx 集合。
- `PROTOCOL.md` §5：所有 `CS_*` 必须无条件回包，巨型 switch 必须有 default。编码员在 ISSUE-0006 的 Resolution 里
  已把 `ActivityHandler.HandlePlanActivity` 列为「无 default」的候选漏回包点之一，本 issue 顺手补齐。

## 验收标准

- [ ] 点「火花之罪」能进入活动页面，或出现明确的「未开放」提示（不再静默无反应）
- [ ] 点击后 `rpc-trace.jsonl` 出现对应的 `CS_*` 请求，且每个请求都有 `SC_*` 回包
- [ ] `SC_PlanActivity` 的 `ActiveIds` / `activeIds` 里能查到该入口对应的 id（61801 或 50052/500156，以编码员确认的映射为准）
- [ ] `HandlePlanActivity` 的未知 `type` 也有无条件回包，日志不再出现「收到 `MsgCsPlanActivity` 却无 `MsgScPlanActivity`」
- [ ] 现有 13 个默认活动仍正常显示，不因新增下发集合而回退
- [ ] `dotnet build NTRSimulator.sln -c Release` 0 error；日志 `error` / `unimpl` 不新增

## 给采集员的请求（需用户配合的对照动作）

1. **（14:14 已部分完成）** 同一次登录里分别点「新手考核」和「循迹追演」，报「能不能进 + 大概几点」。
   用户已反馈「可以进入」，轨迹证据显示 14:14:25 进入 `themeId=3601`（第 23 期）；
   「循迹追演」仍未单独验证，若需要完整对照再补一次。
2. 如果改完仍点不动，彻底结束客户端进程后重登再试一次，并给截图。
3. 需用户明确：是否要求把「火花之罪」这一期（第 12 期 / 2201 / 50052 / 500156 / 61801）显式加进
   `activity.json` 的 `ids` 或 `type=5` 集合。默认按「只开放当前期」处理，不主动把往期塞进 `ActiveIds`。

## Kickoff 提示词（可直接贴给编码 AI）

> 仓库 `https://github.com/nullptr0xf/NTRSimulator`（.NET 8 + PostgreSQL 游戏私服）。
> 先读 `AGENTS.md`、`docs/ai-handoff/README.md`、`PROTOCOL.md`、`STATUS.md`、`DOMAIN-NOTES.md`，
> 再做 `docs/ai-handoff/issues/ISSUE-0008-activity-entrance-no-response.md`，
> 并读它引用的 `evidence/2026-12-12-1338/summary.md`（含完整配置表逆向表）。
>
> 基线：从 `ai/issue-0004-dorm-counters`（`ef742b2`）切，别从 main 切。此分支含已部署的
> `CS_StageRecord` default 兜底、ISSUE-0007 证据文档，以及本 issue 与 `evidence/2026-12-12-1419/` 对照组取证。
>
> 背景（采集员 13:33–13:35 真机实测确认，不要重复验证）：
> 1. 用户点主界面活动推荐位的「火花之罪」后**客户端没有发任何 `CS_*`**；窗口内只有 `CS_Sync`
>    和一条整备室请求，`SC_Sync` 正常往返，handler 异常 0 / 未实现 0 / `error` 0。
>    所以这**不是** ISSUE-0006 那种「漏回包导致 UI 卡死」，别套用加 default 就完事的思路。
> 2. 已逆推出具体 id：本地化文本「火花之罪」= 12774；`ActivityListData` 活动条目 `id=61801`（`f2=9`，
>    档期 2025-07-08~2025-09-01，已过期，`Icon_Activity_Alva`）；`activity_catalog.csv:275` 有这一行；
>    `ActivityEntranceData` 推荐位 `id=2201`（`f3=50052`、`f4=500156`、`f5/f6.msg.f1=12774`、
>    `Img_RecentActivitie_Alva`）。50052/500156/50063/50064/500261 都不在 `ActivityListData` 里，是入口/章节类 id。
> 3. 服务端 `SC_PlanActivity` `type=6` 下发 13 个 `DefaultActivityIds`（不含 61801）；
>    `type=5` 硬编码 `[50063, 500261, 50064]`（不含 50052/500156）；`activity.json` 是
>    `mode=always`、`ids=[]`，所以走默认集。
>
> 主线假设（**待你确认，不要当成已证事实**）：`ActivityEntranceData` 让客户端渲染出 2201 这个推荐位，
> 但服务端下发的开放集合里没有对应 id，客户端点击时判定「未开放」→ 静默返回、不发 RPC。
>
> 你要做的：
> - 用 `scripts/pbdump.py` 读 `ActivityEntranceData` / `ActivityListData` / `ActivityListByUnLockIDData` /
>   `ActivityLimitEntranceData`，确认「入口 id 2201 / f3=50052 / f4=500156 → 活动 61801 → `SC_PlanActivity` type 5/6 的
>   activeIds」这条映射链，把结论写进 Resolution。别猜字段语义，拿表之间的 id 交集说话。
> - 按确认后的映射，让该入口对应的活动/章节 id 进入下发集合。优先用 `activity.json` 的 `ids`（配置驱动、不用重启、
>   不用改默认集），如需改 `DefaultActivityIds` 或 `HandlePlanActivity` 的 type=5 硬编码，请在 Resolution 说明原因。
>   注意 61801 官方档期已过期，`mode=always` 会把它拉到 2099；若改 `live` 模式它仍然不开，别混用。
> - 给 `HandlePlanActivity` 的 switch 补 `default` 无条件回包（编码员在 ISSUE-0006 Resolution 已把它列为
>   「无 default」候选点）。这是防御性改动，不是本现象的根因，别在 Resolution 里把它写成根因。
> - 如果确认需要新的活动数据 handler 才能进页面，请在 issue 里列清缺哪些 `CS_*`、回包结构从哪张表取；
>   能确认的写「已证明」，只能推断的写 `needs-evidence`。
>
> 边界（重要）：
> - 不为了「看起来能进」而伪造回包或无条件把所有活动塞进 `ActiveIds`（本项目已因此踩过坑）。
> - 不动 ISSUE-0006 的战勋/成就代码、不动 ISSUE-0007 的皮肤落库、不动休息室（ISSUE-0004）。
> - 不提交 `tcp/`、`bin/`、`obj/`、`Resources/Tables/*.bytes` 与原始日志。
> - 客户端本地资源包是否缺失，服务端日志无法证明；别在 Resolution 里下这个结论。
>
> 验收：`dotnet build NTRSimulator.sln -c Release` 0 error；push `ai/issue-0008-activity-entrance`；
> 回填本 issue 的 `## Resolution` 与 `STATUS.md`；不要合并 main。运行时验证由采集员做。

## Resolution（编码员填）

- 根因：
- 改动文件：
- 我能证明的：
- 需要实测验证的：
