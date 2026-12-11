---
id: ISSUE-0004
title: 休息室动作（赏味/检查/熟睡/阅读）一直锁定，「XX升级至20/40解锁」，角色实际 60 级
status: in-progress
severity: major
area: dorm / achievement
created: 2026-12-11
updated: 2026-12-11 23:58
evidence: evidence/2026-12-11-2355（最新，含首次定位到计数器链路）
branch: ai/issue-0004-dorm-counters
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
| `5f8874f` | `User.AchievementNum = {99999 × 5}` | 仍锁，**且引发副作用**（见下） |
| `5f8874f` | 登录后主动推送 `SC_ModAchievementLvs { lvs = 0x32323232 }` | 仍锁，**且引发副作用**（见下） |

### ⚠️ 不要做的事（已回退，别重复踩）

1. `AchievementNum = 99999 × 5`：实测后主界面**指挥官等级变成 0**。
2. 把 `SC_ModAchievementLvs` 放在 `SC_Login` **之前**发送：同样伴随指挥官等级归零，
   客户端很可能把这条当「首次同步」进而重建用户快照。

两个改动已在 23:58 全部回退，并另开 `ISSUE-0005` 记录指挥官等级/体力的问题。
结论：**成就等级这条线不是休息室动作的开关，别再往 `User.AchievementLevel/AchievementNum` 上试。**

## 23:55 复测结果

仍然是锁的，且文案从「升级至40」变成了「**升级至20**」——
说明两个 20 级动作和那个 40 级动作**一起**没开，是同一个开关控制的，不是分别判定。

## 2026-12-12 00:15 复测：两条路都排除了

| 改动 | 结果 |
|---|---|
| 计数器追加 `410741=60 / 410742=60`（共 172 条，结构见 evidence/2026-12-12-0015） | **仍锁** |
| `SC_GetDormFormationInfo.AHFNBKINDGB` 填 378 条（槽位全 true） | **仍锁，且进休息室客户端卡死**（服务端 0 异常，`SC_Sync` 正常回）→ 已回退 |

配置侧确认：410741 = 成就「个人剧情解锁」（group=1, num=20/40），锁的文案就是它的 desc。
`SC_CountSection` 的 Achievement 段目前把所有动作基址（`GunData.POBHEFFJGOP[0]`，如 1107400）填 `false`。

**结论：** 计数器送达≠解锁；编队 map 不是开关（且整表填 true 会卡客户端，别再试）。
下一步只试「在 `SC_PlayerCounterSync` 之后、同一次登录内，把 Achievement 段对应动作基址置 `true`」这一条，
其余（`AchievementNum/AchievementLevel`、编队 map）已判定无效或有害。

## 2026-12-12 00:36 第三个探针：Achievement 段 Rewards=true（无效）

把 `SC_CountSection` 的 Achievement 段 `Rewards[GunData.POBHEFFJGOP[0]]` 由 `false` 改 `true`
（1074 → 键 `44074`，70 个角色全部置 true），重登实测：

| 观察 | 结果 |
|---|---|
| 休息室 4 个动作 | **仍然锁**（未变化） |
| 战勋记录页 | 7 个分组全 0 进度 |
| 退出战勋页回主页 | **界面点不动**（真因见 ISSUE-0006：`CS_StageRecord(type=61)` 漏回包） |

已回退 `Rewards` 为 `false`。至此三条「成就态驱动解锁」的路全部走死：

1. 计数器推送进度（410741/410742 = 60）—— 无效
2. `SC_GetDormFormationInfo` 全量填 true —— 无效且卡客户端
3. `SC_CountSection` Achievement 段 Rewards=true —— 无效

**结论：休息室解锁依赖的成就体系本身没有数据源**（战勋/成就只有硬编码骨架）。
在不补齐成就系统的前提下，唯一可行方向是绕开成就判据——
即服务端在 `SC_DormInfo` / `SC_EnterDorm` / 动作列表里直接给「已解锁」，但这需要先抓到
正常解锁态的真实回包作为样本，否则只能靠猜字段。建议先把成就体系按 ISSUE-0006 的方向补齐。

## 本轮的关键突破：成就进度走「计数器」，而我们从来没推过

客户端在登录时发的请求是**空的**：

```
in  MsgCsPlayerCounterSync | { }
```

请求里不带 id 列表，意味着**服务端必须把所有计数器全量推给它**。当前实现是
`PlayerCounterHandler`（3029 行，整段是从 pcap 抄下来的硬编码），只推了 28 条左右，
id 是 `36 / 44 / ...` 这种，**从来不含 410741 / 410742**。

而 `SC_PlayerCounterSync` 的真实语义可以从 pcap 样本反推（这两条是硬编码里就有的真实数据）：

```
PlayerCounter { id=36, watchers=[ { systemId=CounterSystemAchievement(1), uniqueId=72001 } ],
                counter={ id=36, DNGBLDDNGIN=4 } }
```

我核对了 `AchievementDetailData`：**72001 确实是其中一条成就明细**（class=1, num=1）。
`48026` 同样存在（class=1, num=12）。

→ **`watchers[].uniqueId` 就是 `AchievementDetailData.id`，`counter.DNGBLDDNGIN` 是当前进度值。**

所以 1074 的休息室动作要开，需要客户端收到这样的东西：

