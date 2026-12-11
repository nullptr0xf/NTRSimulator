---
id: ISSUE-0006
title: 战勋记录页全 0，且退出该页后主界面点不动（CS_StageRecord type=61 漏回包）
status: in-progress
severity: blocker
area: battle
created: 2026-12-12
updated: 2026-12-12
evidence: evidence/2026-12-12-0036
branch: ai/issue-0004-dorm-counters   # 采集员已把「兜底回包」直接修在线上验证版本里
---

## 现象

1. 打开「战勋记录」页（成就体系入口），7 个分组全部 0 进度：
   集大成者 0/26、疆场羁绊 0/161、流亡战纪 0/509、战术规划 0/56、
   万象精通 0/340、特别丰碑 0/18、后勤日志 0/266。
2. 从该页退回主页后**整个界面点不动**；但服务端仍每 30 秒正常回 `SC_Sync`，不是掉线。

## 复现步骤

1. 登录 → 主界面 → 打开「战勋记录」
2. 依次切换 7 个分组（客户端会发 `CS_StageRecord` type=12/11/14/36/13/21/59…）
3. 点返回 → 主界面无法点击

## 预期

- 战勋分组显示真实进度（按玩家首通记录 / 计数推导），不是 0/N。
- 任何分组切换都不应让界面卡死。

## 已确认的证据

采集时间 00:33:45～00:33:54（`evidence/2026-12-12-0036/notes.md`）。

- `CS_StageRecord` 共 **23 次请求 / 22 次回包**，唯一漏回的是：

```
[00:33:47] MsgCsStageRecord: { "type": 61 }
            -> 之后没有任何 Sending ... MsgScStageRecord
```

- 漏包时间 00:33:47，用户报「界面点不动」的时间 00:34，时间吻合。
- `StageHandler.HandleStageRecord` 的 `switch (request.Type)` 只实现
  `11,12,13,14,20,21,22,26,31,32,33,36,41,50,52,54,59,63,64`，**无 61、无 default** → 请求落空、零字节回包。
- 客户端对 `MsgCs*` 是 sequenced 请求、同步等回包：不回包 → 该 UI 微任务永不完成 → 界面卡在忙碌态。
- 同一批回包里，多数类型回空 map（见 notes 的表），所以分组进度被算成 0。

## 已排除（不要再查）

- **不是掉线**：卡死期间服务端仍回 `SC_Sync`，TCP 连接正常。
- **不是成就「领取态」**：`SC_CountSection` 的 Achievement 段 `Rewards` 从 `false` 改 `true` 后，
  休息室仍锁、战勋页仍全 0（详见 ISSUE-0004 00:36 段）。
- **不是客户端缓存**：重登后现象一致。

## 线索（代码位置 / 逆向结论）

- `NTRSimulator.GameServer/Handlers/StageHandler.cs`（9529 行）：`HandleStageRecord`，巨型 `switch`，
  各 case 内是硬编码样本记录（如 type 11 有 10104~10108、type 14 有几千字节）。
- `CS_StageRecord` 只有 `type` 一个字段；`SC_StageRecord` = `{ Record, Records: map<uint32, StageRecord> }`。
- `StageRecord` 字段：`StageId / FirstPassTime / CompleteChallenges / HKEGGELDDEP / MCDNPPCAFOK / NOAHEPNBHPG / BEGDAIAHIBG / CKEMELBKBNE`（后几个未逆向）。
- **分组的表已经找到（采集员实测）**：`AchievementChallengeTagData.bytes` 恰好 **7 行**，与界面 7 个分组一一对应
  （图标名 `Icon_Achievement_Challenge01..07`）；而 `AchievementChallengeData.bytes` 有 **1381 行**，
  界面 7 个分母之和 26+161+509+56+340+18+266 = **1376**，差 5 行（疑似已下线的一个 tag，需编码员确认）。
  结论：战勋分组的 `type` 大概率就是 `AchievementChallengeTagData` 的 tag id，
  `SC_StageRecord.Records` 的键应来自 `AchievementChallengeData` 里该 tag 下的行 id。
- 已试但**不成立**的对应关系：`AchievementDetailData`（1958 行）按 f2 分组是 1367/345/189/71…，
  与界面分母不符；`AchievementTagData` 只有 5 行（战斗/其他/强化/玩家/武器），不是界面那 7 个分组。
