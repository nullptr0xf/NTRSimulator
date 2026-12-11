# 环境与运行手册 / Environment & Runbook

> 这份文件回答「东西在哪、怎么跑、日志怎么看」。
> 路径是采集员这台机器的实际情况；你（编码员）在自己机器上只需关心源码与构建部分。

---

## 1. 部署形态

```
%LOCALAPPDATA%\NTRSimulator\            <- 运行目录（不在仓库里）
├── app\                                <- dotnet publish 的输出，真正的服务端
│   ├── NTRSimulator.exe
│   ├── Resources\Tables\*.bytes        <- 配置表（客户端同版本）
│   ├── activity.json                   <- 活动档期配置（改完即时生效）
│   ├── activity_catalog.csv            <- 602 条官方档期导出，北京时间
│   ├── mail_templates.json             <- 邮件模板导出（326 条）
│   └── rpc-trace.jsonl                 <- ★ 一 RPC 一行，排查主入口
├── pg\pgsql\bin\                       <- 便携版 PostgreSQL 17
├── pgdata\                             <- 数据库文件（别提交、别删）
├── start.cmd / stop.cmd                <- 启动/停止（同时管 pg 与服务端）
├── applog.txt                          <- 控制台日志（UTF-16LE！）
└── pglog.txt
```

源码仓库：`C:\Users\IKUN_DL\Desktop\NTRSimulator`（就是本仓库）。
客户端：`E:\Program Files\GF2Exilium\GF2 Game`，由 `daiyan-patcher` 把 SDK 指向 127.0.0.1。

## 2. 端口

| 端口 | 用途 |
|---|---|
| 443 | SDK 登录/账号/配置（Kestrel HTTPS，自签证书） |
| 80 | Kestrel 第二个终结点 |
| 7001 | 游戏主 TCP 长连接 |
| 55432 | PostgreSQL（`ntr_admin` / `ntr_admin`，库 `ntrsimulator`） |

全部只监听 127.0.0.1。

## 3. 构建与发布

```bash
# 构建（验收用这条）
dotnet build NTRSimulator.sln -c Release

# 发布到运行目录（必须先停掉正在跑的 NTRSimulator.exe，否则 dll 被占用）
dotnet publish NTRSimulator/NTRSimulator.csproj -c Release -o "$LOCALAPPDATA/NTRSimulator/app"
```

⚠️ **proto 目录是构建时被覆盖的**：`GoogIe.Protobuf` NuGet 包会在 `AfterTargets="Restore"`
把 `content/protos/GF2_deobfuscated.proto` 复制进 `NTRSimulator.Common.Proto/protos/`。
所以：
- 不要手改那两个 .proto，改了下一个 build 就没了
- 想临时保留本地 proto 改动：`dotnet build -p:GoogIeProtobufOverwriteProtos=false`
- restore 拉不到包 → 是 NuGet 源 `Ely`（见 `NuGet.Config`）不通，不是代码问题

## 4. 启动 / 停止

用户双击桌面「启动 NTRSimulator」（等价于 `start.cmd`）：

1. 清理 `pgdata\postmaster.pid` 里的死 PID
2. 在**独立最小化窗口** `NTR-PostgreSQL` 里起数据库（避免 Ctrl+C 连坐）
3. 轮询 `pg_isready` 最多 30s，起不来就清 pid 重试一次
4. 起 `NTRSimulator.exe`

`stop.cmd` 会 taskkill 服务端 + `pg_ctl stop` 数据库。

**已知坑**：如果只关主窗口不按 Ctrl+C，PostgreSQL 可能被一起杀掉而服务端还活着 →
「界面能进、一查库就 55432 连不上」的半僵尸状态。见到这个现象先 `stop.cmd` 再启。

## 5. 日志（**最重要的一节**）

### 5.1 `rpc-trace.jsonl` —— 一 RPC 一行，优先看这个

```
{"ts":"12-11 19:01:08.412","dir":"in","conn":"127.0.0.1:52133","seq":41,"raw":11096,
 "msg":"MsgCsGetGunPublicSkillItem","proto":"CS_GetGunPublicSkillItem","evt":"rpc",
 "body":"{ \"gunId\": 1074 }"}
```

`evt` 的取值就是排查结论，四种：

