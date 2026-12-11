# 领域笔记 / Domain Notes

> 这个项目已经逆了大半年，下面每一条都是**花时间换来的结论**。
> 动手之前先读完，不要重新验证已经被排除的东西。

---

## 1. RPC 层是怎么接起来的

- 协议定义：`NTRSimulator.Common.Proto/protos/GF2_deobfuscated.proto`（构建时从 NuGet 覆盖）
- 生成物：`NTRSimulator.Common.Proto/tcp/GF2Deobfuscated*.cs`（44 MB，gitignore）
  - 每个功能域一个 `public abstract partial class XxxHandlerBase`
  - 形如 `public virtual void HandleXxx(CS_Xxx request, Connection connection)`，**默认实现是 `throw new NotImplementedException()`**
- 业务实现：`NTRSimulator.GameServer/Handlers/XxxHandler.cs`，`override` 对应方法
- 分发链：`Connection.Run` → `PacketFramer.Read` → `PacketDispatcher.Dispatch` → 反射调 handler
- 异常处理：`NotImplementedException` 被 dispatcher 捕获 → 打一条 warning → **包丢掉，连接不断**
  → 这就是「点了完全没反应」的标准现象。看 `rpc-trace.jsonl` 里 `evt:"unimpl"` 立刻能确认。

**覆盖率（截至 2026-12）**：960 个 RPC，实现了约 180 个（19%）。
实现度高的：登录/大厅、背包、抽卡、邮件、活动、签到（4/4）、商店（游戏内货币）。
基本为空：战斗（`StageStart`/`StageResult`/… 只实现了 `StageRecord` 且是硬编码）、剧情（`Avg`/`Preface`）。

## 2. 登录态

- `PlayerSessionManager`：token = `base64(payload).base64(hmac)`，payload 含 `uid`
- 签名密钥落盘 `%LOCALAPPDATA%\NTRSimulator\session.key`（否则重启后旧 token 全废）
- **验签失败会降级接受**：只要能解出 `uid != 0` 就放行（本地私服，安全性无所谓）。
  这是刻意的，目的是「任何历史 token 都能登录」
- token 来源兼容：`Authorization`（含 `Bearer ` 前缀）、`X-Access-Token`、`Access-Token`、
  `Token`、`X-Token`、query。统一在 `AccountController` 里归一化
- 回包必须回显**归一化后**的 token，否则客户端会把 `Bearer xxx` 原样存下来

**排错口诀**：`auto_login` 返回 HTTP 200 不等于成功，要看 body 里的 `code`
（`10004` = token 无效）。只看 HTTP 状态会误判成「客户端没发请求」。

## 3. 活动档期

- 官方档期在客户端表 `ActivityListData`（602 行，`f4=openTime` `f5=closeTime`，Unix 秒）
  时间跨度 2023-10 ~ 2026-12，**这就是官服的真实档期**，不需要联网抓
- 服务端由 `ActivityScheduleService` 驱动，配置文件 `app/activity.json`：

```json
{ "mode": "always", "anchor": "2024-07-20", "rollingDays": 21, "ids": [] }
```

| mode | 行为 |
|---|---|
| `always` | 全部长期开放（默认） |
| `live` | 严格按表里的官方档期（已结束的就关着） |
| `shift` + `anchor` | 把整批活动平移到锚点日期 |
| `rolling` + `rollingDays` | 按顺序轮换，每 N 天换一批 |

`ids` 可以只放某几个活动 id，用来「回顾特定一期」。改 json **不用重启**，下次请求生效。
- ⚠️ 时间只决定「显示/入口」。活动内部的兑换、进度、关卡是另一套 RPC，
  没实现的话点进去就是空的。**不要把「活动空白」当成时间问题。**

## 4. 邮件

- 文案不在服务端：`MailTempData`(326 行) 只存 **langId**，
  实际标题/正文要去 `LangPackageTableCnData`(53.9 万行) 按 id 取
- 已导出 `app/mail_templates.json`（生成脚本 `gen_mail_templates.py`，在运行目录）
- `MailHandler` 惰性加载这个 json，取最新 80 封下发，正文 `{0}` 替换成账号名前缀
- ⚠️ 邮件的已读/删除/领取状态**还在内存里**（静态集合），重启服务端会回滚成未读。
  想持久化就加 `MailEntity`，这是已知待办
