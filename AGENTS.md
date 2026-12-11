# AGENTS.md

**Read this file first, then `docs/ai-handoff/README.md`.**

This repository is a private server (server emulator) for *Girls' Frontline 2: Exilium* —
.NET 8 + PostgreSQL, `NTRSimulator` is the host executable, the game client talks to it over
TCP 7001 and HTTPS 443.

This file is the contract for any coding agent working in this repo. The human owner does not
read C#. An operator agent (see `docs/ai-handoff/`) collects logs, reproduces bugs, verifies
builds and packages releases. **You are the one who writes the code.**

---

## 1. 你的工作循环

```
操作员采集证据        →  写进 docs/ai-handoff/issues/ISSUE-XXXX-*.md
      ↓
你 pull，读 issue     →  在分支 ai/issue-XXXX-<slug> 上实现
      ↓
你 push              →  更新 STATUS.md + 在 issue 里写 Resolution
      ↓
操作员 pull，编译，实测 →  通过则合并 / 打包；不通过则补证据重开
```

一次只做一个 issue。不要顺手重构无关代码——操作员只能靠「小步 diff + 明确验收点」来验证，
大范围改动无法测试，等于白做。

## 2. 硬性约束（踩过坑，别重犯）

1. **不要手改 `NTRSimulator.Common.Proto/protos/*.proto`**。构建时 `GoogIe.Protobuf`
   这个 NuGet 包会把 `content/protos/GF2_deobfuscated.proto` **覆盖**回项目目录
   （`GoogIeProtobufOverwriteProtos=true`）。改了就丢，还会让本地与 CI 不一致。
   协议层缺东西时，用现有消息组合，或在 issue 里提出「需要升级 proto 包」。
2. **不要提交 `NTRSimulator.Common.Proto/tcp/`**（44 MB 生成物，已 gitignore），
   也不要提交 `bin/ obj/ pgdata/ applog.txt rpc-trace.jsonl`。
3. **proto 由 NuGet 源 `Ely` 提供**（见 `NuGet.Config`）。restore 失败通常是这个源不通，
   需要走代理，不是代码问题。
4. **所有服务只监听 127.0.0.1**。不要改成 0.0.0.0，不要把公网地址写进配置。
5. **不要把账号口令、session.key、数据库密码提交进仓库**。
6. 生成的消息处理器基类在 `NTRSimulator.Common.Proto/tcp/GF2Deobfuscated*.cs`（生成物），
   里面 `public virtual void HandleXxx(...)` **默认抛 `NotImplementedException`**。
   要「实现」一个接口就是 `override` 它并回包；不要动生成文件本身。

## 3. 构建

```bash
dotnet build NTRSimulator.Common.Proto/NTRSimulator.Common.Proto.csproj -c Release   # 先生成协议层
dotnet build NTRSimulator.sln -c Release                                            # 再全量构建
```

第一次构建若出现大量「找不到 MsgId / 找不到 CS_xxx」错误，几乎都是协议层还没生成：
单独构建 Proto 项目一次，再全量构建即可（README 里也提了 clean → build）。

**验收底线：`dotnet build NTRSimulator.sln -c Release` 必须 0 error。**
你无法运行游戏客户端，运行时验证由操作员做；所以请把「我能证明的」和「需要对方验证的」
在 Resolution 里分开写清楚。

## 4. 提交规范

- 分支：`ai/issue-0001-spiral-talent`（issue 号 + 短横线 slug）
- 提交信息：`fix(issue-0001): 一句话结论`，正文写「根因 / 改了什么 / 怎么验证」
- 一个 issue 一个分支；一个提交只解决一件事
- push 后不要自行合并到 `main`

## 5. 完成定义（DoD）

- [ ] `dotnet build -c Release` 0 error
- [ ] issue 文件头 `status:` 已更新，末尾追加 `## Resolution`
- [ ] `docs/ai-handoff/STATUS.md` 的看板已更新（做完了什么、等验证什么）
- [ ] 如果需要操作员采集新日志，明确写出「让对方点哪里、日志里该出现哪一行」

## 6. 目录速查

| 路径 | 作用 |
|---|---|
| `NTRSimulator/` | 宿主：启动 Kestrel + 游戏 TCP + 命令系统 |
| `NTRSimulator.GameServer/Handlers/` | **绝大多数业务逻辑在这里**，一个 Handler 一组 RPC |
| `NTRSimulator.GameServer/Services/` | 领域服务（背包、抽卡、活动档期等） |
| `NTRSimulator.SDKServer/` | 登录 / 账号 / 配置下发（HTTP） |
| `NTRSimulator.Database/Entities/` | EF Core 实体，存档表结构 |
| `NTRSimulator.Common.Table/` | `Resources/Tables/*.bytes` 配置表加载 |
| `NTRSimulator.Common/Networking/` | 帧解析、加密、连接生命周期 |
| `NTRSimulator.Common/Packets/` | 分发器、Handler 注册表 |
| `docs/ai-handoff/` | **交接文档，先读这里** |
| `docs/*.md` | 上游作者的抓包流程笔记（登录/大厅/抽卡时序），排协议很有用 |
