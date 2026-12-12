# SESSION-BRIEF · 新会话接手说明

> 用途：对话太长时换新会话，用这份文件在 60 秒内恢复上下文。
> 最后更新：2026-12-12 13:10（上一会话结束时的真实状态）

## 0. 你是谁 / 项目是什么

- 你是**采集员 + 操作员**（能读日志、查库、编译、部署、跑服务端），不是编码员。
- 项目：`NTRSimulator`，GF2（少女前线2）私服，.NET 8 + PostgreSQL。
  仓库：`C:\Users\IKUN_DL\Desktop\NTRSimulator`（远端 `fork` = `github.com/nullptr0xf/NTRSimulator`）。
- 另一个 AI 是**编码员**：只改代码、推 `ai/issue-XXXX-*` 分支，不合并 main。
- 规则必读：`docs/ai-handoff/README.md`、`PROTOCOL.md`、`STATUS.md`、`DOMAIN-NOTES.md`。

## 1. 当前环境状态（上一会话结束时）

| 项 | 状态 |
|---|---|
| NTRSimulator 进程 | **未运行**（会话结束被回收，443/7001 无监听） |
| 便携版 PostgreSQL | **未运行**（55432 无监听） |
| 恢复方式 | 双击 `C:\Users\IKUN_DL\AppData\Local\NTRSimulator\start.cmd`（会自动起 PG + 服务端） |
| 日志 | `applog.txt` / `applog-run.txt`，**GBK 编码**，用 `iconv -f GBK -t UTF-8` 读 |
| 工作区 | 干净；`HEAD` = `3dbe5c9` = `fork/ai/issue-0004-dorm-counters` |

手工起服务（不用 cmd 时）环境变量必须齐全，PG 端口是 **55432 不是 5432**：

```
ConnectionStrings__Postgres="Host=127.0.0.1;Port=55432;Database=ntrsimulator;Username=ntr_admin"
Kestrel__Endpoints__Http__Url="https://127.0.0.1:443"
Kestrel__Endpoints__Https__Url="https://127.0.0.1:80"
GameServer__Port="7001"
ASPNETCORE_ENVIRONMENT="Production"
```

查库：`AppData\Local\NTRSimulator\pg\pgsql\bin\psql.exe "postgresql://ntr_admin@127.0.0.1:55432/ntrsimulator"`。

## 2. 代码与分支

- 基线分支：`ai/issue-0004-dorm-counters`（含编码员的休息室计数器 `b899b0f` + 采集员的 `StageRecord` 兜底 `d8cbcbf` + 文档 `3dbe5c9`）。
- 部署目录：`C:\Users\IKUN_DL\AppData\Local\NTRSimulator\app`（把 `bin/Release/net8.0/NTRSimulator.GameServer.dll` 拷过去再重启）。
- 上次部署的 DLL：md5 `92dc3d46aa0de4299b7945930d414290`。
- 网络代理 `127.0.0.1:7897` 未开时 `git fetch/push` 会失败，需要用户先开代理。

## 3. 未闭环 issue

| ID | 内容 | 状态 |
|---|---|---|
| ISSUE-0001 | 心智螺旋锁定在「人形升至1级」 | open，缺 `groupId` 真实编码证据（`MsgCsGunTalentLvUp` 回包） |
| ISSUE-0003 | 好感度送礼 | 普通送礼已实现并实测（编码员分支 `4bd3567`）；剩余链路（专属礼物、剧情、奖励）未做 |
| ISSUE-0004 | 休息室动作锁定 | **blocked**：三条「成就态驱动」探针全证伪（计数器 / 编队 map / Achievement Rewards），依赖成就体系补齐 |
| ISSUE-0005 | 指挥官等级 0 / 体力 0 | 服务端已修（`User.Exp=41712`、`ResourceEx[0]=240`），登录包已验证 |
| ISSUE-0006 | 战勋页全 0 + 退出后界面点不动 | 卡死已修（`CS_StageRecord` default 兜底）；**全 0 待编码员补数据**，Kickoff 提示词在 issue 内 |

## 4. 已经踩过、不要重复的坑

- 客户端用 **`Exp` 反算等级**，不读 `Level` 字段（角色和指挥官都是）。60 级角色需 `Exp=31360`。
- 所有 `CS_*` 处理器**必须无条件回包**；巨型 `switch` 必须有 `default`，否则客户端 UI 永久卡在忙碌态。
- 休息室解锁**不能**靠改单个布尔值：计数器 `410741/410742`、`SC_GetDormFormationInfo` 全填 true、`SC_CountSection` 的 Achievement `Rewards=true` 全部实测无效；
  其中编队 map 塞 378 条会让客户端卡死。
- `SC_CountSection` 的 `Rewards` 键是 `GunData.POBHEFFJGOP[0]`（1074 → 44074），不是服装 id。
- 战勋页 7 个分组 = `AchievementChallengeTagData` 的 7 行；`AchievementChallengeData` 1381 行 vs 分母和 1376（差 5 行待查）。
- 数据库只有 13 张表（Accounts/Guns/Items/Weapons/WeaponMods/…），**没有**关卡首通记录表。

## 5. 常用工具

- `scripts/collect-diag.ps1 -Tag "现象"` → `docs/ai-handoff/evidence/<ts>/`（含 summary.md、db.txt、requests.txt）
- `scripts/rpc-gap.py` → `RPC-GAP.md`（960 个 CS_*，基线实现 188 / 缺 772）
- `scripts/pbdump.py Resources/Tables/<X>.bytes [--id a,b] [--limit n]` → 直接读配置表
- `scripts/dorm-unlock-map.py` → 休息室槽位解锁映射 CSV

## 6. 与用户的协作约定

- 中文、简洁、编号对齐；报障给截图，验证靠「彻底结束客户端进程 → 重登」。
- **交接提示词/给另一个 AI 的说明直接写进仓库**，不要在对话里整段贴；对话只回结论、证据要点和要用户做的动作。
- 用户明确说过：不想为「看起来对」伪造回包，宁可写 `needs-evidence`。

## 7. 建议的下一步（按优先级）

1. 起服务（`start.cmd`），确认 443/7001 与 55432 正常，日志 0 异常。
2. 等编码员按 ISSUE-0006 补战勋数据（它拉 `ai/issue-0004-dorm-counters`，别从 main 切）。
3. 收到推送后：`git fetch` → 审查 diff → `dotnet build -c Release` → 部署 → 让用户重登实测 → 采证回填。
4. ISSUE-0004 只有在成就体系补齐后再动，别再拿客户端试错。
