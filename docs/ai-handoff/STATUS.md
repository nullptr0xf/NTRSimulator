# 状态看板 / STATUS

> 每次交接都要更新这张表。编码员 push 前改一次，采集员验证后再改一次。
> 最后更新：2026-12-11 · 采集员

## 基线

| 项 | 值 |
|---|---|
| 分支 | `main` |
| 最近提交 | `49d4f33` mail templates + talent public slots（本轮再加 `RpcTrace` 与交接文档） |
| 构建状态 | `dotnet build -c Release` 0 error |
| 运行验证 | 需用户重启服务端后实测（见下方「待验证」） |
| 证据基线 | `evidence/2026-12-11-1942/` |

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
- `scripts/applog2rpc.py`：没有 `rpc-trace.jsonl` 时，从旧 `applog.txt` 反向重建同样的行。
- `scripts/pbdump.py`：不启服务端直接读 `Resources/Tables/*.bytes`（行数已与官方对齐）。

## 不可用（已知缺口）
- 战斗：`StageStart` / `StageResult` / `StageSweep` 等 8 个接口全空 → 进关卡没反应
- 剧情：`AvgHandler` 只回空 CharacterAvgs，`PrefaceHandler` 回死值 → 剧情无法推进
- 卡池列表 `GachaList`：配置表 312 个池，未实现 → 界面只剩默认 3 个
- 现金商品（`StorePayData`）：无下单 rpc，需自建模拟支付
- 邮件状态不落库：重启回滚成未读

## 待验证（等用户实测）

| 项 | 怎么看 |
|---|---|
| 邮件正文 + 附件领取 | 打开任意邮件，正文不应为空；有附件的点领取应进背包 |
| 心智螺旋 | 见 ISSUE-0001，仍显示「人形升至1级」则未修好 |

## 打开的 issue

| id | 标题 | 状态 | 谁能推 |
|---|---|---|---|
| ISSUE-0001 | 心智螺旋页面锁定在「人形升至1级」 | open | 编码员（需先拿真实 groupId） |
| ISSUE-0002 | 邮件正文空白 / 附件无法领取 | done（范例） | — |

## 下一批候选（用户未定优先级）

1. 战斗链路打通（`StageStart` → `StageResult`，最影响「能不能玩」）
2. `GachaList` 让卡池列表完整
3. 邮件 / 抽卡记录落库（重启不丢）
4. 剧情 `Avg` 最小可用实现
