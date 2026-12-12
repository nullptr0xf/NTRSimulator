# 状态看板 / STATUS

> 每次交接都要更新这张表。编码员 push 前改一次，采集员验证后再改一次。
> 最后更新：2026-12-12 15:42 · 采集员（0009 实测未命中；ISSUE-0011 schema 缺口 ACK 已部署，15:40:39 上线，等客户端实测）

## 基线

| 项 | 值 |
|---|---|
| 分支 | `ai/issue-0004-dorm-counters`，基于 WorkBuddy 测试分支 `1b2d605` |
| 最近提交 | 本轮新增 ISSUE-0009 / 0010 取证与交接文档；其下 `9b8d4e8`（ISSUE-0008 对照组）、`ef742b2`（Git 推送免交互配置说明）、`7178e99`、`03fdfff`；更早为休息室计数器 / 经验体力修复 |
| 构建状态 | **本轮 ISSUE-0009 分支 Windows 全量 Release 编译：0 error / 77 warning**（14:49，52s）；`ActivityReplyCheck` 4 项隔离测试通过；干净 worktree 编译 393 error 系 gitignore 协议产物缺失，非代码缺陷 |
| 运行验证 | **14:58:22 部署重启**（pid 18068），PG 55432 就绪，443/80/7001 监听，启动日志 0 FTL/0 error；新 DLL md5 Common `d39a5369…` / GameServer `8efeee0f…`（旧 `92dc3d46…` 已备份）；客户端尚未重登，rpc-trace 仍为 6505 行 / 14:29:19 基线 |
| 证据基线 | `evidence/2026-12-12-1500/`（ISSUE-0009 分支审查 + 编译/测试/部署 + 启动 gotcha）；上一版 `1429/`（兜底盘点 + 全量活动/推荐位清单）、`1419/`、`1338/`、`1324/` |

## 可用（已实测通过）

- 登录（邮箱自动注册）→ 进大厅；SDK 自动登录不再每次弹密码框
- 背包全解锁：70 角色 / 203 武器 / 9080 物品（`/inventory addall`）
- 抽卡（常驻 + 限定，按表概率 + 70 抽保底 + 已拥有角色去重）
- 邮件列表 + 正文（真实模板）+ 附件领取
- 活动页（档期由 `activity.json` 驱动，四种模式）：13 个默认活动可用；当前 `type=5` 指向第 23 期（3601 忒弥斯棋局，实测可进入）；**往期第 12 期「火花之罪」推荐位点击无反应**（ISSUE-0008）
- 签到 4/4
- 道具兑换/商店（游戏内货币货架，不扣货币）
- 角色升级 / 武器强化 / 位键升级回包
- 玩家名固定显示「指挥官」：登录包 `User.name` 与公会成员列表同步改为中文名（16:04 部署）

## 观测设施（本轮新增）

- `NTRSimulator.Common/Diagnostics/RpcTrace.cs`：把每条 RPC 写成一行 JSON 到
  `app/rpc-trace.jsonl`（`evt` = `rpc` / `unimpl` / `error` / `out`）。
  比 `applog.txt`（UTF-16 + 全量 hex）好用得多，**今后排查优先看它**。
- `scripts/collect-diag.ps1`：一键采集证据到 `docs/ai-handoff/evidence/<ts>/`。
  （2026-12-11 修：`requests.txt` 之前一直生成失败 —— 截断后的 rpc.txt 不是合法 JSON，
  `ConvertFrom-Json` 抛「无法识别的转义序列」。已改成正则抽字段。）
- `scripts/rpc-gap.py`：把「proto 里有、服务端没实现」的 RPC 全量列出来，
  产出 `docs/ai-handoff/RPC-GAP.md`。**基线报告为 960 个 CS_* 中实现 188 / 缺 772**。
  这是判断「某功能是不是整块没做」最快的办法。
- `scripts/applog2rpc.py`：没有 `rpc-trace.jsonl` 时，从旧 `applog.txt` 反向重建同样的行。
- `scripts/pbdump.py`：不启服务端直接读 `Resources/Tables/*.bytes`（行数已与官方对齐）。

