---
id: ISSUE-0007
title: 整备室保存的皮肤设置不落库，重登后回滚
status: open
severity: major
area: costume
created: 2026-12-12
updated: 2026-12-12
evidence: evidence/2026-12-12-1324
branch:
---

## 现象

1. 在整备室（角色整备/宿舍换装）给某个角色换皮肤，当下客户端显示正常。
2. 彻底结束客户端进程、重新登录后，皮肤回到初始默认。
3. 用户诉求：「希望整备室保存的皮肤设置可以保存在服务端」。

## 复现步骤

1. 登录 → 整备室 → 选任一角色 → 换一套已拥有的皮肤（可同时改涂装部件）
2. 观察 `rpc-trace.jsonl` 出现成对的 `CS_GunCostume` / `SC_GunCostume`
3. 彻底结束客户端（含残留进程）→ 重登 → 该角色皮肤回到默认

## 预期

- 换装请求写入账号维度的持久状态（当前装备的 costumeId / costumeParts）。
- 重登后登录回包与整备室展示回包都从持久状态读回，与最后一次设置一致。
- 未拥有的皮肤不能被设置；越界/非法 id 回包不导致 UI 卡死（所有 `CS_*` 必须无条件回包）。

## 已确认的证据

采集于 2026-12-12 13:16–13:22，客户端真实在线操作，账号 `Uid=34`，证据原件 `evidence/2026-12-12-1324/costume-rpc-samples.txt`。

- 客户端连发 8+ 次 `CS_GunCostume`，服务端每次原样 echo：

```
12-12 13:20:10.974 in  MsgCsGunCostume {"gunId":1008,"costumeId":1100805}
12-12 13:20:10.975 out MsgScGunCostume {"gunId":1008,"costumeId":1100805}
12-12 13:17:35.929 in  MsgCsGunCostume {"gunId":1001,"costumeId":1100101}
12-12 13:18:07.484 in  MsgCsGunCostume {"gunId":1026,"costumeId":1102601}
12-12 13:22:17.746 in  MsgCsGunCostume {"gunId":1017,"costumeId":1101701}
```

- 涂装部件同样只 echo，且 `LLLFHFLGNCH="Barrack"` 明确指出来源是整备室：

```
12-12 13:20:42.596 in MsgCsGunCostumeParts {"gunId":1022,"costumeId":1102201,"costumeParts":817,"LLLFHFLGNCH":"Barrack"}
```

- 数据库对照（`Guns` 表，Uid=34）：客户端改过 1001/1008/1009/1017/1022/1024/1026/1041/1072 等，
  库中 `CostumeId` 仍是 `110xx00` 初始默认，`CostumeParts` 全为 0，70 行 `CostumeId` 恰有 70 个不同值（全是默认）。
  → **确认没有任何写库动作**，不是「写了但读错」。
- 代码：`NTRSimulator.GameServer/Handlers/GunHandler.cs:555` `HandleGunCostume` 与 `:565` `HandleGunCostumeParts`
  函数体只有 `connection.Send(...)`，无 service / DbContext 调用。
- 读回路径存在：`Extensions/ProtoExtensions.cs:18` `Costume = gun.CostumeId` / `CostumeParts = gun.CostumeParts`
  从 `GunEntity` 填登录回包的 `Gun`；即只要写库正确，登录回包就能带出新皮肤。
- 另一条读回路径是**硬编码**：`Handlers/LobbyHandler.cs:1139` `HandleLobbyGetGunSetting` 返回 70 条
  `JBHAOOEHJOO`，每条 `CostumeId` 写死 `110xx00`（如 `1001→1100100`、`1026→1102600`），完全不读库。
  这里如果不一起改，仅修 `GunHandler` 可能仍然回滚。

## 已排除（不要再查）

- **不是「已拥有皮肤」缺失**：`Costumes` 表已有该账号的大量 costumeId（含 1100805 系列），
  `IndexHandler` 的 `Indices[13]` 也正确下发；客户端能选到并当场生效。
