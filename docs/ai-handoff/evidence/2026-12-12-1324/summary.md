# 采集解读 / summary（2026-12-12 13:24）

## 1. 环境与健康检查（全绿）

| 项 | 实测 |
|---|---|
| 便携版 PostgreSQL | `pg_isready` accepting connections @127.0.0.1:55432，6 个 postgres 进程，13:13:03 启动 |
| NTRSimulator | pid 8424，13:13:08 启动；443 / 80 / 7001 均 LISTENING |
| 客户端 | 已连接（127.0.0.1:53457 → 7001，53452 → 443），持续发 `CS_Sync` 与 `CS_GunCostume` |
| 部署版本 | `app/NTRSimulator.GameServer.dll` md5 = `92dc3d46aa0de4299b7945930d414290`，与 SESSION-BRIEF 记录的基线一致 |
| 数据库 | 13 张表；Accounts 4、Guns 70、Items 9080、Weapons 203；当前登录账号 Uid=34 (3010519539@qq.com)，TimeLastLogin 13:13:19 |
| 基线编译 | `dotnet build NTRSimulator.sln -c Release` → **0 error / 77 warning**，1m20s。Windows 全量编译已验，补齐了编码员云端被 `Raphael.Tcp.Tools` Windows-only 生成器挡住的那一项 |
| 日志异常 | rpc-trace.jsonl 共 5840 行：rpc 2561 / out 3282 / unimpl 1（12-11 20:42 `MsgCsLoveVow`，历史遗留，与本轮无关）/`error` **0** |
| 工作区 | 干净；HEAD=a067efe；`git fetch fork` 成功（代理 7897 已开） |

注：`applog.txt` 实际是 **UTF-16LE**（带 BOM，字符间有空格），不是 GBK。SESSION-BRIEF §1 与 MEMORY.md 的「GBK」描述有误，已在本文件纠正；排查优先用 `app/rpc-trace.jsonl`。

## 2. ISSUE-0006：编码员已推送，但状态是 needs-evidence，不是「补数据已完成」

- 新分支 `fork/ai/issue-0006-stage-record`，最新 `e73d955 test(issue-0006): audit challenge tags and stage-record evidence`。
- 该提交**只加只读取证脚本与合成表测试**，未改运行时代码/数据库，未补战勋数据。
- issue 状态由 `in-progress` 改为 `needs-evidence`，并给出「Windows 下一轮：不需重新部署」的 4 项任务。本轮完成了其中第 1 项与第 2 项的一半。

### 2.1 表聚合审计（第 1 项，已完成）

命令（脚本从远端分支取出到临时目录运行，未改动工作树）：

```
PYTHONPATH=scripts python -B /tmp/stage-record-evidence.py \
  --tables "C:/Users/IKUN_DL/AppData/Local/NTRSimulator/app/Resources/Tables" \
  --stage-handler "C:/Users/IKUN_DL/Desktop/NTRSimulator/NTRSimulator.GameServer/Handlers/StageHandler.cs"
```

聚合结果见 `stage-record-audit.json`（表版本 1214807）。结论：

1. `AchievementChallengeTagData` 7 行；`AchievementChallengeData` 1381 行，按 tag 分组的 unique id 恰为
   **26 / 161 / 509 / 56 / 340 / 23 / 266**，前 5 个与第 7 个和界面分母逐位吻合。
   `index_ids` 与 `unique_challenge_ids` 完全相等、`index_only=0`、`rows_only=0` → 索引表与主表一致，无孤儿行。
2. **「1381 vs 分母和 1376 差 5」已找到对应**：tag 6 有 23 条，其中 `is_show=0` 的 18 条、`is_show=1` 的 5 条；
   界面第 6 组分母正是 18。即 5 条 `is_show=1` 条目未显示，26+161+509+56+340+18+266=1376。
   推断 `is_show`（字段 10）为隐藏标记，需编码员按表语义确认，本轮不下定论。
3. `challenge_ids_also_in_stage_data` 各 tag 只有 0/29/26/17/0/9/21 条与 `StageData` 的 5308 个 stage_id 相交，
   合计 102 条 → **战勋 challenge id 与关卡 stage_id 基本不是同一套 ID**。
4. 反向印证：`legacy_sample_types` 里 `StageHandler` 硬编码样本的 id（11:12、12:3、13:1、14:608、21:1、36:40、59:1）
   **全部**落在 `StageData` 里，说明现有回包是「关卡首通记录」样本，不是战勋条目进度。
   支持编码员「不能由交集自动生成 type→条目映射」的判断。

### 2.2 今日请求序列（第 2 项，部分完成）

