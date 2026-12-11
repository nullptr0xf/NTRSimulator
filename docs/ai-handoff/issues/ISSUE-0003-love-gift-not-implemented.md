---
id: ISSUE-0003
title: 好感度（Love）链路整条未实现：送礼物无反应、等级永远 1、休息室动作与剧情不解锁
status: in-progress
severity: major
area: love
created: 2026-12-11
updated: 2026-12-11
evidence: evidence/2026-12-11-1952
branch: ai/issue-0003-love-gift
---

## 现象

用户原话：「好感度似乎也没法赠送礼物解锁」，并且把「休息室动作的解锁」和心智螺旋一起归为
「角色等级/状态没有通知到其它系统」。

具体观察：

1. 角色页 → 好感度 → 选礼物 → 赠送：点确认**没有反应**（不扣道具、不飘字、不涨数值）
2. 好感度等级长期停在 **1**（角色已 60 级 / 6 破）
3. 休息室（宿舍/Barrack）里角色的动作、互动、语音停在初始那几个
4. 部分依赖好感度的剧情（`LoveDiary` / `LoveAvg` / `LoveEvent`）无法推进

## 复现步骤

1. 登录 → 人形 → 任一角色 → 好感度页
2. 选任意礼物 → 赠送 → 确认
3. 观察礼物数量、好感度条、`app/rpc-trace.jsonl`

## 预期

官服行为：**扣礼物 → 加好感经验 → 经验满则升级 → 推送升级 → 解锁该等级的内容**。

## 已确认的证据

### 1. 数据库里好感度从未被写过

`evidence/2026-12-11-1952/db.txt`：

```
 LoveLevel | LoveExp | AuthLevel | count
-----------+---------+-----------+-------
         1 |       0 |         0 |    69
         1 |       0 |         1 |     1     <- 本轮螺旋实验，见 ISSUE-0001
```

70 个角色全部 `LoveLevel=1, LoveExp=0`。等级默认为 1 是**结构默认值**，不是「玩到 1 级」。

### 2. 登录快照里只有等级、没有经验

`SC_Guns` 实际下发（`rpc-trace.jsonl`，`evt=out`）：

```json
{ "id": 1074, "level": 60, "grade": 6, "love": { "KFIAKLNJHMB": 1 }, ... }
```

`Gun.love` 是 `LoungeChatMessage { KFIAKLNJHMB = level, ABOJJOJODME = exp }`。
`exp=0` 被 protobuf 省略成缺省值，所以看起来只有等级。
**服务端唯一的好感度数据源就是这两个字段**，除此之外没有任何 Love 表落库。

### 3. 好感度相关的 RPC 一条都没实现

`docs/ai-handoff/RPC-GAP.md`（由 `scripts/rpc-gap.py` 从 proto 生成，960 个 CS_* 中缺 772）：

```
MsgCsLoveSendGift                       CS_LoveSendGift          <- 送礼物
MsgCsLoveUpgradeDirectly                CS_LoveUpgradeDirectly   <- 直接升级
MsgCsLoveSendEventGift                  CS_LoveSendEventGift     <- 剧情事件送礼
MsgCsLoveVow                            CS_LoveVow               <- 誓约
MsgCsDormSetLove                        CS_DormSetLove           <- 设置休息室好感
MsgCsDormGetCharacterReward             CS_DormGetCharacterReward
MsgCsLobbyClaimSingleLove               CS_LobbyClaimSingleLove  <- 单个领取
MsgCsLobbyClaimAllLove                  CS_LobbyClaimAllLove     <- 一键领取
MsgCsLobbyClaimLevelReward              CS_LobbyClaimLevelReward
MsgCsUseGiftPick                        CS_UseGiftPick           <- 礼物选择
MsgCsUseCustomizedGift                  CS_UseCustomizedGift     <- 自制礼物
MsgCsLobbyDishGift                      CS_LobbyDishGift         <- 料理送礼
MsgCsLobbyHandmadeGiftUse / MayUse / CommonUse / WordsCheck
MsgCsGunLoveTalentSkillItemBelong        CS_GunLoveTalentSkillItemBelong
```