## 不可用（已知缺口）
- **好感度的后续功能**：本分支新增普通送礼实现；专属加成、剧情礼物、奖励等其余链路未做，`SC_DormInfo` 仍是硬编码。普通送礼的客户端及数据库联调待验证（ISSUE-0003）。
- 战斗：`StageStart` / `StageResult` / `StageSweep` 等 8 个接口全空 → 进关卡没反应
- 剧情：`AvgHandler` 只回空 CharacterAvgs，`PrefaceHandler` 回死值 → 剧情无法推进
- 卡池列表 `GachaList`：配置表 312 个池，未实现 → 界面只剩默认 3 个
- 现金商品（`StorePayData`）：无下单 rpc，需自建模拟支付
- 邮件状态不落库：重启回滚成未读
- **整备室皮肤设置不落库**：`CS_GunCostume` / `CS_GunCostumeParts` 只 echo，`SC_LobbyGetGunSetting` 硬编码默认皮肤（ISSUE-0007）
- **「火花之罪」活动入口点不动**：客户端零 RPC，`SC_PlanActivity` type=5/6 下发集合不含 61801 / 50052 / 500156（ISSUE-0008）
- `SC_SystemUnlocks` 仍是硬编码的 systemId 白名单，没有按表生成
- **游戏内改名不可用**：`CS_ModName`(10116) / `SC_ModName`(10117) 有协议但没 handler，
  客户端改名入口点了不发包或没回包。玩家名目前由服务端固定下发，`Accounts` 表也没有
  `Name` 列 —— 要支持自定义名需加列 + 实现 handler（未排期）
- **兜底框架已上线但注册面很窄**：ISSUE-0009 只在 `PacketDispatcher` 建了显式注册机制并注册 `CS_LobbyFinishEvent` 一条；其余未注册/未知包仍可能漏回包，历史 10 种/108 次统计不可作归零标准

## 待验证（等用户实测）

| 项 | 怎么看 |
|---|---|
| 螺旋 auth_level 对照 | **已回滚**：1074 的 `AuthLevel` 已改回 0。要重做对照需重新置 1 并记录，否则两个角色没差别 |
| 好感度送礼 | 按 ISSUE-0003 的 Resolution 验证扣库存、升阶回包、重登保留及满级拒绝 |
| 休息室动作解锁 | 重登确认 1074 的 410741/410742 watcher 各出现一次、进度 60；再验证动作可点、低等级对照仍锁 |
| 指挥官等级 / 体力 | 完全退出客户端（含残留进程）再登录，左上角应为 60 级、240/240；服务端回包已确认无误 |
| 邮件正文 + 附件领取 | 打开任意邮件，正文不应为空；有附件的点领取应进背包 |
| 整备室皮肤设置（ISSUE-0007 修复后） | 换皮肤 → 彻底结束客户端 → 重登，应保持最后一次设置；库中 `Guns.CostumeId` 同步 |
| 战勋页逐组切换（ISSUE-0006 补证） | 先只打开战勋页等初始请求结束，再按顺序逐个点 7 个分组，报「点了哪组 / 大概几点」，采集员据此建立「分组 → type」映射 |
| 活动推荐位对照（ISSUE-0008 补证） | **部分完成**：14:14 重登后用户反馈能进入，轨迹显示 14:14:25 进 `themeId=3601`（第 23 期）；剩余「循迹追演」能否进入未单独验证；另需用户决定是否把往期第 12 期加进开放集合 |
| 统一兜底（ISSUE-0009 已部署） | **已实测：未命中，未修好**。15:31 全程 `unimpl`=0、`Fallback reply`=0；客户端走的是已实现的 `CS_LobbyCancelEvent` / `CS_LobbyTriggerEvent`。根因转到 ISSUE-0011 |
| schema 缺口 ACK（ISSUE-0011 已部署，15:40:39 上线） | **待用户**：重登 → 进活动层 → 点角色列表 → **立刻**点其它按钮，报「能不能点 + 大概几点」。采集员看 `applog.txt` 里 `acknowledged with empty`（应出现 3 条：29054 / 29760 / 29780）与 `no protobuf mapping`（应只剩 10650 / 12655 / 10378），再确认进一个原本可用的活动无回退 |
| 活动池自选（ISSUE-0010 修复后） | 按 `activity-catalog-full.csv` 选若干 id 填 `activity.json`，验证 `type=5/6` 回包随之变化、无需重启、默认集不回退 |

