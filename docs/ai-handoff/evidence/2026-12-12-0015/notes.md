# 2026-12-12 00:12 / 00:15 现场记录 —— 计数器与休息室回包两条路都已实测

服务端：`ai/issue-0004-dorm-counters@b899b0f`（Release，md5 `aebb1e93…`），客户端完整重登两次。
原始 `applog-run.txt` 被 00:19 的回退重启覆盖，以下数值均来自当时的回包解析结果。

## 1. 计数器确实发出去了（问题已闭环，不用再查）

`SC_PlayerCounterSync` 条目数从 **32 → 172**，其中：

```
{ "id": "410741", "watchers": [ { "systemId": "CounterSystemAchievement", "uniqueId": 410741, "focused": true } ],
  "counter": { "id": "410741", "DNGBLDDNGIN": "60" } }
{ "id": "410742", "watchers": [ { "systemId": "CounterSystemAchievement", "uniqueId": 410742, "focused": true } ],
  "counter": { "id": "410742", "DNGBLDDNGIN": "60" } }
```

—— 与 ISSUE-0004 里假设的结构完全一致，进度 60 ≥ 20/40。**结果：休息室仍然全锁。**

## 2. 休息室编队 map 不是开关，而且是危险字段

把 `SC_GetDormFormationInfo.AHFNBKINDGB` 从空 map 改成 378 条（所有拥有角色的 6 个槽位，1074 的
107401~107406 全为 `true`）后重登：

- 动作**仍然锁**
- 进休息室时**客户端界面直接卡死**（服务端日志正常，仍在每 30 秒回 `SC_Sync`，0 异常）
- 已回退到空 map，客户端恢复

结论：这个 map 至少不是「动作解锁开关」，一次性铺几百条会让客户端在休息室渲染时卡住。
**别再整表填 true。**

## 3. 已确认的配置事实

| 事实 | 依据 |
|---|---|
| 410741 / 410742 = 成就「个人剧情解锁」 | `AchievementDetailData`：group=1、num=20/40；`LangPackage` 15417=「个人剧情解锁」、15418=「OTs-14升级至20解锁」、15419=「…40解锁」 |
| 锁的文案来自成就描述，不是实时状态 | 用户在不同版本下看到「40」→「20」，但一直是锁 |
| `SC_DormInfo` 的家具名单里不含 1074 | `DormHandler.HandleDormInfo` 硬编码 1025/1034/1039/1042/1045/1047/1048/1052/1054/1056 |
| `SC_CountSection` 的 Achievement 段把动作 id 全填 `false` | `PlayerCounterHandler` 末尾：`Rewards.Add(gunData.POBHEFFJGOP[0], false)`，键是 1107400 这类**动作 id 基址**，不是成就 id |

## 4. 下一步的判断依据（给编码侧）

计数器这条路已经走到尽头：进度到位仍不解锁。剩下的候选，按可验证性排序：

1. **成就「达成态」本身没有表达**：全仓库没有任何 Achievement RPC 实现，客户端只能从计数器和
   `SC_CountSection.Rewards` 推。若要试，优先试「同一次登录里、在 `SC_PlayerCounterSync` **之后**」
   补一条 Achievement 段的 `Rewards[...] = true`（键 = `POBHEFFJGOP[0]` 动作基址），
   观察是否解锁；**不要**再动 `User.AchievementNum/AchievementLevel`（会归零指挥官等级）。
2. 若 (1) 无效，说明客户端对「个人剧情解锁」用的是本地求值 + 别的输入（例如好感剧情进度），
   需要新的抓包样本（真实账号已解锁状态的 pcap）才能定，不要再盲试已排除的字段。

## 5. 给采集/验收的护栏

- 每次只改一个字段，改完**先记录回包摘要**再让用户重登，避免像这次一样原始日志被覆盖。
- 客户端卡死时服务端通常一切正常：看 `SC_Sync` 是否还在回、日志有无异常，即可区分「服务端挂」和「客户端卡」。