### 4. 本轮采集里没有送礼物请求

`evidence/2026-12-11-1952/unimpl.txt` 只有一句「No unimplemented RPC was hit」。
说明用户这轮**没有真正点到发送那一步**，或者客户端在渲染阶段就拦住了。
下一次实测时请务必点到底，看 `rpc.txt` 里有没有 `MsgCsLoveSendGift`：

```bash
grep -n "LoveSendGift\|LoveUpgrade\|DormSetLove" docs/ai-handoff/evidence/<ts>/rpc.txt
```

- 有 → 服务端 `NotImplementedException`，按下面实现即可
- 没有 → 客户端在 UI 层拦截（礼物不可送/已满级），需要先修快照字段

## 配置表数据（可直接拿来实现，不用再逆向）

`Resources/Tables/*.bytes`，用 `python scripts/pbdump.py <table>.bytes` 可读。

**LoveLevelData（9 行）—— 好感 1→9 级，每级升级所需经验：**

| 等级 | 升级所需 exp | 关联 event |
|---|---|---|
| 1 → 2 | 840 | 101 |
| 2 → 3 | 2800 | 102 |
| 3 → 4 | 6720 | 103 |
| 4 → 5 | 12600 | 104 |
| 5 → 6 | 13300 | 201 |
| 6 → 7 | 14700 | 202 |
| 7 → 8 | 17500 | 203 |
| 8 → 9 | 41500 | 9999 |
| 9 | —（满级） | — |

字段映射：`KFIAKLNJHMB(1)=level, ABOJJOJODME(2)=needExp, event_id(3)`。

**LoveGiftData（44 行）—— 礼物 → 好感经验：**

```
item_id=300003 → exp 40    item_id=300004 → exp 60    item_id=300005 → exp 100
item_id=300006 → exp 100   item_id=300007 → exp 100   item_id=300008 → exp 60
...（共 44 种，字段 1=item_id，字段 3=ABOJJOJODME=加的好感经验）
```

**LoveGiftSpecialData（70 行，每角色一行）/ LoveSpecData（350 行）**：
角色专属礼物与额外加成，第一版可以先忽略，只按 `LoveGiftData` 统一换算。

**一个角色的总成本**：1→9 级合计 `840+2800+6720+12600+13300+14700+17500+41500 = 109 960` exp，
按 100 exp/份算约 1100 份礼物。私服应该直接把礼物道具刷到 9999（`/inventory addall` 已覆盖）。

## 线索（实现规格）

### 数据模型

`Guns` 表已有 `LoveLevel` / `LoveExp` 两列，**不用新建表**。
如果要支持「已领取的等级奖励」，再加一列 `LoveClaimedLevels jsonb`（int 数组）。

### 协议

```
CS_LoveSendGift { gun_id: uint32, MLDDFFDLNHD: map<uint32,uint32> }   // 礼物 itemId -> 数量
SC_LoveSendGift { gun_id: uint32, JLHFICPMAEI: uint32, FDKIHAPHHPD: uint32, JKGBIKEDACK: int64 }
SC_LoveLevelUpdate { gun_id: uint32, JLHFICPMAEI: uint32, FDKIHAPHHPD: uint32 }
```

`JLHFICPMAEI` / `FDKIHAPHHPD` 在 `Gun.love` 里分别对应 level / exp（对照 `ProtoExtensions.ToProtoGunCharacter`），
所以回包照这两个字段填成升级后的值即可。

### 服务端流程

```
HandleLoveSendGift(request, conn):
    foreach (itemId, count) in request.MLDDFFDLNHD:
        check Items[itemId].Count >= count        # 不够就整体拒绝，回不到账
    foreach (itemId, count) in request.MLDDFFDLNHD:
        exp += LoveGiftData[itemId].exp * count
        Items[itemId].Count -= count
    while gun.LoveLevel < 9 and gun.LoveExp + exp >= LoveLevelData[gun.LoveLevel].needExp:
        exp -= needExp; gun.LoveLevel++
    gun.LoveExp += exp
    db.SaveChanges()
    conn.Send(SC_LoveSendGift { gunId, level, exp, now })
    if levelChanged: conn.Send(SC_LoveLevelUpdate { gunId, level, exp })
    conn.Send(SC_UpdateItem { ... })              # 客户端要看到礼物减少
```

