# SESSION-BRIEF · 新会话接手说明

> 用途：对话太长时换新会话，用这份文件在 60 秒内恢复上下文。
> 最后更新：2026-12-12 15:00（ISSUE-0009 已编译部署上线，等客户端重登实测后的真实状态）

## 0. 你是谁 / 项目是什么

- 你是**采集员 + 操作员**（能读日志、查库、编译、部署、跑服务端），不是编码员。
- 项目：`NTRSimulator`，GF2（少女前线2）私服，.NET 8 + PostgreSQL。
  仓库：`C:\Users\IKUN_DL\Desktop\NTRSimulator`（远端 `fork` = `github.com/nullptr0xf/NTRSimulator`）。
- 另一个 AI 是**编码员**：只改代码、推 `ai/issue-XXXX-*` 分支，不合并 main。
- 规则必读：`docs/ai-handoff/README.md`、`PROTOCOL.md`、`STATUS.md`、`DOMAIN-NOTES.md`。

## 1. 当前环境状态（上一会话结束时）

| 项 | 状态 |
|---|---|
| NTRSimulator 进程 | **运行中**（pid 18068，14:58:22 部署 ISSUE-0009 后重启，443/80/7001 监听；客户端尚未重登） |
| 便携版 PostgreSQL | **运行中**（pid 18968，55432 accepting connections，14:54 重新启动） |
| 恢复方式 | 当前不要重复启动；`start.cmd` 在非交互会话会因 `timeout /t` 输入重定向与 `pg_isready` 默认用户 `IKUN_DL` 不存在而误判失败，手工启动方式见下与 `evidence/2026-12-12-1500/build-deploy.txt` |
| 日志 | `app/rpc-trace.jsonl`（UTF-8 JSONL，优先看）；`applog.txt` 是 **UTF-16LE** 不是 GBK（此前文档写错，已纠正） |
| 健康检查 | ISSUE-0009 分支 `dotnet build -c Release` 0 error / 77 warning + 4 项回包测试通过；线上 DLL Common `d39a5369…` / GameServer `8efeee0f…`；启动日志 0 FTL/0 error；rpc-trace 仍是部署前 6505 行 / 14:29:19；详见 `1500/` |
| 工作区 | 干净；`HEAD` = `ai/issue-0004-dorm-counters`（`920d236`）；Git 推送已配免交互；`fork/ai/issue-0009-unified-reply` @ `c71c856` 已部署但未合并 |

注意：`pg_ctl -w` 后台任务仍在（探活默认用户错误导致不返回），**不要 kill 它**，否则 PG 18968 会被连带停止。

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

- 基线分支：`ai/issue-0004-dorm-counters`（`920d236`，含编码员的休息室计数器 `b899b0f` + 采集员的 `StageRecord` 兜底 `d8cbcbf` + 采集员取证/issue 文档）。
- 编码员 ISSUE-0009 分支：`fork/ai/issue-0009-unified-reply @ c71c856`，基于 `a067efe`，已由采集员编译部署，**未合并**；
  改动仅 5 个运行时文件 + 1 个测试项目，见 `1500/meta.txt`。
- 编码员新分支：`fork/ai/issue-0006-stage-record` @ `e73d955`，**只有只读取证脚本 + 合成表测试 + 文档，无 C# 改动**，
  已把 ISSUE-0006 状态改成 `needs-evidence`（不是「补数据完成」）。从 `3dbe5c9` 分叉，与基线不冲突。
- 部署目录：`C:\Users\IKUN_DL\AppData\Local\NTRSimulator\app`（把 `bin/Release/net8.0/NTRSimulator.GameServer.dll` 拷过去再重启）。
- 线上 DLL：md5 `92dc3d46aa0de4299b7945930d414290`，与基线一致。
- 网络代理 `127.0.0.1:7897` 未开时 `git fetch/push` 会失败，需要用户先开代理（本轮已开）。
- Git 推送已配成免交互（12-12 14:05）：全局 `credential.helper` 链为 `store` → `manager`，另设 `credential.interactive=never`；
  `~/.git-credentials`（ACL 仅当前用户）存静态 PAT 供 `github.com` 直接命中，GCM 只作非 github host 的兜底。
  根因是 GCM 2.9 即便有有效令牌仍强制走交互式授权，在 `GIT_TERMINAL_PROMPT=0` 的会话里会挂起或要求手动点。
  实测 `git push fork` 3 秒完成、零交互；`gitee.com` 走 manager 兜底仍正常。

## 3. 未闭环 issue