- 玩家已有数据来源：`Guns`（角色）、`Items`、以及我方尚未建表的 `stage_record`（首通记录没有落库）。

## 验收标准

- [ ] 打开战勋记录 → 切换分组 → 返回主页，主界面可正常点击（不卡死）
- [ ] 日志中不存在「收到 `MsgCs*` 却无任何 `MsgSc*` 回包」的 case
- [ ] 日志不再出现 `[StageRecord] unhandled type=N`
- [ ] 至少「集大成者」分组进度不再是 0/26（真实数据推导或明确的初始态）

## 采集员已经做的临时修复

`HandleStageRecord` 末尾加 `default` 兜底（见下），已编译部署、随 `ai/issue-0004-dorm-counters`（`d8cbcbf`）推送。
它只解决「卡死」，不解决「全 0」。编码员接单时请保留该分支，并在其上补齐真实数据。

```csharp
default:
{
    Console.WriteLine($"[StageRecord] unhandled type={request.Type} -> empty reply");
    connection.Send(0, new SC_StageRecord { Record = null, Records = { } });
    break;
}
```

## Kickoff 提示词（可直接贴给编码 AI）

> 仓库 `https://github.com/nullptr0xf/NTRSimulator`（.NET 8 + PostgreSQL 私服）。
> 先读 `AGENTS.md`、`docs/ai-handoff/README.md`、`PROTOCOL.md`、`STATUS.md`、`DOMAIN-NOTES.md`，
> 然后做 `docs/ai-handoff/issues/ISSUE-0006-stage-record-no-reply.md`。
>
> 背景（已由采集员实测确认，不要重复验证）：
> 1. 客户端切战勋记录分组会发 `CS_StageRecord{type=N}`，是按 sequenced 请求同步等回包的；
>    `StageHandler.HandleStageRecord` 的 switch 缺 type 61 且无 default，导致 00:33:47 那次请求零回包，
>    客户端界面从此卡在忙碌态（退到主页也点不动）。这是用户看到的「卡死」。
> 2. 卡死已由采集员临时修好（加 default 回空包 + 打 `[StageRecord] unhandled type=N`），
>    改动在分支 `ai/issue-0004-dorm-counters` 的 `d8cbcbf`，请**基于该分支**继续（不要从 main 切，
>    否则会丢掉休息室计数器那部分工作）。
> 3. 另一个问题是战勋页 7 个分组全 0/N，因为各 type 的记录数据我们只对 11/14/36 有零星硬编码样本，
>    其余回空 map。
>
> 你要做的：
> - 用 `scripts/pbdump.py` 读 `Resources/Tables/*.bytes`，确认 26/161/509/56/340/18/266 这 7 个总数
>   分别对应哪张表、哪些 id 段；给出「分组 type → stageId 集合」的映射（写进 issue 的 Resolution）。
> - 把 `HandleStageRecord` 改成**数据驱动**：从配置表 + 玩家真实进度生成 `Records`，不要再堆硬编码样本。
>   玩家进度目前没有落库表，如果必须建表请在 issue 里写清 schema 与迁移方式，不要偷偷内存伪造。
> - 保留并规范化 default 兜底分支；顺便扫一遍其它 handler 的巨型 switch，凡是没有 default 的都在
>   issue 里列出（不要在本 issue 里改别的文件，避免 diff 变大）。
>
> 边界（重要）：
> - 不要为了让界面「看起来对」而伪造回包——本项目已因此踩过坑（无条件发解锁包导致客户端动画重复）。
> - 战勋/成就数据无法从配置表推导的部分，宁可在 issue 里写 `needs-evidence`，也不要编造。
> - 休息室动作解锁（ISSUE-0004）依赖成就体系，本 issue 完成后才能继续推进，**不要在本 issue 里动休息室代码**。
>
> 验收：`dotnet build NTRSimulator.sln -c Release` 0 error；push `ai/issue-0006-stage-record`；
> 回填本 issue 的 `## Resolution` 与 `STATUS.md`；不要合并 main，不提交 `tcp/`、`bin/`、`obj/` 与原始日志。

## Resolution

- 根因：
- 改动文件：
- 我能证明的：
- 需要实测验证的：
