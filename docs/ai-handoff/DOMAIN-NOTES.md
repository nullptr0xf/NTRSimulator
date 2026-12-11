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
- ❗**未解决**：`group_id` 的真实编码方式还没确认。试过 `gunId<<32|talentKeyId`，
  页面仍显示锁定文案「人形升至1级」。候选还有：`gunId<<32|槽位(1..6)`、位键实例 uid、
  纯 `talentKeyId`。**下次要拿到客户端点节点时真实发的 groupId**（`rpc-trace` 里会有）
- 已排除：与人形等级无关（70 个角色全是 60 级 / 6 破）；与登录态无关
- 客户端那句「人形升至N级」是 langId **15408** 的文案（`LangPackageTableCnData`），
  是「节点缺失/未解锁」的兜底显示，不代表真实等级判断
- 曾经犯过的错：为了让图标变亮，把所有位键槽预填满 + `IsGetPublicTalentSkillItem = true`
  → 客户端认为「已领取」，按钮直接变死。**不要为了让 UI 好看而无条件置标志位**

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