| ID | 内容 | 状态 |
|---|---|---|
| ISSUE-0001 | 心智螺旋锁定在「人形升至1级」 | open，缺 `groupId` 真实编码证据（`MsgCsGunTalentLvUp` 回包） |
| ISSUE-0003 | 好感度送礼 | 普通送礼已实现并实测（编码员分支 `4bd3567`）；剩余链路（专属礼物、剧情、奖励）未做 |
| ISSUE-0004 | 休息室动作锁定 | **blocked**：三条「成就态驱动」探针全证伪（计数器 / 编队 map / Achievement Rewards），依赖成就体系补齐 |
| ISSUE-0005 | 指挥官等级 0 / 体力 0 | 服务端已修（`User.Exp=41712`、`ResourceEx[0]=240`），登录包已验证 |
| ISSUE-0006 | 战勋页全 0 + 退出后界面点不动 | 卡死已实测修复（13:13 的 23 条 `CS_StageRecord` 零漏包）；表审计完成（7 tag / 1381 行，tag6 的 5 条 `is_show=1` 解释 1381 vs 1376）；`needs-evidence`，缺用户带动作标注的逐组切换复现 |
| ISSUE-0007 | 整备室皮肤设置不落库，重登回滚 | open，证据链完整；`CS_GunCostume`/`CS_GunCostumeParts` 只 echo，`SC_LobbyGetGunSetting` 硬编码默认；Kickoff 提示词在 issue 内 |
| ISSUE-0008 | 主界面「火花之罪」活动入口点击无反应 | open，**客户端零 RPC**（不是漏回包）；`61801` / `2201`（`f3=50052`, `f4=500156`, `f11=12`）/ 文本 `12774`；14:14 对照组实测可进入第 23 期 `3601`，两次登录下发集合逐条一致；`f11` 是期数，`type=5` 只下发当前期；`1419/` + Kickoff 在 issue 内 |
| ISSUE-0009 | 点击后 UI 卡死（漏回包）需统一兜底 | **已部署待实测**：`PacketDispatcher` 显式注册机制 + 唯一映射 `CS_LobbyFinishEvent→SC_LobbyFinishEvent`（回原 EventId）+ `ActivityHandler` default；不是全覆盖，勿以历史总数归零验收；0 error/77 warning + 4 项测试 + 两 DLL 替换 + 14:58:22 上线；`1500/` |
| ISSUE-0010 | 全量活动池 + 主页自选 | open，`activity.json` 的 `ids` 已支持 602 个活动任意选（热生效），缺 `type=5` 硬编码改配置；清单在 `1429/activity-catalog-full.csv`（602 行带中文名）与 `activity-entrance-list.csv`（52 行推荐位）；依赖 0009，Kickoff 在 issue 内 |

## 4. 已经踩过、不要重复的坑

- 客户端用 **`Exp` 反算等级**，不读 `Level` 字段（角色和指挥官都是）。60 级角色需 `Exp=31360`。
- 所有 `CS_*` 处理器**必须无条件回包**；巨型 `switch` 必须有 `default`，否则客户端 UI 永久卡在忙碌态。
- 休息室解锁**不能**靠改单个布尔值：计数器 `410741/410742`、`SC_GetDormFormationInfo` 全填 true、`SC_CountSection` 的 Achievement `Rewards=true` 全部实测无效；
  其中编队 map 塞 378 条会让客户端卡死。
- `SC_CountSection` 的 `Rewards` 键是 `GunData.POBHEFFJGOP[0]`（1074 → 44074），不是服装 id。
- 战勋页 7 个分组 = `AchievementChallengeTagData` 的 7 行；`AchievementChallengeData` 1381 行 vs 分母和 1376（差 5 行待查）。
- 数据库只有 13 张表（Accounts/Guns/Items/Weapons/WeaponMods/Costumes/CostumeParts/WeaponSkins/WeaponModSkins/Backgrounds/AvgDuos/t1/__EFMigrationsHistory），**没有**关卡首通记录表。
- `Guns.CostumeId` / `CostumeParts` 是「当前装备态」列，但没有任何 handler 写它；五张 `*Skins/Costumes` 表是「已拥有清单」，别混用。
  `BackgroundHandler` → `Services/BackgroundService.cs` 是唯一现成的落库+读回参照（ISSUE-0007）。
- `SC_LobbyGetGunSetting`（`LobbyHandler.cs:1139`）的 70 条皮肤是硬编码，改落库时必须一起改。
- 活动入口点不动时先分清「客户端没发 RPC」还是「发了没回包」：前者查 `SC_PlanActivity` 下发集合与
  `ActivityEntranceData`/`ActivityListData` 的 id 映射，后者才查 handler 的 default（ISSUE-0008 vs ISSUE-0006）。
  `activity.json` 的 `ids` 可指向 `activity_catalog.csv` 任意活动 ID，改完不用重启。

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

1. 环境已在线，无需再起服务；基线 Release 编译已验 0 error。
2. 让用户按 ISSUE-0006 补「逐组切换战勋页」的动作标注复现（先只打开页，再依次点 7 组，报点了哪组/时间），
   采集员据此建立「分组 → type」映射；这是 ISSUE-0006 从 `needs-evidence` 继续推进的唯一卡点。
3. **ISSUE-0009 已编码并部署，卡在用户重登实测**：点活动层角色列表 → 报能否继续点其它按钮 + 时间；
   采集员比对同 `(conn,seq)` 的 `CS/SC_LobbyFinishEvent`（EventId 相同、仅一次回复），再进一个原本可用的活动确认无回退。
   0010 可排在 0009 验收之后，0007 / 0008 可一并派发；都基于 `ai/issue-0004-dorm-counters`，别从 main 切。
4. ISSUE-0008 对照组已部分完成（14:14「能进入」+ `themeId=3601` 轨迹）；剩余「循迹追演」单独验证，
   以及让用户决定是否把往期第 12 期（2201 / 50052 / 500156 / 61801）加进开放集合。
5. ISSUE-0007 / 0008 的 Kickoff 提示词都已写入各自 issue，可交给编码员（都基于 `ai/issue-0004-dorm-counters`，
   别从 main 切）；收到推送后 `git fetch` → 审查 diff → `dotnet build -c Release` → 部署 → 让用户重登实测 → 采证回填。
6. ISSUE-0004 只有在成就体系补齐后再动，别再拿客户端试错。
