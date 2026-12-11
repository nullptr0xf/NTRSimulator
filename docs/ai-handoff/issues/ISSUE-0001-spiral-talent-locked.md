---
id: ISSUE-0001
title: 心智螺旋（位键调控）页锁定在「人形升至1级」，节点不可点、领取无响应
status: open
severity: major
area: talent
created: 2026-12-11
updated: 2026-12-11
evidence: evidence/2026-12-11-1952
branch:
---

## 现象

1. 人形 → 选任一角色（例：1074）→ 心智螺旋 / 位键调控
2. 页面所有节点是灰的，按钮文案是「**人形升至1级**」（角色实际 60 级 / 6 破）
3. 点节点、点领取，客户端**没有任何反应**（不飘字、不刷新、不报错）

历史版本还有另一个表现：点击「领取」时服务端确实收到了包但没实现，包被丢弃
（`MsgCsGetGunPublicSkillItem` / `HandleGetGunPublicSkillItem is not implemented`）。

**2026-12-11 19:5x 用户复测**：现象不变，并补充了一个关键判断——
「角色等级事件没有通知到其它系统，涉及心智螺旋、休息室动作的解锁」。
本 issue 据此新增了两条可验证假设（见「关键未知」H1/H2）。

## 复现步骤

1. 登录 → 人形 → 1074 → 心智螺旋
2. 观察节点状态与按钮文案
3. 点击任意节点 / 领取按钮
4. 看 `app/rpc-trace.jsonl` 是否有对应 `dir:"in"` 记录

## 预期

- 节点按角色等级/突破解锁，可点亮、可升级
- 领取公共位键能拿到东西（或明确提示已领完）

## 已确认的证据

服务端确实收到过领取请求（历史日志，`applog.txt`）：

```
19:01:08 INF Received sequenced packet raw msg id 11096, resolved msg id MsgCsGetGunPublicSkillItem
19:01:08 INF Receiving IMessage(s):
         MsgCsGetGunPublicSkillItem: { "gunId": 1074 }
19:01:08 WRN Handler GunHandler.HandleGetGunPublicSkillItem was called for MsgCsGetGunPublicSkillItem but is not implemented
19:01:08 WRN System.NotImplementedException
```

数据库当前状态（`evidence/2026-12-11-1942/db.txt`，账号 34）：

```
 GunId | Level | Grade | AuthLevel | IsAllTalentUnlock | IsGetPublicTalentSkillItem | PrivateTalentSkillItems | PublicTalentSkillItems | TalentTree
  1001 |    60 |     6 |         0 | t                 | f                          | {200101,200102,200103}  | {0,0,0}                | {"4299262463397":1, ...共 6 个}
  1008 |    60 |     6 |         0 | t                 | f                          | {200801,200802,200803}  | {0,0,0}                | {"4329327235169":1, ...共 6 个}
```

把 `TalentTree` 的键解出来（`4299262463397 >> 32 = 1001`，`& 0xFFFFFFFF = 200101`）：

```
key = (gunId << 32) | talentKeyId        <- 这正是当前生成的编码
```

所以**「TalentTree 是空的」这个假设已经被数据否掉了**：6 个节点都在、值都是 1、私有槽也已填 3 个，
但客户端**依然**显示「人形升至1级」。说明问题不在「有没有数据」，而在**键的语义或另外某个字段**。

配置表 `TalentKeyData`（703 行）里 1074 的 6 个位键：

```
207401 207402 207403 207404 207405 207406   (TalentKeyType=1, f9=GunId repeated 含 1074)
```

### 2026-12-11 19:52 追加证据

`evidence/2026-12-11-1952/rpc.txt` —— **这次点领取，服务端确实收到了**：

```
19:43:59.932 in  MsgCsPublicTalentSkillItems  CS_PublicTalentSkillItems  body={ }
19:43:59.978 out MsgScPublicTalentSkillItems  SC_PublicTalentSkillItems  body={ "publicSkillItems":
                [ { "id": "1801439868967135788", "stcId": 207404, "gunId": 1074 } ] }
```

紧接着的 `SC_Guns` 里，1074 变成了：

```json
{ "id": 1074, "level": 60, "privateTalentSkillItems": [207401,207402,207403],
  "publicTalentSkillItems": [207404, 0, 0],
  "publicTalentSkillItemsUid": ["1801439868967135788", "0", "0"],
  "talentTree": { "4612795083305":1, ... 共 6 个 },
  "isAllTalnetUnlock": true, "love": { "KFIAKLNJHMB": 1 } }
```

**结论：领取逻辑其实生效了**（第 1 个公共槽被填成 207404，实例 uid 也回写了），
但界面还是「锁 + 点不动」。所以「领取没反应」不是服务端丢包，而是**客户端不肯把状态刷新出来**。

`SC_Guns` 里有、但从没被填过的两个字段：

| 字段 | 当前值 | 说明 |
|---|---|---|
| `details_.public_skill_items`（Gun.Details 内，field 8） | **空** | `ProtoExtensions.ToProtoGunCharacter` 根本没填 `details_` |
| `auth_level`（Gun field 40） | **0** | 全项目没有任何地方让它非 0 |

## 已排除（不要再查）

- **不是角色等级问题**：70 个角色全部 60 级 / 6 破，独立于本现象
- **不是登录态 / 权限问题**：同一会话其他功能（抽卡、邮件、签到）正常
- **不是「领取接口没实现」**：`HandleGetGunPublicSkillItem` 已实现并回 `SC_GetGunPublicSkillItem`
- **不是「标志位没置」**：曾经无条件置 `IsGetPublicTalentSkillItem=true` + 预填满 3 个公共槽，
  反而让按钮彻底变死（客户端认为已领取）。现已回退成「留空待领取」
