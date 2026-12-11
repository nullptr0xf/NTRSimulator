# 状态看板 / STATUS

> 每次交接都要更新这张表。编码员 push 前改一次，采集员验证后再改一次。
> 最后更新：2026-12-12 00:02 · 采集员（登录包已确认 level=60/exp=41712、体力 240/240；计数器仍缺 410741/410742；1074 的 AuthLevel 实验已回滚）

## 基线

| 项 | 值 |
|---|---|
| 分支 | `ai/issue-0003-love-gift`（基于 `main` 的 `fa0cb15`） |
| 最近提交 | 见 `git log -1`（本轮：`User.Exp=41712` + `ResourceEx[0]=240`，并回退两条成就实验） |
| 构建状态 | 本机 `dotnet build NTRSimulator.sln -c Release` 已通过（0 error / 78 warning） |
| 运行验证 | 23:58 已部署新 DLL 并重启（443/7001 正常）；00:01:59 的登录包已带 `level=60 / exp=41712 / resourceEx[0]=240`，服务端侧闭环 |
| 证据基线 | `evidence/2026-12-12-0002/`（登录包 + 计数器快照）；上一版 `2026-12-11-2355/` |

## 可用（已实测通过）

- 登录（邮箱自动注册）→ 进大厅；SDK 自动登录不再每次弹密码框
- 背包全解锁：70 角色 / 203 武器 / 9080 物品（`/inventory addall`）
- 抽卡（常驻 + 限定，按表概率 + 70 抽保底 + 已拥有角色去重）
- 邮件列表 + 正文（真实模板）+ 附件领取
- 活动页（档期由 `activity.json` 驱动，四种模式）
- 签到 4/4
- 道具兑换/商店（游戏内货币货架，不扣货币）
- 角色升级 / 武器强化 / 位键升级回包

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
- `SC_SystemUnlocks` 仍是硬编码的 systemId 白名单，没有按表生成

## 待验证（等用户实测）

| 项 | 怎么看 |
|---|---|
| 螺旋 auth_level 对照 | **已回滚**：1074 的 `AuthLevel` 已改回 0。要重做对照需重新置 1 并记录，否则两个角色没差别 |
| 好感度送礼 | 按 ISSUE-0003 的 Resolution 验证扣库存、升阶回包、重登保留及满级拒绝 |
| 休息室动作解锁 | 重登后 OTs-14（1074）不再提示「升级至20解锁」，检查/熟睡/阅读可点；**真正的判据是登录后 `SC_PlayerCounterSync` 里出现 `uniqueId=410741/410742` 的 watcher**（本轮 32 条里仍然没有） |
| 指挥官等级 / 体力 | 完全退出客户端（含残留进程）再登录，左上角应为 60 级、240/240；服务端回包已确认无误 |
| 邮件正文 + 附件领取 | 打开任意邮件，正文不应为空；有附件的点领取应进背包 |

## 打开的 issue

| id | 标题 | 状态 | 谁能推 |
|---|---|---|---|
| ISSUE-0001 | 心智螺旋页面锁定在「人形升至1级」 | open | 用户先做 auth_level 对照 → 编码员 |
| ISSUE-0002 | 邮件正文空白 / 附件无法领取 | done（范例） | — |
| ISSUE-0003 | 普通送礼和经验写库；其他好感度功能未做 | in-progress | Windows 采集员验收，不直接合并 |
| ISSUE-0004 | 休息室动作锁定「XX升级至20/40解锁」（等级/好感/突破/权限/成就组等级均已排除；**已定位：成就进度走 `SC_PlayerCounterSync`，我们从没推过 410741/410742**） | open | 编码员（按计数器全量生成） |
| ISSUE-0005 | 主界面「指挥官等级 0」+ 体力 0/240（`User.Exp` 缺失、`ResourceEx[0]=0`） | fix-verified-server-side（登录包 level=60/exp=41712/240/240，等客户端重登截图） | 采集员验证 |

## 下一批候选（用户未定优先级）

1. 战斗链路打通（`StageStart` → `StageResult`，最影响「能不能玩」）
2. `GachaList` 让卡池列表完整
3. 邮件 / 抽卡记录落库（重启不丢）
4. 剧情 `Avg` 最小可用实现
