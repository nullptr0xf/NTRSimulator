---
id: ISSUE-0010
title: 全量活动可选池 + 主页展示活动由用户自选（配置驱动）
status: open
severity: enhancement
area: activity
created: 2026-12-12
updated: 2026-12-12
evidence: evidence/2026-12-12-1429
branch:
---

## 用户需求（原话）

> 能不能把所有活动都加进去，我可以自己选择在主页展示什么活动

拆成两件事：
1. **活动池**：所有活动都进入「可被选中」的范围（`activity.json` 的 `ids`）。
2. **主页自选**：用户自己决定主页/推荐位展示哪几个活动。

## 现状（只读取证结论，不要重复验证）

| 项 | 现状 | 位置 |
|---|---|---|
| 可选活动数 | `ActivityListData` 602 行 / `activity_catalog.csv` 602 个活动（含官方档期），类型 1~32+ | `app/Resources/Tables/`、`app/activity_catalog.csv` |
| 活动中心开放集 | `activity.json` 的 `ids` **已支持填 catalog 里任意活动 ID**；`ids` 为空时用 13 个内置默认集 | `Services/ActivityScheduleService.cs:44,71`、`app/activity.json` 的 `_readme` |
| 热生效 | `LoadConfig()` 每次 `Build()` 都重读 `activity.json`，改完保存下次请求即生效，**不用重启** | `ActivityScheduleService.cs:63` |
| 档期模式 | `always` / `live` / `shift` / `rolling` 四种 | `ActivityScheduleService.cs:100` |
| 主页推荐位 | `SC_PlanActivity type=5` **硬编码** `[50063, 500261, 50064]`，**不受 `activity.json` 控制** | `Handlers/ActivityHandler.cs:23` |
| 推荐位可选范围 | `ActivityEntranceData` 52 行、23 期，f3/f4 为 500xx 入口 id，f11 为期数 | `app/Resources/Tables/ActivityEntranceData.bytes` |
| 客户端可正确渲染 | 代码注释明确：只有 13 个默认活动「the client already renders correctly with the current handlers」 | `ActivityScheduleService.cs:40` |

- 入口 id（500xx）与活动 id（6xxxx）**零交集**，是两套编号（ISSUE-0008 已证）。
- 第 12 期 = `2201 火花之罪`（`50052`/`500156`）；第 23 期 = `4201 热寂悖论`、`3601 忒弥斯棋局`、
  `4001 金翅雀与橄榄枝`；当前 type=5 下发的正是第 23 期 3601 的 `50064`/`500261` 加 3501 的 `50063`。
- 已交付挑选依据：`evidence/2026-12-12-1429/activity-catalog-full.csv`（602 行，全部带中文名/档期/图标）、
  `activity-entrance-list.csv`（52 行推荐位，带中文名/期数/图片资源）。

## 能不能「全加进去」

- **配置层已经能**：把 602 个 id 填进 `activity.json` 的 `ids` 即可，`mode=always` 会把它们拉到 2099，
  `mode=live` 则按官方档期筛当前开放的；都不用改代码、不用重启。
- **但不建议一次全开**：除 13 个默认活动外，其余 ~589 个活动的 `CS_*` handler / UI 大多未实现。
  全开后用户点进去会大量命中「未实现 handler 无回包」，正是 ISSUE-0009 的卡死机制
  （14:23 的 `CS_LobbyFinishEvent` 就是活例）。
  所以**本 issue 依赖 ISSUE-0009 的框架层兜底先落地**，否则「全加进去」等于制造一批新的卡死入口。
- `ActivityPlan` 会随 `ids` 数量线性膨胀（602 条窗口），回包体积与客户端列表渲染压力需实测确认。

## 建议方案（分层，待编码员确认）

1. **全量池**：不动 `DefaultActivityIds` 的语义；`activity.json` 的 `ids` 保持「可填任意 catalog id」，
   由用户按 `activity-catalog-full.csv` 挑选。若要默认全量，明确写进配置并标注风险。
2. **主页自选**：给 `activity.json` 增加一个展示位字段（例如 `entranceIds` 或 `homepageIds`，
   值为 `ActivityEntranceData` 的 f3/f4 500xx id），`HandlePlanActivity` case 5 从配置读取，
   **默认仍是 `[50063, 500261, 50064]`**，保证不回退。字段语义与命名由编码员定，写进 Resolution。
3. **保底**：ISSUE-0009 的分发层统一兜底必须先于或同期完成。
4. 不改 `ActivityScheduleService` 的 `mode` 语义，不把 61801 之类过期活动强行塞进 `ActiveIds`。

## 验收标准

- [ ] `activity.json` 新增展示位配置后，改配置并保存，下一次 `CS_PlanActivity type=5` 回包即反映新值，无需重启
- [ ] 不填该字段时 `type=5` 仍为 `[50063, 500261, 50064]`，13 个默认活动与现有主页显示不回退
- [ ] 用户按 `activity-catalog-full.csv` 自选若干 id 填入 `ids` 后，`SC_PlanActivity type=6` 的
      `activeIds` / `activityPlan` 相应变化，且未选中的活动不出现
