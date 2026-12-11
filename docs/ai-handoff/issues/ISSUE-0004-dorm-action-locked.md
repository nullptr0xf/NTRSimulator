---
id: ISSUE-0004
title: 休息室动作（赏味/检查/熟睡/阅读）一直锁定，「XX升级至20/40解锁」，角色实际 60 级
status: open
severity: major
area: dorm / achievement
created: 2026-12-11
updated: 2026-12-11
evidence: evidence/2026-12-11-2316
branch: ai/issue-0003-love-gift（实验提交）
---

## 现象

1. 人形 → 选角色（例：1074 = OTs-14）→ 休息室
2. 右侧动作面板：赏味 / 检查 / 熟睡 / 阅读 全部带锁
3. 悬停提示「**OTs-14升级至20解锁**」（部分动作是「…升级至40解锁」）
4. 该角色 `level = 60`

## 已排除（本轮用真实数据逐项验证）

服务端下发的 `SC_Guns` 里 1074 的字段（`evidence/2026-12-11-2316/rpc.txt`）：

```json
{ "id": 1074, "level": 60, "exp": 31360, "grade": 6, "authLevel": 1,
  "love": { "KFIAKLNJHMB": 9 }, "privateTalentSkillItems": [207401,207402,207403] }
```

| 假设 | 结论 |
|---|---|
| 人形等级不够 | ❌ `level=60`，面板也显示 60 |
| `exp` 与等级不匹配导致反算成 1 级 | ❌ 已把 `exp` 改成 60 级累计值 31360，文案从「40」变「20」但**仍然锁** |
| 好感/契合度不够 | ❌ `love=9`（满级，`LoveConfigData` 上限 9） |
| 突破 `grade` 不够 | ❌ 全角色 `grade=6` |
| 权限等级 `authLevel` | ❌ 1074 曾单独设为 1（A/B 实验），1017 为 0，两者一样锁 |
| 服务端漏发请求 | ❌ 休息室全程只有 3 个 RPC：`DormInfo` / `GetDormFormationInfo` / `EnterDorm`，**没有任何"查动作/解锁动作"的请求** → 判定完全在客户端本地 |
| 成就组等级太低（`User.AchievementLevel`） | ❌ 编码员 `cf1b70d` 已把四组改成 50 级，实测仍锁 |

## 真实配置链路（本轮新发现）

```
LobbyActionByGunIdData      每个角色 4 条动作 id
  1074 → 1107401 / 2107401 / 3107401 / 4107401

DormFormationData           每个角色 6 个编队/动作位（107401..107406）
  107401, 107402          无解锁条件（默认可用）
  107403, 107404          f14 = 410741
  107405                  f14 = 410742
  107406                  f16 = 1107401（角色特殊动作）

AchievementDetailData       410741 → (class=1, num=20)
                            410742 → (class=1, num=40)
```

即：**面板里那两个「20 级解锁」和一个「40 级解锁」的条目，绑的是「角色专属成就」
4107X1 / 4107X2，而不是直接的等级字段**。成就条件 = `class=1, num=20/40`。

官方规则可交叉验证（攻略一致）：休息室共 5 个动作，**2 个默认解锁、2 个 20 级解锁、1 个 40 级解锁**。

## 关键未知（本 issue 的卡点）

**`class=1` 到底是什么条件类型，客户端是本地求值还是读服务端成就完成态。**

- `AchievementDetailData` 里 `class=1` 有 145 行 num=20、143 行 num=40、74 行 num=60 —— 分布很像
  「某角色达到 N 级」这种每角色一档的成就，但无法从表本身确认
- 客户端侧 `global-metadata.dat` 已加密，无法直接反编译验证
- 若客户端**本地求值**（拿 `Gun.level` 比 20/40），那 60 级本该解锁 → 说明它读的不是 `Gun.level`
- 若客户端**读服务端成就完成态**，那我们从未下发过任何「成就已完成」的数据，
  自然永远锁着 —— 而 proto 里没有成就完成列表字段，只有 `SC_ModAchievementLvs { lvs }` 这个增量推送

## 本轮已做的实验（都还没让人解锁）

| 提交 | 改动 | 结果 |
|---|---|---|
| `cf1b70d` | `User.AchievementLevel = 0x32323232`（四组各 50 级） | 仍锁 |
| 本轮 | `User.AchievementNum = {99999 × 5}`（防止客户端用完成数反推组等级） | 待实测 |
| 本轮 | 登录后主动推送 `SC_ModAchievementLvs { lvs = 0x32323232 }` | 待实测 |

实测方式：重启服务端 → 客户端退回主界面重连 → 进 1074 休息室看锁是否消失。

## 建议的下一步（按性价比排序）

1. **先确认 `class=1` 的语义**：`PlayerCounterHandler` 里那 29 个硬编码 counter 的 `Id` 与
   `AchievementDetailData.class` 是否同一套编号。若同源，把 class=1 对应的 counter 补齐即可。
2. **补 `SC_GetDormFormationInfo`**：现在回空 map（`AHFNBKINDGB`）。若它的语义是
   「该角色已部署/该编队位已解锁」，空 map 会让客户端认为一个位都没开。先用
   `{gunId: true}` 试一版，注意观察是否会把角色错误地塞进休息室。
3. **核对 `SC_DormInfo.GDJOKNOBNBM`**：现在填的是家具计数（1103901→273、1105203→545 这类假数据，
   来自上游硬编码）。若它其实是 `map<gunId, 好感值>`，那休息室表情/动作会全部按 0 处理。
4. 若上面都不成立，才考虑「假造成就完成」这条路 —— 需要在登录快照里补一个能表达
   「4107X1/4107X2 已完成」的数据结构，而这在当前 proto 里没有对应字段，属于要新协议。

## 顺带发现：`MsgCsLoveVow` 未实现

`evidence/2026-12-11-2316/unimpl.txt` 里唯一一条：客户端在好感满级后为 1074 发了
`CS_LoveVow { gunId: 1074 }`，服务端 `HandleLoveVow` 未 override → 包被丢弃。

本轮已补：`LoveHandler.HandleLoveVow` 回显 `SC_LoveVow { gunId, PCPEAMOJPCF = 当前时间戳 }`，
**只回显不落库**。誓约状态是否需要持久化、是否影响休息室动作，尚无证据。

## 验收标准

- 1074 休息室面板：2 个「20 级解锁」动作 + 1 个「40 级解锁」动作可点，无锁定文案
- 换任意角色（例：1017 凛锋）同样成立
- 新抽到的 1 级角色仍然显示锁定（说明判定没被写死成"全解锁"）