## 打开的 issue

| id | 标题 | 状态 | 谁能推 |
|---|---|---|---|
| ISSUE-0001 | 心智螺旋页面锁定在「人形升至1级」 | open | 用户先做 auth_level 对照 → 编码员 |
| ISSUE-0002 | 邮件正文空白 / 附件无法领取 | done（范例） | — |
| ISSUE-0003 | 普通送礼和经验写库；其他好感度功能未做 | in-progress | Windows 采集员验收，不直接合并 |
| ISSUE-0004 | 休息室动作锁定；三条「成就态驱动」探针（计数器 / 编队 map / Achievement Rewards）全部证伪 | blocked：需先补齐成就体系 | 编码员（先做 ISSUE-0006） |
| ISSUE-0005 | 主界面「指挥官等级 0」+ 体力 0/240（`User.Exp` 缺失、`ResourceEx[0]=0`） | fix-verified-server-side（登录包 level=60/exp=41712/240/240，等客户端重登截图） | 采集员验证 |
| ISSUE-0006 | 战勋记录页全 0；type=61 漏回包已有兜底 | needs-evidence：卡死已实测修复（13:13 的 23 条请求零漏包）；表审计已完成（7 tag / 1381 行 / is_show 差 5 已解释），仍缺「逐个点 7 个分组」的动作标注与真实进度来源 | 用户带动作标注复现 → 编码员 |
| ISSUE-0007 | 整备室保存的皮肤设置不落库，重登回滚 | open：证据链完整，Kickoff 提示词已写在 issue 里 | 编码员 |
| ISSUE-0008 | 主界面「火花之罪」活动入口点击无反应 | open：客户端零 RPC；14:14 对照组已实测（服务端两次登录下发集合一致、进程/配置未变，进的是第 23 期 3601），主线假设收敛为「`ActivityEntranceData` 按 f11 期数渲染、服务端只下发当前期 500xx」；`evidence/2026-12-12-1419/` + Kickoff 在 issue 内 | 编码员 + 用户确认是否加回往期 |
| ISSUE-0009 | 点击后 UI 卡死（漏回包）需在分发层统一兜底 | **实测未命中，不是本次现象的原因**（15:31 会话 `unimpl`=0、`Fallback reply`=0；客户端走的是已实现的 Cancel/TriggerEvent）。框架保留，作为已实现 handler 抛未实现的兜底 | 归档，等问题复现再查 |
| ISSUE-0010 | 全量活动可选池 + 主页展示活动由用户自选 | open：`ids` 已支持任意 catalog id（热生效），缺的是 `type=5` 硬编码改配置驱动；已交付 602 行活动清单 + 52 行推荐位清单；依赖 0009 兜底，Kickoff 在 issue 内 | 编码员 |
| ISSUE-0011 | 六个客户端请求在 `!IsResolved` 层被直接丢弃（proto 无此编号），分发兜底覆盖不到 | **deployed-pending-client-verify**：`ai/issue-0011-schema-gap-ack @ c71c856` 白名单 ACK（29054→29055 / 29760→29761 / 29780→29781）回空包；0 error / 72 warning；服务 15:40:39 上线，旧 DLL 在 `app/backup-2026-12-12-1535/`；`evidence/2026-12-12-1532/` | 用户实测 → 采集员采证；若 ACK 有效则转「补 schema」 |

## 下一批候选（用户未定优先级）

1. 战斗链路打通（`StageStart` → `StageResult`，最影响「能不能玩」）
2. `GachaList` 让卡池列表完整
3. 邮件 / 抽卡记录落库（重启不丢）
4. 剧情 `Avg` 最小可用实现
