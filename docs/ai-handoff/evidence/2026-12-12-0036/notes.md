# 2026-12-12 00:36 · 战勋记录页全 0 + 退出后界面点不动

## 现场

- 探针版本（`SC_CountSection` Achievement 段 `Rewards` 由 `false` 改 `true`，键 = `GunData.POBHEFFJGOP[0]`，1074 → 44074）已部署并登录。
- 用户打开「战勋记录」页：7 个分组全部 0 进度
  （集大成者 0/26、疆场羁绊 0/161、流亡战纪 0/509、战术规划 0/56、万象精通 0/340、特别丰碑 0/18、后勤日志 0/266）。
- 从该页退回主页后**整个界面点不动**（不是掉线，服务端 `SC_Sync` 仍在回）。

## 日志取证（本次登录 00:33:45～00:33:54）

`CS_StageRecord` 共 **23 次请求 / 22 次回包**，唯一一次没有回包的是：

```
[00:33:47 INF] Received sequenced packet raw msg id 10320 ... proto CS_StageRecord
MsgCsStageRecord: { "type": 61 }        <-- 之后没有任何 Sending ... MsgScStageRecord
```

`StageHandler.HandleStageRecord` 的 `switch (request.Type)` 只覆盖
`11,12,13,14,20,21,22,26,31,32,33,36,41,50,52,54,59,63,64`，**没有 61，也没有 default**，
所以 `type=61` 直接落空、一个字节都不回。

客户端对 `MsgCs*` 是按 sequenced 请求等同步回包的：不回包 → 该请求的 UI 微任务永远不完成 →
界面卡在忙碌态，退到主页也点不动。时间点完全吻合（00:33:47 无回包 → 00:34 用户报卡死）。

## 战勋页显示 0 的原因（与卡死是两个问题）

同一批回包里，多数类型返回的是空 map 或只有零星记录：

| type | 回包 |
|---|---|
| 32 / 33 / 50 / 54 / 20 / 21 / 22 / 31 / 41 / 63 / 64 | `{ }` 或仅 1 条 |
| 13 | `{"10001": {...}}` |
| 21 | `{"26201": {...}}` |
| 36 | 12 条 |
| 14 | 大批（7296 字节） |

即：分组进度依赖的 `CS_StageRecord(type=N)` 数据我们没有按分组铺全，客户端自然算成 0/总数。

## 本轮改了什么

1. `StageHandler.HandleStageRecord` 增加 `default:` 兜底：未实现类型一律回空 `SC_StageRecord`，
   并打印 `[StageRecord] unhandled type=N -> empty reply`，保证任何类型都不会再让客户端挂死。
2. `PlayerCounterHandler` 的 `Rewards[dormId]` 回退为 `false`（探针无效，且不能排除它影响成就/战勋页显示），
   同时补 `POBHEFFJGOP` 空数组保护（原来 `FirstOrDefault().POBHEFFJGOP[0]` 会 NRE）。

## 结论 / 给下一个 AI 的边界

- 「休息室动作解锁」**不能**用「把 Achievement 段 Rewards 全置 true」解决，实测无效。
- 成就 / 战勋体系目前只有 `SC_CountSection` + `SC_StageRecord` 两处硬编码骨架，缺数据源，
  任何「靠成就态驱动解锁」的方案都必须先把战勋/成就数据补齐，否则只能靠改 UI 判据。
- 任何新增的 `CS_*` 处理器都必须**无条件回包**（含 default 分支），否则客户端会卡死在等待态。
