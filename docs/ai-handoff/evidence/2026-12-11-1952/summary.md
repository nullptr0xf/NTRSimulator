# 2026-12-11-1952  cross-system-unlocks

## 用户描述

「依然是之前存在的问题：1. 角色等级事件没有通知到其它系统，涉及心智螺旋、休息室动作的解锁；
2. 好感度似乎也没法赠送礼物解锁。」

即：角色 60 级 / 6 破，但螺旋页仍显示「人形升至1级」且点不动；
好感度永远 1 级，送礼物没反应，休息室动作停在初始几个。

## 我看到的

- 采集到 RPC 310 条（in 118 / out 158 + 其他），handler 抛异常 0 条
- 被调用但**未实现**的 RPC：0 个 → 这次「点不动」**不是**服务端丢包
- 用户本轮操作路径（`rpc.txt` 时间序）：
  `MsgCsGunCostumeParts {gunId:1060, LLLFHFLGNCH:"Barrack"}` → `MsgCsGunCostume` →
  `MsgCsControlRoomInfo` → 之后全是 `MsgCsSync`（1 次/30s，挂机到我采集完）
- 螺旋相关只有一次领取：

```
19:43:59.932 in  MsgCsPublicTalentSkillItems   body={ }
19:43:59.978 out MsgScPublicTalentSkillItems   body={ "publicSkillItems": [ { "id":"1801439868967135788","stcId":207404,"gunId":1074 } ] }
19:44:00.018 out MsgScGuns   → 1074 的 publicTalentSkillItems=[207404,0,0]，uid=[1801439868967135788,0,0]
```

→ **领取生效了**（槽位真被填了），界面却没刷新。详见 ISSUE-0001 的 H1/H2。

- 数据库中 70 个角色：`Level=60, Grade=6, LoveLevel=1, LoveExp=0, AuthLevel=0`
  （唯一例外 1074 的 `AuthLevel=1`，是我为对照实验故意改的，见 ISSUE-0001 H2）
- 全库 RPC 缺口：960 个 CS_* 里实现 188 / 缺 772（`docs/ai-handoff/RPC-GAP.md`），
  其中好感度家族 23 条**一条都没实现**

## 判断

两个现象**不是同一个根因**，要分开修：

1. **心智螺旋**：数据齐全（TalentTree 6 键、私有槽 3 个、公共槽领取成功），
   缺的是客户端渲染时要读的**另一个字段**。最可能是 `Gun.details.publicSkillItems`（从未填过）
   或 `auth_level`（恒 0，且 0 正好对应「升至1级」）。已布好 auth_level 对照实验。
2. **好感度 / 休息室动作**：整条链路不存在。`CS_LoveSendGift` 等 23 个 RPC 未实现，
   `SC_DormInfo` 还是硬编码假数据（10 个角色、好感度 273/545 写死）。
   休息室动作解锁依赖好感等级 → 好感度永远 1 级 → 动作永远不开。

用户说的「等级事件没通知到其它系统」在 GF2 里其实是**误解**（客户端所有解锁判定都在本地，
服务端没有事件总线），但它指向的现象是真的：**服务端该给的字段没给全**。

## 结论 / 待办

→ ISSUE-0001（螺旋，等用户重登做 auth_level 对照）
→ ISSUE-0003（好感度整链路，含可直接实现的表数据与协议规格）

## 本轮顺带修的采集器 bug

`requests.txt` 之前一直生成失败：`rpc.txt` 的 body 被截断后不是合法 JSON
（截断点落在 `\u0022` 中间，产生 `\<blob>`），`ConvertFrom-Json` 直接抛
「无法识别的转义序列」。已改为正则抽字段（`Get-TraceField`），并让 `Trim-Body`
在截断时避开 `\uXXXX`。