**注意推送顺序**：`SC_LoveSendGift` 先到（界面结算飘字），`SC_LoveLevelUpdate` 后到（触发升级演出）。
反过来会让升级动画拿不到新等级。

### 休息室联动

`SC_DormInfo` 目前是**硬编码假数据**（`DormHandler.HandleDormInfo`：10 个角色写死、
好感度写死 273/545），和真实存档完全无关。好感度一旦能涨，这里必须改成读库：

- `NOMHELOJFLJ.PIOFFPPPEPK`：`map<gunId, IIAPLDFGPNF { OFOAKMGLEPL=gunId, PPMIBJEJABD=? }>`
  → 当前写的是「装扮/场景 id」，应改成该角色当前穿戴的装扮（`Guns.CostumeId`）
- `NOMHELOJFLJ.KBCJNGDOGKJ`：当前选中的角色，写死 1032，应读玩家最后选择
- `SC_DormInfo.GDJOKNOBNBM`：`map<uint32,uint32>`，当前写死 `{1103901:273, ...}`
  → 疑似「场景/家具 id → 好感度进度」，需要重新实测确认语义

`DormActionarrayData`（16 行）里有 `condition_affection(18)` 字段，
但当前表里全为 0 —— 说明**动作解锁不直接看这个字段**，
更可能是看 `LoveSpecData` / `LoveLevelData` 的等级门槛。
这一点要等好感度能升到 2 级之后实测：动作变多 = 假设成立。

## 已排除

- **不是「礼物道具不够」**：`Items` 里 9080 种物品全部 9999（`DefaultItemCount`），
  本轮 `db.txt` 的 `gift items owned` 段可直接核对
- **不是「好感度有独立存档表没写」**：数据库里没有任何 Love 表，只有 `Guns.LoveLevel/LoveExp`
- **不是「客户端没这个界面」**：界面能打开、礼物能选，只是提交后无反馈

## 验收标准

- [ ] 送 1 个 300005（+100 exp），`LoveExp` 从 0 变 100，礼物数量 -1
- [ ] 连送到 840，`LoveLevel` 变 2，`SC_LoveLevelUpdate` 出现在 `rpc-trace.jsonl`
- [ ] 重登后等级仍是 2（写库，不靠内存）
- [ ] 好感 2 级后，休息室里该角色多出至少一个动作/互动（用来验证联动）
- [ ] 满级（9）后再送，服务端不报错、不吞礼物

## 给采集员的请求

编码员交付后，实测流程：

1. 进好感度页 → 送 1 个礼物 → 立刻看 `rpc-trace.jsonl` 有没有 `MsgCsLoveSendGift`
2. 有请求但没变化 → 服务端算错，贴 `evt=out` 那行
3. 连送到升级 → 看有没有 `MsgScLoveLevelUpdate`
4. 重登 → 查 `db.txt` 的 `guns love/auth` 段

---

## Resolution（编码员交接，待 Windows 实测）