```
PlayerCounter {
  id = 410741,
  watchers = [ { systemId = CounterSystemAchievement /*=1*/, uniqueId = 410741, focused = true } ],
  counter  = { id = 410741, DNGBLDDNGIN = 60 }   // 该角色当前等级，>= num(20) 即达成
}
```

410742（num=40）同理。若 `class=1` 对应的是「角色等级」，`DNGBLDDNGIN` 填 60 两条就都达成。

### 待编码员确认的三点

1. `PlayerCounter.id` 与 `watchers[].uniqueId` 是否必须相等（pcap 样本里 36≠72001，**不相等**，
   所以 id 可以是任意唯一值，watchers 才是语义）。
2. `counter.DNGBLDDNGIN`（uint64）是不是进度值；若是，`PlayerCounter.Counter.num`（`Params`，
   空消息）就无法承载数值，只能靠它。
3. `class=1` 是否 = 「角色等级」条件类型。若是，410741/410742 的进度就是 `Gun.level`；
   若不是，需要按 `AchievementDetailData.class` 去查对应的计数器 id 空间。

## 建议的下一步（按性价比排序）

1. **（首选）按上面的结构，把 `SC_PlayerCounterSync` 改成「按 `AchievementDetailData` 全量生成」**，
   至少先把所有 `class=1` 且 `num ∈ {20,40,60}` 的条目推出去，`DNGBLDDNGIN` 用角色等级。
   这一步同时能验证「计数器驱动成就」这个假设，成本最低。
2. **补 `SC_GetDormFormationInfo`**：现在回空 map（`AHFNBKINDGB`）。若语义是「位子已解锁」，
   空 map 会让客户端认为一个位都没开。注意这个字段是 `map<uint32,bool>`，**不是等级数据**。
3. **核对 `SC_DormInfo.GDJOKNOBNBM`**：现在填的是家具计数假数据（1103901→273、1105203→545）。
4. 以上都不成立，才考虑在协议层面新增「成就已完成」的表达（当前 proto 没有这个字段）。

## 顺带发现：`MsgCsLoveVow` 未实现

`evidence/2026-12-11-2316/unimpl.txt` 里唯一一条：客户端在好感满级后为 1074 发了
`CS_LoveVow { gunId: 1074 }`，服务端 `HandleLoveVow` 未 override → 包被丢弃。

本轮已补：`LoveHandler.HandleLoveVow` 回显 `SC_LoveVow { gunId, PCPEAMOJPCF = 当前时间戳 }`，
**只回显不落库**。誓约状态是否需要持久化、是否影响休息室动作，尚无证据。

## 验收标准

- 1074 休息室面板：2 个「20 级解锁」动作 + 1 个「40 级解锁」动作可点，无锁定文案
- 换任意角色（例：1017 凛锋）同样成立
- 新抽到的 1 级角色仍然显示锁定（说明判定没被写死成"全解锁"）

## Resolution（编码员交接，待 Windows 验收）

- 基于 WorkBuddy 已验证的测试分支 `1b2d605`，保留其指挥官经验与体力修复。仅在 `CS_PlayerCounterSync` 的原快照末尾补休息室动作相关的成就计数器；没有改登录、奖励、专属成就、誓约、存档表或协议定义。
- 数据来自当前服务器运行时表：`DormFormationData.unlock_type`（字段 14，不是字段 16 的服装 ID）关联 `AchievementDetailData.id`。仓库固定协议把该表字段 2/7 命名为 `Group` / `ConditionNum`；仅处理休息室引用到的 group=1、门槛 20/40/60 项，进度暂按当前账号已拥有角色的实际等级。相同成就只推一次，保留已有计数器；歧义映射跳过，缺表时继续发旧快照。不发全局完成态。
- 代码：`PlayerCounterHandler.cs` 与 `DormAchievementCounters.cs`。用固定版本协议的真实定义生成 C#，辅助测试 8 项通过（含 protobuf 往返、60/1 级、去重、ID 冲突与旧计数器保留）；另外编译了实际 handler，替身仅用于框架/数据库依赖，无编译错误。整仓构建在 Linux 停于只支持 Windows x64 的 `Raphael.Tcp.Tools 2.0.1` 生成器，客户端解锁未验证。
- 仍待验证：客户端是否用这条快照及这个数值解锁动作。本轮不改空的 `SC_GetDormFormationInfo` 或休息室假数据；若新计数器收到了但还锁，先核对这条假设再改别处。

### Windows 验收

1. 拉 `ai/issue-0004-dorm-counters`，运行 `dotnet build NTRSimulator.sln -c Release`，再运行 `dotnet run --project scripts/tests/DormAchievementCounterCheck -c Release`。替换本地测试服务并重登，确认指挥官等级与体力未回归。
2. 在本机日志确认第一次 `SC_PlayerCounterSync` 含 1074 的 410741/410742 watcher，各只出现一次，进度 60。打开休息室，对照检查/熟睡/阅读是否可点。
3. 用一个 1 级角色做反例：其关联 watcher 进度为 1，三个高等级动作仍应锁定。如条件允许，再验证 20/40 档边界。若有 watcher 但动作仍锁，单独记录 UI 与回包结论，不视为通过。
4. 只提交测试 SHA、构建结果、所需字段值和 UI 脱敏摘要，原始日志、数据库快照、账号信息留本机。验收前不合并 main。