- [ ] 选中一个「非 13 个默认集」的活动并点进去：不出现「按钮全锁」的等待态（依赖 ISSUE-0009 兜底），
      允许是空页面或明确提示，但必须能退出
- [ ] `dotnet build NTRSimulator.sln -c Release` 0 error；`error` / `unimpl` 诊断不丢失
- [ ] `_readme` 补上新字段说明；`activity.json` 的现有四个字段语义不变

## Kickoff 提示词（可直接贴给编码 AI）

> 仓库 `https://github.com/nullptr0xf/NTRSimulator`（.NET 8 + PostgreSQL 游戏私服）。
> 先读 `AGENTS.md`、`docs/ai-handoff/README.md`、`PROTOCOL.md`、`STATUS.md`、`DOMAIN-NOTES.md`，
> 再做 `docs/ai-handoff/issues/ISSUE-0010-configurable-activity-pool.md`，
> 并读它引用的 `evidence/2026-12-12-1429/summary.md` 与同目录两个 CSV 清单。
>
> 基线：从 `ai/issue-0004-dorm-counters` 切，别从 main 切。
>
> 需求：用户要「把所有活动都加进去，并且可以自己选择在主页展示什么活动」。
>
> 已证事实（采集员只读取证，不要重复验证）：
> 1. `ActivityListData` 有 602 个活动，`app/activity_catalog.csv` 有 602 行官方档期；
>    `activity.json` 的 `ids` **已支持填其中任意 ID**，`LoadConfig()` 每次 `Build()` 重读文件，改完保存即生效、不用重启；
>    `mode` 有 always/live/shift/rolling 四种。所以「全量池」在配置层已经存在，不需要改 `DefaultActivityIds` 的语义。
> 2. 主页推荐位由 `Handlers/ActivityHandler.cs:23` 的 `SC_PlanActivity type=5` **硬编码** `[50063, 500261, 50064]`，
>    不受 `activity.json` 控制 —— 这是「自己选择主页展示什么」缺失的那一半。
> 3. 推荐位可选范围：`ActivityEntranceData` 52 行、23 期，f3/f4 是 500xx 入口 id，f11 是期数；
>    入口 id 与活动 id（6xxxx）零交集，是两套编号（ISSUE-0008）。
>    第 12 期是 `2201 火花之罪`，第 23 期有 `4201 热寂悖论` / `3601 忒弥斯棋局` / `4001 金翅雀与橄榄枝`。
> 4. 交付的挑选清单：`evidence/2026-12-12-1429/activity-catalog-full.csv`（602 行，全部带中文名/档期/图标/
>    是否在 13 个默认集）、`activity-entrance-list.csv`（52 行推荐位，带中文名/期数/图片资源）。
> 5. 代码注释明确只有 13 个默认活动「the client already renders correctly with the current handlers」。
>    一次开放 602 个会让大量未实现 handler 被点击，命中 ISSUE-0009 的「无回包 → UI 全锁」机制；
>    所以本 issue 依赖 ISSUE-0009 的框架层兜底，别把它当成独立可上线功能。
>
> 你要做的：
> - 给 `app/activity.json` 增加一个**主页展示位配置字段**（命名/语义自定，例如 `entranceIds`），
>   让 `HandlePlanActivity` 的 case 5 从配置读取；**不填时保持现有 `[50063, 500261, 50064]`**，不回退。
>   同步更新 `activity.json` 的 `_readme` 说明。
> - 确认 `ids` 全量时的行为（`ActivityPlan` 602 条窗口、回包体积、mode=live 下按官方档期筛选），
>   把结论写进 Resolution；如发现必须限制数量或有性能问题，明确写出依据，不要静默截断。
> - 不要改 `DefaultActivityIds` 的语义，不要把过期活动（如 61801，档期 2025-07-08~09-01）强行塞进 `ActiveIds`，
>   不要动 `ActivityScheduleService` 的 mode 计算逻辑。
> - 在 Resolution 里写清：新字段名与取值来源、默认值、为何选这个落点、与 ISSUE-0009 兜底的依赖关系。
>
> 边界：
> - 不为了「看起来能进」而伪造回包或无条件把所有活动塞进 `ActiveIds`（PROTOCOL.md:120 已踩过坑）。
> - 不动 ISSUE-0008 的开放集合结论、不动 ISSUE-0006 战勋/成就、0007 皮肤落库、0004 休息室。
> - 不提交 `tcp/`、`bin/`、`obj/`、`Resources/Tables/*.bytes` 与原始日志。
>
> 验收：`dotnet build NTRSimulator.sln -c Release` 0 error；push `ai/issue-0010-activity-pool`；
> 回填本 issue 的 `## Resolution` 与 `STATUS.md`；不要合并 main。运行时验证由采集员做。

## Resolution（编码员填）

- 根因：
- 改动文件：
- 我能证明的：
- 需要实测验证的：