- 附件发放：真正写 `Items` 并推 `SC_UpdateItem`，不是只翻标志位

## 5. 抽卡

- 概率来自 `GachaData`（5★率 / 4★率 / UP 角色），不再硬编码某个角色 id
- 保底用 `SsrTimes`（70）在内存里计数：`PullsSinceFiveStar` + `PityLock`
- 5★ 命中后 50% 出 UP
- **必须去重**：抽之前查 `OwnedGunIds()`，已拥有的角色不再发解锁包，
  否则客户端会重播获得动画、并且图鉴里同一角色出现独立格子
- ⚠️ 客户端有个雷：**不要在一次回包里塞几百条 repeated 记录**。
  曾经回了 200 条 `Guarantee`，客户端直接 `ArgumentException: Key already exists in map`
  （`EIICLAPKGGK[T].AIBANLGPMHI`）。能只发一条就只发一条
- `GachaList` 未实现（配置表里有 312 个池），所以「卡池列表只剩三个」是这个原因

## 6. 商城有两套数据，别混

| 表 | 行数 | 性质 | 协议 |
|---|---|---|---|
| `StoreGoodData` | 3407 | 游戏内货币货架（信用兑换/易物所） | `CS_StoreBuy` / `CS_StoreBatchBuy`（**已实现**，不扣货币） |
| `StorePayData` | 753 | 现金商品（含「晶钥合约·月」等中文名） | **游戏协议里没有下单 rpc**，走 SDK 支付页 |

所以「点现金商品没反应」是设计如此，不是 bug。要支持就得自己造一个「模拟支付成功」
→ 从 `StoreCashRewardData` 发奖的链路，属于新功能。

## 7. 角色 / 心智螺旋（当前最大的坑）

`Guns` 表（每账号 70 行）里和螺旋相关的列：
`TalentTree`(map<uint64,uint32>)、`GunTalentConsume`、`PrivateTalentSkillItems`、
`PublicTalentSkillItems`、`PublicTalentSkillItemsUid`、`IsAllTalentUnlock`、
`IsGetPublicTalentSkillItem`、`AuthLevel`、`Level`、`Grade`、`GunClass`。

- 位键配置：`TalentKeyData` 703 行，每个角色有 6 条 `TalentKeyType == 1` 的位键
  （如 1074 → 207401~207406），`f9` 是 repeated 的 GunId
- 位键升级协议：`CS_GunTalentLvUp { talent_id: uint32, group_id: uint64 }`
  → **`talent_tree` 的 key 是 64 位 group_id**，不是位键 id
- 领取协议：`CS_GetGunPublicSkillItem { gunId }` → `SC_GetGunPublicSkillItem`
- ❗**未解决**：客户端渲染前到底在比哪个字段。数据已经排除「空」的可能——
  70 个角色的 `TalentTree` 都有 6 个键、值都是 1，领取也真的写进了 `PublicTalentSkillItems`，
  但界面依旧锁。剩下三个候选，详见 `issues/ISSUE-0001`：
  1. `Gun.details.public_skill_items`（field 8）：`ProtoExtensions` **从来没填过** `details_`，
     而 `PublicSkillItem` 自带 `locked` 状态位 → 界面很可能读这个
  2. `auth_level`（field 40）：全项目恒 0，而 0 恰好对应文案里的「升至 **1** 级」
  3. `group_id` 编码（`gunId<<32|talentKeyId` 只是推断值）
- 已排除：与人形等级无关（70 个角色全是 60 级 / 6 破）；与登录态无关
- 客户端那句「人形升至N级」是 langId **15408** 的文案（`LangPackageTableCnData`），
  是「节点缺失/未解锁」的兜底显示，不代表真实等级判断
- 曾经犯过的错：为了让图标变亮，把所有位键槽预填满 + `IsGetPublicTalentSkillItem = true`
  → 客户端认为「已领取」，按钮直接变死。**不要为了让 UI 好看而无条件置标志位**

### 7.1 「等级变化没通知到其它系统」其实是误解

用户会这样描述：「角色 60 级了，但螺旋 / 休息室还按 1 级算，是不是系统之间没联动？」

**GF2 客户端没有服务端事件总线。** 所有解锁判定都在客户端本地完成，依据只有：

1. 客户端自己的配置表（`GunData.unlock_hint`、`TalentKeyData`、`DormActionarrayData.condition_affection` …）
2. 登录/请求时拿到的**角色快照**（`Gun` 消息里的 `level`、`grade`、`auth_level`、`love`、`talent_tree` …）

