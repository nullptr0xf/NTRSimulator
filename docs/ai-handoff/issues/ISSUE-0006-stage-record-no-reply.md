---
id: ISSUE-0006
title: 战勋记录页全 0，且退出该页后主界面点不动（CS_StageRecord type=61 漏回包）
status: needs-evidence
severity: blocker
area: battle
created: 2026-12-12
updated: 2026-12-12
evidence: evidence/2026-12-12-0036
branch: ai/issue-0006-stage-record   # 继承 Windows 已部署的兜底修复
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
- `CS_StageRecord` 协议含 `stage_id`（字段 1）和 `type`（字段 2）；本次被记录的请求只传了 `type`；`SC_StageRecord` = `{ Record, Records: map<uint32, StageRecord> }`。
- `StageRecord` 字段：`StageId / FirstPassTime / CompleteChallenges / HKEGGELDDEP / MCDNPPCAFOK / NOAHEPNBHPG / BEGDAIAHIBG / CKEMELBKBNE`（后几个未逆向）。
- **分组的表已经找到（采集员实测）**：`AchievementChallengeTagData.bytes` 恰好 **7 行**，与界面 7 个分组一一对应
  （图标名 `Icon_Achievement_Challenge01..07`）；而 `AchievementChallengeData.bytes` 有 **1381 行**，
  界面 7 个分母之和 26+161+509+56+340+18+266 = **1376**，差 5 行（疑似已下线的一个 tag，需编码员确认）。
  这只说明战勋页面可能使用这些表，不能推出请求 `type` 等于 tag id，也不能推出回包的关卡键等于战勋条目 id。
- 已试但**不成立**的对应关系：`AchievementDetailData`（1958 行）按 f2 分组是 1367/345/189/71…，
  与界面分母不符；`AchievementTagData` 只有 5 行（战斗/其他/强化/玩家/武器），不是界面那 7 个分组。
- 玩家已有数据来源：`Guns`（角色）、`Items`、以及我方尚未建表的 `stage_record`（首通记录没有落库）。

## 验收标准

- [ ] 打开战勋记录 → 切换分组 → 返回主页，主界面可正常点击（不卡死）
- [ ] 日志中不存在「收到 `MsgCs*` 却无任何 `MsgSc*` 回包」的 case
- [ ] 未知 type 可保留诊断警告，但每个请求都有回包；已确认并支持的 type 不走未知分支
- [ ] 空存档允许 0/N；带一条可核实的已完成记录的本地测试存档，应只增加对应分组，重登后保持，不影响其他档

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

## Resolution（云端复核，2026-12-12）

- **已确认的故障**：`type=61` 无回包，会挡住 UI。保留 Windows 在 `d8cbcbf` 加的 default 回包；不把「能退出」当成「进度已修」。
- **已确认的数据缺口**：数据库没有玩家关卡首通实体，也没有可把关卡首通落库的 `StageStart/StageResult` 实现。`StageHandler` 读的是硬编码样本；另外 `PlayerCounterHandler` 发出的 `SC_CountSection.AchievementChallenge` 段为空，和之前试过改成 true 的 **Achievement** 段不是同一个。两处是数据源候选，还不能判定哪个驱动战勋页。
- **本轮改动**：加 `scripts/stage-record-evidence.py` 和 3 个合成表测试，未变更运行时代码或数据库。工具按 `TableService` 的索引长度跳过头部，统计 `AchievementChallengeData.tag_id`（字段 3）、`is_show`（字段 10）、可选的 `AchievementChallengeByTagIdData`，及与 `StageData` 和现有样本按 type 的 ID 交集。不根据交集自动生成映射。
- **其他候选漏回包**：`ActivityHandler.HandlePlanActivity`、`CyclePlanHandler.HandleCyclePlan`、`DarkZoneHandler.HandleDarkZoneGetWeeklyInfo`、`SimCafeHandler.HandleGetSimCafeWarmUpInfo`、`RougeGameHandler.HandleRougeGameInfo`、`RougeHandler.HandleGetRougeInfo / HandleGetRougeMapInfo` 的 switch 没有 default。另需逐个验证未知值是否真的落空；本轮不改。
- **验证**：合成表 3 项通过（跳过索引、交集/分组、packed 索引及坏文件）。云端 Linux 的全量 Release 编译被既有 `Raphael.Tcp.Tools 2.0.1` 仅支持 Windows x64 的生成器挡住；本轮没有改 C#。未读取 Windows 上的真实表，也未验收客户端。

### Windows 下一轮：不需重新部署

1. 对当前服务正在使用的 `Resources/Tables` 执行：
   ```powershell
   python -B scripts/stage-record-evidence.py --tables "<运行目录>/Resources/Tables"
   ```
   把**聚合 JSON** 放进交接目录，附表版本。不提交表文件、账号、完整包体或原始日志。
2. 先只打开战勋页，等初始请求结束；再按顺序逐个点 7 个分组。在本机记录「动作 → 新增请求 type / 是否带 stage_id / 有回包 / 记录条数」，另记 `SC_CountSection` 里的 AchievementChallenge 条数。区分打开页的批量请求和点击后新增请求；若切换没有新请求，也记下来。再点返回，确认可操作。
3. 如果已有**本地**可核实的非零成就或首通样本，提供该条记录对应的分组、ID、完成时间字段是否存在（无需原值）及 UI 变化；没有就标「无样本」，不手填通关或奖励。
4. 等确认数据源和键，再做持久化与读回包。如对应的是关卡首通，最小存档以「账号 + 关卡」隔离，首通时间由真正完成流程写入，重登读回；如对应的是 AchievementChallenge，则按已验证的条件与进度、领取态分别建模，不能套用关卡首通。当前没有证据表明补齐战勋就会自动解锁休息室。