- **不是「TalentTree 为空」**：库里 70 个角色都已有 6 个节点（见上），仍是锁定态
- **不是「人形升至N级」这句文案在判等级**：它是 langId 15408，客户端在**节点数据不匹配**时的兜底文案

## 线索

- 节点数据存在 `Guns.TalentTree`：`map<uint64, uint32>`（key=group_id, value=节点等级）
- 升级协议：`CS_GunTalentLvUp { talent_id: uint32, group_id: uint64 }`
  → **key 是 64 位 group_id，不是 talent_id**
- 当前实现（`GunHandler.EnsureTalentSlots` / `TalentGroupKey`）用的是
  `(ulong)gunId << 32 | talentKeyId`，**这是推断值，未证实**
- 领取：`CS_GetGunPublicSkillItem { gunId }`，回 `SC_GetGunPublicSkillItem`
- 位键池：`PublicTalentHandler` 按角色位键生成

## 关键未知（本 issue 的卡点）

**客户端渲染前到底在比哪个字段。** 已排除「数据为空」，剩下三个候选，按可能性排序：

### H1（最可能）：`Gun.Details.PublicSkillItems` 从未填过

`Gun.details_`（field 30）里有一个 `repeated PublicSkillItem public_skill_items = 8`，
而 `PublicSkillItem` 带着 `locked` / `MDFIDAFPBJN` 两个状态位：

```protobuf
message PublicSkillItem { uint64 id=1; uint32 stc_id=2; uint32 gun_id=3; uint64 locked=4; bool MDFIDAFPBJN=5; }
```

`ProtoExtensions.ToProtoGunCharacter` 只填了 `public_talent_skill_items`（纯 id 数组），
**`details_.public_skill_items` 一个都没填**。螺旋界面很可能读的是后者（带 locked 状态的完整对象），
拿不到就退回「节点数据不匹配」的兜底文案「人形升至1级」。

验证方式：把 `public_talent_skill_items` 里每个 id 同步构造一个
`PublicSkillItem { Id = 实例uid, StcId = keyId, GunId = gunId, Locked = 0 }` 塞进 `details_.public_skill_items`，
重登看节点是否亮起。**单变量改动，一次就能定性。**

### H2：`auth_level`（Gun field 40）恒为 0

全项目只有三处写它，全是 `AuthLevel = 0`（`GunService`、`GachaHandler`）；
没有任何 RPC 能提升它，也没有对应的表定义上限。若客户端把「人形升至X级」的 X 读成
`auth_level + 1`，那么 `0` 正好显示成「升至 **1** 级」——和用户看到的数字完全吻合。

**已布置对照实验（2026-12-11 19:53）**，数据库当前状态：

```
 AccountUid | GunId | Level | AuthLevel
------------+-------+-------+-----------
         34 |  1017 |    60 |         0     <- 对照组
         34 |  1074 |    60 |         1     <- 实验组
```

用户重登后打开这两个角色的螺旋页：

- 1074 文案变成「升至2级」/ 节点解锁，而 1017 仍是「升至1级」→ **确认是 auth_level**
- 两个都还是「升至1级」→ 排除 H2，回到 H1
- 两个都不显示数字了（报错/空白）→ 说明 auth_level 有别的语义，记录并回滚

回滚 SQL（实验完必须执行，避免脏数据混进下一份证据）：

```sql
update "Guns" set "AuthLevel" = 0 where "AccountUid" = 34 and "GunId" = 1074;
```

### H3：`group_id` 编码仍然不对

见下方候选列表。只有在 H1/H2 都排除后才值得再试。

候选（按可能性排序）：

1. `(ulong)gunId << 32 | talentKeyId` ← 当前实现，UI 仍锁定
2. `(ulong)gunId << 32 | slotIndex(1..6)`
3. `位键实例 uid`（`PublicTalentSkillItemsUid` 里那个值）
4. 纯 `talentKeyId`（32 位，高位 0）
5. `(ulong)talentGroupId << 32 | talentKeyId`（`TalentGroupData`/`StspTalent*` 表里还有别的分组维度）

## 验收标准

- [ ] 打开页面，节点不再显示「人形升至1级」，且能看出解锁状态
- [ ] 点击节点，`rpc-trace.jsonl` 出现 `MsgCsGunTalentLvUp`，且 `group_id` 与库里 `TalentTree` 的 key 对得上
- [ ] 领取按钮点击后不报错，公共位键槽按预期填充
- [ ] 重登后状态保持（写库，不依赖内存）

## 给采集员的请求

**第一步（已经在库里布好，只等用户重登）**：H2 对照实验。

用户重登后，分别打开 **1074**（AuthLevel=1）和 **1017**（AuthLevel=0）的螺旋页，
只回答一个问题：**两个页面上的数字/状态是不是一样？**

- 不一样 → 把 1074 的截图/文案变化写进本 issue，然后执行回滚 SQL
- 一样 → 立即执行回滚 SQL，转去验证 H1

修好后的第二件事是**让用户点一次节点**，把 `rpc-trace.jsonl` 里这条贴回本 issue：

```json
{"evt":"rpc","msg":"MsgCsGunTalentLvUp","body":"{ \"talentId\": ..., \"groupId\": ... }"}
```

有了真实 `groupId` 就能一次对齐，不用再猜。

---

## Resolution（编码员填）

- 根因：
- 改动文件：
- 我能证明的：
- 需要实测验证的：