- 已实现范围：仅普通送礼 `CS_LoveSendGift`。由 `LoveGiftData` 取加成、`LoveLevelData` 取升阶门槛；先检查账号拥有该人形、礼物 ID、数量及库存，再在同一 PostgreSQL 事务中扣库存并写入现有 `Guns.LoveLevel/LoveExp`。无需新迁移；重登沿用已有 `SC_Guns` 快照。
- 成功后同一批按 `SC_LoveSendGift → SC_LoveLevelUpdate（仅升级时）→ SC_UpdateItem` 顺序发送。物品更新发剩余数量。等级上限取配置表最高等级；到达上限时经验置 0，已满级的请求整体拒绝，不扣库存。跨到满级的同一批礼物全部消耗，超出部分不保留。专属加成、剧情礼物、奖励领取、休息室假快照仍未改。
- 代码：`NTRSimulator.GameServer/Handlers/LoveHandler.cs`、`NTRSimulator.GameServer/Services/LoveProgression.cs`。回包字段语义及第四字段使用 Unix 秒来自目前协议与交接推断，**未用客户端抓包交叉确认**。
- 云端验证：`dotnet run --project scripts/tests/LoveProgressionCheck -c Release` 的 11 项通过。使用仓库固定版本的消息定义生成 C#，配合最小临时 handler 基类做针对性编译（0 错误），检查了 handler 映射和 EF Core 的账号过滤 SQL 翻译，没有连接数据库。
- 完整构建：云端 Linux 在项目的 `Raphael.Tcp.Tools 2.0.1` 协议生成步骤停止（该包仅带 Windows x64 的可执行文件）。**没有在此分支跑通整仓构建**，不改项目依赖或生成工具；由 Windows 端完成正式编译和 TCP/PostgreSQL/UI 联调。

### Windows 采集员验收

1. 拉 `ai/issue-0003-love-gift`。按现有流程执行 `dotnet build NTRSimulator.sln -c Release`，然后用本地测试数据库和新构建的服务端启动；不需要迁移新表。测试角色先确认 1 级、0 经验，礼物数量已记下。
2. 点「好感度 → 赠送」并确认单个礼物 300005。期待 `MsgCsLoveSendGift` 入站、`MsgScLoveSendGift` 和 `MsgScUpdateItem` 出站；经验 100，库存少 1。若仍然没有入站，记录 UI 截止在哪一步，不把它当服务端已收到。
3. 再赠 7 个 300005 和 1 个 300003：总经验恰好 840，期待 2 级、0 级内经验。检查 `MsgScLoveSendGift → MsgScLoveLevelUpdate → MsgScUpdateItem` 的顺序；记录客户端是否展示升级。退出再登录，核对 `SC_Guns` 与数据库仍为 2 级、0 经验，库存也未回滚。
4. 用测试存档验证两种拒绝：库存不足（不变化，`SC_ReportError`），以及等级已满后再送（不扣礼物且不报 handler 异常）。如客户端不发这类请求，标为「未验证」，不用造流量。休息室若没增加动作，单独记录，不阻塞这次普通送礼验证。
5. 交接只放必要且脱敏的 RPC 名称、字段值和构建结论。**这个 fork 是公开的**，不要提交完整客户端/服务端日志、数据库导出、邮箱、令牌或连接信息。确认通过前，不合并 `main`，不关 ISSUE-0003。

### 2026-12-11 21:01 追加：休息室动作仍锁定

- 用户实测：OTs-14（1074）已 60 级，休息室动作里「检查 / 熟睡 / 阅读」仍显示锁，提示「OTs-14升级至20解锁」。
- 证据：`DormFormationData` 中 1074 的 107403/107404 带 `unlock_type=410741`，107405 带 `410742`；
  `AchievementDetailData` 中 410741/410742 均为 group=1、`condition_num=20/40`。
- 根因：`SC_Login.User.AchievementLevel` 写死为 `16843009`（`0x01010101`，四个成就组都是 1 级），
  `AchievementNum` 也与实际等级无关；客户端拿它判成就门槛，所以角色 60 级仍被当成 20/40 级成就未完成。
- 本轮改动：`LoginHandler.cs` 把 `AchievementLevel` 改成 `0x32323232`（四组成就各 50 级）。
  `AchievementNum` 保持原值不动；只动登录快照，不动 `SC_DormInfo` 假数据。
- 我能证明的：本地表数据 + 当前 `rpc-trace.jsonl` 的登录包字段一致；`dotnet build NTRSimulator.sln -c Release` 为 **0 error**。
- 需要实测验证的：重登后同一角色休息室动作是否解锁；若仍锁，下一步应查 `SC_Achievement` 是否存在独立完成状态包。
