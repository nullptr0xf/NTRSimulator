# 2026-12-11-2355  dorm-achievement-counter

## 用户描述

复测休息室：1074（OTs-14）的「赏味 / 检查 / 熟睡 / 阅读」仍然全部带锁，
提示「OTs-14升级至20解锁」（上一轮是「40」，说明两个 20 级动作也没开）。
另外发现主界面「指挥官等级 0」、体力 0/240。

## 我看到的

- 采集到 RPC 1200 条，其中 handler 抛异常 0 条，未实现 RPC 0 个。
- 登录序列（`rpc.txt`，23:53:42）：

```
23:53:42.338 in  MsgCsLogin
23:53:42.359 out MsgScModAchievementLvs  { "lvs": 842150450 }
23:53:42.365 out MsgScLogin  { "user": { "uid":"1", "name":"ntrsimulator", "level":60, ...
23:53:42.365 out MsgScResource (resourceEx[0]=0, [6]=240)
23:53:42.910 in  MsgCsPlayerCounterSync  { }        ← 请求是空的，服务端必须全量推
23:53:42.910 out MsgScPlayerCounterSync  { "counters": [ { "id":"36", ... } ...
```

- 进了 1074 休息室（23:53:57 `MsgScEnterDorm { "gunId": 1074 }`），全程只有
  `DormInfo` / `GetDormFormationInfo` / `EnterDorm` 三个 RPC，**没有任何查询动作解锁的请求**。

## 判断

属于「数据缺失」，不是未实现、不是回包字段错。三条独立结论：

1. **休息室动作 = 角色专属成就 410741/410742 驱动**（`DormFormationData` 的 unlock_type）。
2. **成就进度只能从 `SC_PlayerCounterSync` 下发**：客户端请求体为空，说明它依赖服务端全量推；
   当前 `PlayerCounterHandler` 是 3029 行 pcap 硬编码，只推 28 条左右，**不含 410741/410742**。
   证据：pcap 真实样本 `watchers.uniqueId = 72001`，而 `AchievementDetailData` 里 72001 确实存在
   → `watchers[].uniqueId` 就是成就明细 id。
3. **指挥官等级 0 / 体力 0** 是另外两个字段缺失：`User.Exp` 没填（60 级应为 41712，
   `PlayerLevelData` 1..59 需求累加），`ResourceEx[0]` 是 0（[6]=240 是上限）。

## 结论 / 待办

- → `ISSUE-0004`：给出 `PlayerCounter` 的推荐填法（id=410741、watcher uniqueId=410741、
  `counter.DNGBLDDNGIN` = 角色等级），请编码员把 `SC_PlayerCounterSync` 改成按
  `AchievementDetailData` 全量生成。
- → `ISSUE-0005`：`User.Exp = 41712`、`ResourceEx[0] = 240` 已改并部署，等客户端重连验证。
- 已回退两条有害实验（`AchievementNum = 99999 × 5`、`SC_Login` 之前推 `SC_ModAchievementLvs`），
  它们都伴随指挥官等级归零，不可再用。