- **不是客户端没发请求**：请求与回包在 rpc-trace 中成对出现，时间戳精确到毫秒。
- **不是回包字段错**：`SC_GunCostume` 与请求完全一致，客户端接受；问题在持久化与后续读回。
- **不是掉线/登录态**：同会话 `CS_Sync` 每 30 秒正常往返，`connection.Account` 可用
  （`BackgroundHandler` 已用同一来源成功落库）。
- **不是数据库缺字段**：`Guns.CostumeId` / `Guns.CostumeParts` 两个 bigint 列本来就在，无需迁移即可写入。

## 线索（代码位置 / 逆向结论）

- **正向参照（照这个做）**：`Handlers/BackgroundHandler.cs` 的 `HandleBackgroundChange` →
  `Services/BackgroundService.cs:48` `SetCurrentBackground(uid, id)` 写 `Accounts.BackgroundId`；
  `HandleBackgroundInfo` 负责读回。这是项目里唯一「当前装备态落库 + 读回」的现成范式。
- 五张 `Costumes` / `CostumeParts` / `WeaponSkins` / `WeaponModSkins` / `Backgrounds` 表是**已拥有清单**
  （`AccountUid` + 资源 id，多带唯一索引），不要拿它们当「当前装备态」用。
- `CS_GunCostumeParts` 的 `LLLFHFLGNCH` 实测值 `"Barrack"`，可能是来源场景枚举；
  本轮只有这一个值，不要臆造其它枚举。
- 相关但本轮未要求改的 RPC：`CS_LobbyGunCostumeParts`（`LobbyHandler.cs:1213` 回空包）、
  `CS_DormSkinChange`（`DormHandler.cs:56` echo）、`CS_BackgroundChange`（已落库）、
  `CS_GunWeaponSkinItems`（`GunWeaponHandler.cs:98` 从 `WeaponSkins` 读，实现正确）。
- `PROTOCOL.md` §5 与 `DOMAIN-NOTES.md`：所有 `CS_*` 必须无条件回包，避免 UI 卡在等待态（ISSUE-0006 已因此踩坑）。
- 数据库为 EF Core（`NTRSimulator.Database/Core/NTRSimulatorDbContext.cs`），`Guns` 的 `DbSet<GunEntity>` 已注册；
  本 issue 预期**不需要建表/迁移**，如需新增实体请在 Resolution 写明 schema 与迁移方式，不要内存伪造。

## 验收标准

- [ ] 整备室换皮肤后，`Guns` 表对应行的 `CostumeId` 立即更新为所设值（`CostumeParts` 同理）
- [ ] 彻底结束客户端 → 重登 → 该角色皮肤保持最后一次设置，不再回到 `110xx00`
- [ ] 登录回包 `Gun.Costume` 与 `SC_LobbyGetGunSetting.Guns[].CostumeId` 都与库中值一致（不再硬编码默认）
- [ ] 未拥有 / 非法 costumeId 被拒绝或忽略，且仍**无条件回包**，不出现 UI 卡死
- [ ] 换人、换角色后设置互不串号（按 `AccountUid` + `GunId` 隔离，Uid=34 与另 3 个账号互不影响）
- [ ] 日志中不出现新的 `error` / `unimpl` 事件；`dotnet build NTRSimulator.sln -c Release` 0 error

## Kickoff 提示词（可直接贴给编码 AI）

