---
id: ISSUE-0001
title: 心智螺旋（位键调控）页锁定在「人形升至1级」，节点不可点、领取无响应
status: open
severity: major
area: talent
created: 2026-12-11
updated: 2026-12-11
evidence: evidence/2026-12-11-1935
branch:
---

## 现象

1. 人形 → 选任一角色（例：1074）→ 心智螺旋 / 位键调控
2. 页面所有节点是灰的，按钮文案是「**人形升至1级**」（角色实际 60 级 / 6 破）
3. 点节点、点领取，客户端**没有任何反应**（不飘字、不刷新、不报错）

历史版本还有另一个表现：点击「领取」时服务端确实收到了包但没实现，包被丢弃
（`MsgCsGetGunPublicSkillItem` / `HandleGetGunPublicSkillItem is not implemented`）。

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

**客户端认为的 `group_id` 究竟怎么编码。**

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

修好后的第一件事是**让用户点一次节点**，把 `rpc-trace.jsonl` 里这条贴回本 issue：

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