| evt | 含义 | 下一步 |
|---|---|---|
| `rpc` | 进来了，且 handler 跑完了 | 看紧跟的 `dir:"out"` 那条，回包对不对 |
| `unimpl` | **没实现**，包被丢弃 | 这就是绝大多数「点了没反应」的原因 |
| `error` | handler 抛异常 | `body` 里有异常类型 + 消息 |
| `out` | 服务端发出去的消息 | 对比客户端期望的字段 |

`body` 是 protobuf 的 text format，已被压成一行、超过 1500 字截断。
文件按 32 MB 自动换新，路径可用环境变量 `NTR_RPC_TRACE` 覆盖。

### 5.2 `applog.txt` —— 全量日志，UTF-16LE

```bash
iconv -f UTF-16LE -t UTF-8 applog.txt | grep -n "xxx"
```

只有需要看 hex 原始帧、或 `rpc-trace` 还没覆盖到的地方才翻它。
每个包会打三段：一行摘要（msg id 解析结果）+ 原始 hex + protobuf text。
**它很大**，不要整份丢给任何人，先 `grep`。

### 5.3 客户端日志

`C:\Users\IKUN_DL\AppData\LocalLow\SunBorn\少女前线2：追放\Player.log`

- 客户端自己报的异常（`ArgumentOutOfRangeException`、`Key already exists in map` 等）只在这里
- 服务端就算回了正确的包，客户端也可能解析崩掉 → **两边都要看**
- 典型线索：`EIICLAPKGGK[T].AIBANLGPMHI` 这种混淆栈，往往指向某张表/某个 repeated 字段重复

### 5.4 数据库

```bash
export PAGER=cat PSQL_PAGER=cat PGPASSWORD=ntr_admin
"$LOCALAPPDATA/NTRSimulator/pg/pgsql/bin/psql.exe" \
  -h 127.0.0.1 -p 55432 -U ntr_admin -d ntrsimulator -c "select ..."
```

不设 `PAGER=cat` 会被分页器卡住（沙箱里会挂住整个命令）。

常用表：`Accounts` `Guns` `Weapons` `Items` `Currencies`。
`Guns` 上的关键列：`Level` `Grade` `GunClass` `Exp` `TalentTree`(json)
`PublicTalentSkillItems` `PrivateTalentSkillItems` `IsAllTalentUnlock` `AuthLevel`。

## 6. 配置表怎么读

`app/Resources/Tables/*.bytes` 是 protobuf，但**不是单个 message**：

```
[4 字节头][f1 = 表 id (varint)][f2 = 版本 (varint)][f1 = 行 (message)] × N
```

也就是说「表头」和「行」都用 field 1，文件本身是一串 length-delimited 记录。
所以取行 = 取所有 `field 1 + wire 2` 的条目。用仓库里的工具：

```bash
python scripts/pbdump.py app/Resources/Tables/TalentKeyData.bytes --limit 3
python scripts/pbdump.py app/Resources/Tables/MailTempData.bytes --id 3005
```

行数可以和游戏对上，用来判断「表是否被正确加载」：

| 表 | 行数 |
|---|---|
| GunData | 70 |
| GunWeaponData | 203 |
| ItemData | 9080 |
| StoreGoodData | 3407 |
| StorePayData | 753 |
| ActivityListData | 602 |
| MailTempData | 326 |
| TalentKeyData | 703 |

字段号码到字段名的对应关系在 `NTRSimulator.Common.Proto/table_protos/GF2_table_deobfuscated.proto`
（构建后生成），C# 里就是 `TableService.GetTable<T>()` 的强类型。

## 7. 游戏内 GM 命令

在游戏聊天框输入（`CommandSource.Client`）：

```
/inventory addall            补全所有角色(60级)与武器
/inventory addall item       所有物品补到 9999（含已有物品）
/help
```

`/timewarp <serverTime> [uid]` 可以改服务端时间感知，只对 `CommandSource.All` 的控制台可用。

## 8. 采集员怎么一键收证据

```powershell
powershell -ExecutionPolicy Bypass -File scripts/collect-diag.ps1 -Tag "抽卡没反应"
```

产物落在 `docs/ai-handoff/evidence/<时间戳>/`，包含 `meta.txt`（被测版本）、
`rpc.txt`、`unimpl.txt`、`server-tail.txt`、`client-tail.txt`、`db.txt`、`summary.md`。
提交前会自动脱敏（邮箱、token）。