所以服务端「通知不到」的现象，实际成因只有两种：

- 快照里**该给的字段没给**（空数组、0、缺 message）→ 客户端按「未解锁」兜底
- 给了但**语义不对**（编码、单位、id 空间）→ 客户端当成不认识的数据

这条结论对每个「解锁类」bug 都适用：**不要找事件，去找字段。**

由此还可以推出一个通用排查顺序：

```
① 现象是「灰的/点不动」？
② rpc.txt 里有没有对应请求？
   没有 → 客户端渲染阶段就拦了 → 查快照字段（本条）
   有但 unimpl → 实现 handler
   有且回包了 → 对比回包字段与表配置，通常是 id/枚举对不上
```

好感度那边是另一种情况：整条链路（23 个 RPC）都没实现，属于「功能不存在」而不是「联动坏了」，
见 `issues/ISSUE-0003`。

### 7.2 成就/解锁类判定：真正的数据源是 `SC_PlayerCounterSync`

休息室动作、成就奖励、指南任务、战令这些**都走同一套「玩家计数器」**，而不是各自独立的字段：

```
客户端发 CS_PlayerCounterSync { }          // 注意：请求体是空的，不带 id 列表
服务端回 SC_PlayerCounterSync {
  counters: [ {
    id: <任意唯一值>,
    watchers: [ { systemId: CounterSystemAchievement(1), uniqueId: <成就明细 id>, focused } ],
    counter:  { id: ..., DNGBLDDNGIN: <当前进度值> }
  } ]
}
```

判定依据（pcap 真实样本 + 表交叉验证，2026-12-11）：

- `watchers[].uniqueId` = `AchievementDetailData.id`。样本里 `uniqueId=72001`，而 72001 确实是
  `AchievementDetailData` 的一行（class=1）
- `PlayerCounter.id` 与 `uniqueId` **不必相等**（样本里 36 ≠ 72001）
- `counter.num` 的类型 `PlayerCounter.Params` 是**空 message**，装不了数值；
  能装进度的是 `DNGBLDDNGIN`（uint64）

`PlayerCounterHandler` 目前是 3029 行从 pcap 抄来的硬编码，只推 28 条左右，
**一个成就 id 都没覆盖**。所以任何「按成就解锁」的功能都会永远锁着，
而客户端也不会报错——它只是拿不到进度。

休息室场景的完整链条和导出的映射表：
`DormFormationData.unlock_type → AchievementDetailData.id → SC_PlayerCounterSync`
见 `issues/ISSUE-0004` 与 `reference/dorm-unlock-map.csv`（`scripts/dorm-unlock-map.py` 生成）。

## 8. 表格式速查

```
[4 字节头][f1 = 表 id (varint)][f2 = 版本 (varint)][f1 = 行 (message)] × N
```
表头和行都用 field 1。取行 = 所有 `field1 + wire2`。工具：`scripts/pbdump.py`。
字段号→字段名：`table_protos/GF2_table_deobfuscated.proto`。

## 9. 已经被踩过的客户端雷区

| 现象 | 原因 |
|---|---|
| 进游戏反复「重新连接」 | 收到无法映射 proto 的 raw msg id（如 10650）时抛异常冒到连接循环外。已改成返回 null + 丢弃 |
| `Key already exists in map` | 一次回包里 repeated 字段有重复 key |
| 获得动画重复播 / 图鉴重复格 | 对已拥有角色仍下发解锁包 |
| 退出某页面后「变新手」 | `SC_SystemUnlocks` 的 `version` 比客户端表版本旧、且缺 `system_time` → 被当作未解锁快照。已对齐版本并补时间 |
| 数据库 55432 连不上 | `pgdata\postmaster.pid` 残留死 PID，`pg_ctl status` 误判「已在运行」 |

## 10. 沙箱/自动化注意

- 这台机器上 AI 的 bash 沙箱会拦截 postgres 的第二次 fork（表现成假崩溃 exit 5），
  所以**不要**在沙箱里长期跑服务端；验证完就停，让用户双击快捷方式
- 服务端日志是 UTF-16LE，`grep` 之前必须 `iconv`
- `psql` 必须 `export PAGER=cat`，否则分页器挂住
- publish 前必须停掉 `NTRSimulator.exe`，否则 dll 被占用写不进去
