# 2026-12-12-1338 火花之罪点击无反应

> **勘误（14:20 追加，原件内容保留不改）**：本文件中 `ActivityEntranceData` `2201` 的 `f4` 记为 `500142` 是笔误，
> 实际为 **`500156`**（`500142` 是 `2101` 的 f4）。下文出现 `500142` 处均应按 `500156` 理解。
> 另外本文件「用户描述」按当时口述记作「火花之罪」；13:34:32 截图与 14:15 截图为同一张图，
> 实际显示三个条目：新手考核 / `重启艾莫号 D12579` / `忒弥斯棋局 D12877`。
> 以 `evidence/2026-12-12-1419/summary.md` 的逆向表与 ISSUE-0008「对照组实测」章节为准。

## 用户描述

主界面活动推荐位里点「火花之罪」（红框条目，带橙色感叹号，下方小字 `D12579 09:01:…`）后没反应，没有进入活动页面。
截图 `Clipboard_Screenshot.png` 已由用户提供（13:34:32）。

## 我看到的

**核心事实：点击前后服务端没有收到任何游戏 RPC。**

精确核对 `app/rpc-trace.jsonl` 的 13:33:00–13:35:59 窗口（截图时间 13:34:32）：

```
12-12 13:33:20.102 in  MsgCsSync { }
12-12 13:33:43.373 in  MsgCsGunWeaponModGetContinuouslyPolarization { }   <- 整备室相关，与活动无关
12-12 13:33:50.107 in  MsgCsSync { }
12-12 13:34:20.117 in  MsgCsSync { }
12-12 13:34:50.127 in  MsgCsSync { }
```

窗口内共 10 行、5 条 `in`，非 Sync 的只有一条整备室请求。
`applog.txt`（UTF-16LE）同窗口只有 HTTP 健康类请求：

```
[13:34:19 INF] HTTP POST /index responded 200
[13:34:54 INF] HTTP GET /flexible_config responded 200 in 3.1875 ms
[13:34:54 INF] 127.0.0.1:53457 disconnected
```

13:34:54 客户端断开（用户按惯例彻底结束客户端）。同期 `SC_Sync` 每 30 秒正常往返 → 不是掉线，不是服务端异常。
`collect-diag.ps1` 产物：handler 异常 0、未实现 RPC 0（见 `unimpl.txt`）、`error` 事件 0。

## 判断

**这不是「未实现 / 回包字段不对 / 漏回包」中的任何一种**——那三种都要求客户端先发出 `CS_*`。
本次是 **客户端点击后根本没有发请求**，属于「服务端下发的活动开放态 / 入口配置缺项」或「客户端本地资源/条件判定失败」两类之一，
服务端日志无法进一步区分。与 ISSUE-0006（发了 `CS_StageRecord` 却零回包导致 UI 卡死）机制不同，别套用那次的修法。

## 配置表逆向（本轮新增，可直接给编码员用）

用 `scripts/pbdump.py` + `LangPackageTableCnData.bytes` 二进制反查中文名对应的本地化 id，再回查活动表：

| 项 | 值 | 来源 |
|---|---|---|
| 「火花之罪」标题文本 id | **12774** | `LangPackageTableCnData` 行 `\n\x11\x08\xe6c\x12\x0c火花之罪` |
| 活动条目 | `id=61801`, `f2=9`（大版本活动）, `f3.msg.f1=12774`, `f4=1751925600`, `f5=1756673999`, `f6='Icon_Activity_Alva'`, `f12=2099` | `ActivityListData.bytes` |
| 官方档期 | `61801,9,2025-07-08 06:00,2025-09-01 04:59`（已过期） | `app/activity_catalog.csv:275` |
| 推荐位入口 | `id=2201`, `f2=2201101`, `f3=50052`, `f4=500142`, `f5/f6.msg.f1=12774`, `f8='Img_RecentActivitieItem_Pic_Alva'`, `f9='Img_RecentActivitie_Alva'`, `f11=12` | `ActivityEntranceData.bytes` |
| 50052 / 500142 / 50063 / 50064 / 500261 | **均不在** `ActivityListData`（602 行）里，属入口/章节类 id | pbdump `--id` 查询 |

服务端实际下发（`SC_PlanActivity`，13:13:25.436，seq 84）：

- `type=6`：`activeIds` = 63409, 69992, 60015, 63301, 63410, 63402, 60003, 63401, 69999, 69997, 63408, 69993, 69995（13 个），
  `activityPlan` 同 13 个，`closeTime` 全为 4102415999（2099）。**不含 61801**。
- `type=5`：`activeIds` = [50063, 500261, 50064]（硬编码于 `ActivityHandler.cs:24`）。**不含 50052 / 500142**。
- `type=4` 空、`type=13` = [51079]。
- `app/activity.json` = `{"mode":"always","anchor":"","rollingDays":21,"ids":[]}` → 走 `DefaultActivityIds`（`ActivityScheduleService.cs:44`），
  即上面 13 个；`always` 会把它们的 `closeTime` 拉到 2099、openTime 取 `min(表档期, now)`。

`SC_ActivityBackInfo`（`ActivityBackHandler.cs`）回的是硬编码 `IAPDLJKLLNM=1 / openTime=1779500060 / version=2 / ANGHCINLCJO={}`，与本入口无明显对应。

## 已排除 / 不能证明的

- 已排除：掉线、服务端异常、handler 未实现、漏回包、档期服务读表失败（日志无 `Activity {Id} is not present` 警告，13 个 id 都能从表里取到）。
- **不能证明**：客户端点击时具体查了哪个字段、是否因本地资源包缺失而静默返回；也没有「点其它两个入口（新手考核 / 循迹追演）能进」的对照证据。
  这两点需要用户补一次对照操作，或由编码员从客户端表关系推断后再让采集员实测。

## 结论 / 待办

→ 新建 `ISSUE-0008`（证据已足够定位到具体 id，状态 `open`），Kickoff 提示词写在 issue 里。
给编码员的主线假设（标注为待确认）：
`ActivityEntranceData` 让客户端渲染出 2201 这个推荐位，但服务端 `SC_PlanActivity` 的 type=5/type=6 下发集合里
既没有 61801 也没有 50052/500142，客户端点击时判定「未开放」→ 不发 RPC、静默返回。

补充风险（编码员在 ISSUE-0006 Resolution 已列出）：`ActivityHandler.HandlePlanActivity` 的 switch **没有 default**，
一旦后续客户端发出未知 `type` 的 `CS_PlanActivity`，会重演「零回包 → UI 卡死」。本 issue 里应顺手补上兜底。