> 仓库 `https://github.com/nullptr0xf/NTRSimulator`（.NET 8 + PostgreSQL 游戏私服）。
> 先读 `AGENTS.md`、`docs/ai-handoff/README.md`、`PROTOCOL.md`、`STATUS.md`、`DOMAIN-NOTES.md`，
> 再做 `docs/ai-handoff/issues/ISSUE-0007-costume-not-persisted.md`，
> 并读它引用的 `evidence/2026-12-12-1324/summary.md` §3 与 `costume-rpc-samples.txt`。
>
> 基线：从 `ai/issue-0004-dorm-counters`（`a067efe`）切，**不要从 main 切**（main 落后，会丢掉已部署的
> 休息室计数器与 `CS_StageRecord` default 兜底）。`ai/issue-0006-stage-record` 只加了 Python 取证脚本与文档，
> 无任何 C# 变更，与本 issue 不冲突，无需基于它。
>
> 背景（采集员 2026-12-12 13:16–13:22 在真机上实测确认，不要重复验证）：
> 1. 客户端在整备室换皮肤会发 `CS_GunCostume{gunId,costumeId}`，改涂装部件发
>    `CS_GunCostumeParts{gunId,costumeId,costumeParts,LLLFHFLGNCH="Barrack"}`；
>    服务端 `GunHandler.cs:555` / `:565` 只 echo 回包，**完全不写库**。
> 2. 库里 `Guns` 表有 `CostumeId` / `CostumeParts` 两列，70 行至今全是初始默认值，
>    与客户端连续改过的十几个角色一一对照过 → 确认零写入，不是「写了读错」。
> 3. 登录回包 `ProtoExtensions.cs:18` 用 `Costume = gun.CostumeId` 从库读，路径本来就是通的；
>    但 `LobbyHandler.cs:1139` `HandleLobbyGetGunSetting` 的 70 条 `JBHAOOEHJOO` 是硬编码 `110xx00`，
>    也必须一起改成读库，否则只修 GunHandler 仍会回滚。
> 4. 现成正向参照：`BackgroundHandler.HandleBackgroundChange` → `Services/BackgroundService.cs:48`
>    `SetCurrentBackground` 写 `Accounts.BackgroundId`。照这个范式做服务层，别在 handler 里直接开 DbContext。
> 5. `Costumes` / `CostumeParts` / `WeaponSkins` / `WeaponModSkins` / `Backgrounds` 五张表是**已拥有清单**，
>    不是当前装备态；`IndexHandler` 的 `Indices[13]` 从这里取。别把它们当存档表用。
>
> 你要做的：
> - 让 `HandleGunCostume` / `HandleGunCostumeParts` 把「当前装备态」按 `AccountUid + GunId` 持久化到
>   `Guns.CostumeId` / `Guns.CostumeParts`；不要新建表、不要加迁移，除非确有需要（那样必须在 Resolution 写清 schema）。
> - 让 `HandleLobbyGetGunSetting`（以及你查到的其它硬编码 costume 下发点）从持久状态生成回包。
> - 校验所设 costumeId 属于该账号已拥有的 `Costumes`（涂装部件同理用 `CostumeParts` 表）；
>   非法值不要 echo 成功，但**必须回包**，不能让客户端 UI 卡在等待态（见 `PROTOCOL.md` §5）。
> - 保持 `connection.Send` 无条件执行；`connection.Account == null` 时按其它 handler 的惯例安全返回并回包。
> - 顺带在 issue 的 Resolution 里列出：还有哪些「设置类」RPC 是纯 echo 且不落库（只列，不在本 issue 改）。
>
> 边界（重要）：
> - 不猜字段语义。`LLLFHFLGNCH` 本轮只观察到 `"Barrack"` 一个值，不要臆造枚举；
>   `CostumeParts` 的位掩码含义（如 817、8465）未逆向，按原值透明存取即可，不要解析或重算。
> - 不为了让界面「看起来对」伪造回包，本项目已因此踩过坑。
> - 不要在本 issue 里动 ISSUE-0006 的战勋/成就代码，也不要动休息室（ISSUE-0004）相关逻辑。
> - 不提交 `tcp/`、`bin/`、`obj/` 与原始日志。
>
> 验收：`dotnet build NTRSimulator.sln -c Release` 0 error（Windows 基线本轮已验 0 error / 77 warning）；
> push `ai/issue-0007-costume-persist`；回填本 issue 的 `## Resolution` 与 `STATUS.md`；不要合并 main。
> 运行时验证由采集员做，请把「我能证明的」与「需要实测验证的」分开写。

## Resolution（编码员填）

- 根因：
- 改动文件：
- 我能证明的：
- 需要实测验证的：