见 `stage-record-today.txt`。13:13:19 登录后 13:13:22–31 共 **23 条 `CS_StageRecord`，全部有回包**，
包括 12-12 00:33 那次卡死元凶 `type=61`（seq 54，回包 `{ }` 空包，走 `d8cbcbf` 的 default 兜底）。

- 请求体一律只有 `type`，**没有带 `stage_id`**（编码员指出协议含该字段，本次客户端未使用）。
- 有非空 records 的只有 11/12/13/14/21/36/59，键都是 stageId（10101/30101…），其余 16 个 type 回空。
- **重要边界**：这 23 条是登录后的批量初始化请求，时间戳集中在 9 秒内；13:13:31 之后到 13:24 再没有任何
  `CS_StageRecord`。所以**本轮没有「逐个点 7 个分组」的动作证据**，不能据此建立「分组 → type」映射。
  编码员要求的「区分打开页批量请求与点击后新增请求」仍需用户执行一次带动作标注的复现。
- 第 3 项「本地可核实的非零成就/首通样本」：当前存档无此类样本（无 stage_record 表、无首通实现），标 **无样本**。

### 2.3 对 ISSUE-0006 验收标准的影响

- [x] 打开/退出版：现网 23 条请求零漏包，卡死修复生效（用户本轮未报界面卡死）。
- [x] 日志中不存在「收到 MsgCs* 却无 MsgSc* 回包」的 case（本轮 rpc-trace 全量核对）。
- [ ] 进度非 0：仍无数据源与键映射，保持 `needs-evidence`。

## 3. 新发现：整备室皮肤设置不落库（ISSUE-0007）

用户本轮提出「希望整备室保存的皮肤设置可以保存在服务端」。恰逢客户端 13:16–13:22 正在连续换皮肤，取到活体证据。

### 3.1 现象与证据链

`costume-rpc-samples.txt` 摘录（rpc-trace.jsonl）：

```
12-12 13:20:10.974 in  MsgCsGunCostume   {"gunId":1008,"costumeId":1100805}
12-12 13:20:10.975 out MsgScGunCostume   {"gunId":1008,"costumeId":1100805}
12-12 13:20:42.596 in  MsgCsGunCostumeParts {"gunId":1022,"costumeId":1102201,"costumeParts":817,"LLLFHFLGNCH":"Barrack"}
```

- `GunHandler.HandleGunCostume`（`GunHandler.cs:555`）与 `HandleGunCostumeParts`（:565）**只 echo 请求字段，无任何写库**。
- 登录回包 `ProtoExtensions.ToProtoGunCharacter`（`Extensions/ProtoExtensions.cs:18`）用 `Costume = gun.CostumeId` 从库读，
  即重登时皮肤来自 `Guns.CostumeId`；`SC_LobbyGetGunSetting`（`LobbyHandler.cs:1139`）的 70 条 `JBHAOOEHJOO`
  是**硬编码默认 costumeId**，也不读库。
- 库值对照（Uid=34）：客户端改过 1001→1100101、1008→1100805、1009→1100901、1017→1101701、
  1026→1102601、1041→1104101、1072→1107201 …；库中仍全是 `110xx00` 初始默认，`CostumeParts` 全 0。
  → **设置当下生效（客户端本地），重登即回滚**。

### 3.2 现成的正向参照

`BackgroundHandler.HandleBackgroundChange` 调 `backgroundService.SetCurrentBackground(uid, id)` 写 `Accounts.BackgroundId`，
`HandleBackgroundInfo` 回 `SC_BackgroundInfo`。服务实现在 `Services/BackgroundService.cs`，是「当前装备态落库 + 读回」的
可参考范式。相对地，`Costumes` / `CostumeParts` / `WeaponSkins` / `WeaponModSkins` / `Backgrounds` 五张表存的是
**已拥有清单**（`IndexHandler` 的 `Indices[13]` 从这里取），不是当前装备态，别混用。

### 3.3 相关 RPC 现状（均在本轮轨迹中出现）

| RPC | 现状 |
|---|---|
| `CS_GunCostume` | echo，不落库（主缺口） |
| `CS_GunCostumeParts` | echo，不落库；`LLLFHFLGNCH="Barrack"` 表明来源就是整备室 |
| `CS_LobbyGunCostumeParts` | 回空 `SC_LobbyGunCostumeParts` |
| `CS_DormSkinChange` | `DormHandler.cs:56` echo |
| `CS_BackgroundChange` | **已落库**（参照实现） |
| `CS_GunWeaponSkinItems` | 从 `WeaponSkins` 读已拥有清单，正确 |

详细 issue 与给编码员的 Kickoff 提示词见 `issues/ISSUE-0007-costume-not-persisted.md`（按约定不贴进对话）。
