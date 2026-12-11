# 2026-12-12 00:02 证据 —— 指挥官等级 / 体力 / 计数器

服务端：`ai/issue-0003-love-gift@4bd3567` 的 Release 构建，PID 8752，23:57:54 启动，
`NTRSimulator.GameServer.dll` md5 = `f82a25dfdc1df44b4093125c50b81eff`（与 `bin/Release/net8.0` 一致）。
日志：`%LOCALAPPDATA%\NTRSimulator\applog-run.txt`（GBK）。

## 客户端这次登录（00:01:59）实际收到的值

`summary.json` 由 `MsgScLogin` / `MsgScResource` / `MsgScPlayerCounterSync` 三行原始回包解析而来：

| 字段 | 值 | 说明 |
|---|---|---|
| `user.level` | 60 | |
| `user.exp` | 41712 | PlayerLevelData 1..59 累加值，够 60 级 |
| `user.achievementLevel` | 842150450 | `0x32323232`，4 组各 50 级 |
| `resourceEx[0]` | 240 | 当前体力 |
| `resourceEx[6]` | 240 | 体力上限 |
| 计数器条数 | 32 | 比上一版多 4 条，但**仍无 410741/410742** |

## 结论

1. 指挥官等级 0 / 体力 0 是**服务端已修的旧问题**：`User.Exp` 之前没填，客户端用 exp 反算等级得 0。
   这次登录包里已经是 60 / 41712 / 240 / 240，服务端侧闭环。
2. 休息室动作解锁**仍缺**：`SC_PlayerCounterSync` 32 条计数器里没有
   `uniqueId = 410741 / 410742`（DormFormationData 的 unlock_type），所以「升级至 20/40 解锁」不会消失。
   这是 ISSUE-0004 的唯一剩余工作。
3. 角色侧数据正常：`Guns` 表 70 个角色全部 `Level=60 / Exp=31360`，回包里也是 60。与指挥官等级无关。

## 本轮附带的数据变更

- `Guns(AccountUid=34, GunId=1074).AuthLevel` 由实验值 1 回滚为 0
  （ISSUE-0001 的对照实验是临时手段，已撤销；要再做需重新设置并记录）。
