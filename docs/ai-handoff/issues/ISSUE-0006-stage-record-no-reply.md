# ISSUE-0006 · 战勋记录页全 0，且退出后界面点不动（CS_StageRecord 漏回包）

- 状态：fix-applied-pending-verify
- 发现：2026-12-12 00:36（探针版登录实测）
- 影响面：战勋记录页（成就体系入口）、以及任何请求未实现 `CS_StageRecord` type 的会话

## 现象

1. 打开「战勋记录」页，7 个分组全为 0：集大成者 0/26、疆场羁绊 0/161、流亡战纪 0/509、
   战术规划 0/56、万象精通 0/340、特别丰碑 0/18、后勤日志 0/266。
2. 从该页退回主页后**整个界面点不动**，但服务端仍每 30 秒正常回 `SC_Sync`（不是掉线）。

## 根因（已取证）

`CS_StageRecord` 本次登录 23 次请求、22 次回包。唯一落空的一次：

```
[00:33:47] MsgCsStageRecord: { "type": 61 }   ->  无 MsgScStageRecord
```

`NTRSimulator.GameServer/Handlers/StageHandler.cs` 的 `switch (request.Type)` 只实现
`11,12,13,14,20,21,22,26,31,32,33,36,41,50,52,54,59,63,64`，**无 61、无 default**。
客户端按 sequenced 请求同步等回包 → 请求永不完成 → UI 卡在忙碌态。

「全 0」是另一个问题：分组进度需要各 type 的记录数据，而我们只对少数 type 给了零星记录，其余回空 map。

## 本轮修复

`StageHandler.HandleStageRecord` 末尾加兜底分支：

```csharp
default:
{
    Console.WriteLine($"[StageRecord] unhandled type={request.Type} -> empty reply");
    connection.Send(0, new SC_StageRecord { Record = null, Records = { } });
    break;
}
```

- 该分支只保证「不卡死」，不保证数据正确（空 map 依旧显示 0）。
- 日志里出现 `[StageRecord] unhandled type=N` 即为待补的类型清单。

## 建议的后续（编码侧）

1. 收集一段时间内 `[StageRecord] unhandled type=` 的不同 N，按分组补齐 `SC_StageRecord` 数据生成
   （分组 → stage id 段规则见 `StageData`/`ChapterData`，可参照已实现的 type 11/14/36 的组织方式）。
2. 战勋/成就进度应改为**从玩家真实数据推导**（首通记录 + 计数），而不是硬编码样本。
3. 代码规范：所有 `CS_*` 处理器必须无条件回包；`switch` 一律带 `default`。

## 验收

- 打开战勋记录页，退回主页，主界面可正常点击（不再卡死）。
- 日志中不再出现「收到请求但无对应回包」的 case。
- （第二阶段）分组进度不再是 0/总数。
