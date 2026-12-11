# AI 交接台 / AI Handoff Desk

这套目录解决一个问题：**代码由一个 AI 写，但它没法运行游戏、看不到客户端、摸不到真机日志。**

所以分工是：

| 角色 | 谁 | 能做什么 | 不能做什么 |
|---|---|---|---|
| 用户 | 人类 | 玩游戏、复现现象、判断「好不好用」 | 不读代码 |
| 采集员 / 操作员 | 本机 AI | 读日志、查数据库、跑服务端、编译打包、下结论 | 不长期写业务代码 |
| 编码员 | 另一个 AI | 读证据、改代码、推分支 | 跑不了客户端，也没有你的存档 |

关键在于**证据先于代码**。经验上，这个项目里 90% 的「功能坏了」都不是玄学，而是
「客户端发了一个 RPC，服务端返回了错的东西 / 根本没实现 / 字段是空的」。
把这三种情况区分清楚，编码员就能一次改对；分不清，就是来回猜三轮。

---

## 一、一轮交接的完整动作

```
① 用户说：XX 功能不对
        ↓
② 采集员：跑 scripts/collect-diag.ps1 → evidence/<时间>/ 落地原始证据
   读日志 → 判断是「未实现 / 回包错 / 数据缺」→ 写 issues/ISSUE-XXXX-*.md
        ↓
③ 采集员 commit + push  →  issue 里 status: open
        ↓
④ 编码员 pull → 按 issue 实现 → push 分支 ai/issue-XXXX-*
        ↓
⑤ 采集员 pull → 编译 → 起服务 → 用户实测
        ↓
   通过 → 合并 main、打 tag、publish 打包
   不通过 → 追加一份 evidence（新的时间戳目录）+ 在 issue 里写「实测结果」→ 回到 ④
```

## 二、为什么要把日志原件也提交进仓库

因为这个仓库是**两个 AI 之间唯一的共享内存**。聊天记录不会传过去，本机路径也不一样。
所以凡是「判断依据」，都必须落成仓库里的文件：

- 原始日志（截断 + 脱敏）
- 我（采集员）的解读（`summary.md`）
- 关键数据库快照（等级、数量、字段值）
- 客户端异常栈

编码员看到的不是「抽卡坏了」，而是：

```
19:01:08  in  MsgCsGetGunPublicSkillItem  {"gunId":1074}
19:01:08  UNIMPL  GunHandler.HandleGetGunPublicSkillItem  <- 没有实现，包被丢弃
```

这才是能直接改的东西。

## 三、目录

| 文件 | 给谁看 | 内容 |
|---|---|---|
| `README.md` | 双方 | 就是你正在读的这个：流程与角色 |
| `PROTOCOL.md` | 双方 | issue 模板、状态机、分支、验收标准（**写之前必须读**） |
| `ENVIRONMENT.md` | 编码员 | 路径、端口、账号、构建发布命令、日志在哪、表怎么解析 |
| `DOMAIN-NOTES.md` | 编码员 | 已经踩过的坑与逆向结论（**别重复探索**） |
| `STATUS.md` | 双方 | 看板：做到哪了、哪些在等验证 |
| `issues/` | 双方 | 一个现象一个文件，`TEMPLATE.md` 是格式 |
| `evidence/<时间戳>/` | 编码员读，采集员写 | 原始证据 + `summary.md` 解读 |

## 四、给编码员的三十秒版

1. 读 `AGENTS.md` → 读 `STATUS.md` → 挑一个 `status: open` 的 issue
2. 读这个 issue 的「已知证据」和它引用的 `evidence/` 目录
3. 如果 issue 的「已排除」已经写了某个原因，**不要再去验证那个原因**
4. 改代码 → `dotnet build NTRSimulator.sln -c Release` 必须 0 error
5. push `ai/issue-XXXX-<slug>`，回填 issue 的 `## Resolution` 和 `STATUS.md`

## 五、给采集员的三十秒版

1. `powershell -File scripts/collect-diag.ps1 -Tag "抽卡没反应"`
2. 看 `evidence/<ts>/summary.md`，把结论补进去
3. 复制 `issues/TEMPLATE.md` → `issues/ISSUE-00NN-<slug>.md`，填「现象 / 证据 / 预期 / 已排除」
4. commit + push

## 六、第一次把这个仓库交给编码 AI 时，直接贴这段

> 这个仓库 `https://github.com/nullptr0xf/NTRSimulator` 是一个游戏私服（.NET 8 + PostgreSQL）。
> 先读根目录 `AGENTS.md`，再读 `docs/ai-handoff/README.md`、`PROTOCOL.md`、`STATUS.md`，
> 然后从 `docs/ai-handoff/issues/` 里挑 `status: open` 的 issue 开始做。
> 业务逻辑几乎都在 `NTRSimulator.GameServer/Handlers/`。协议层的 `*.cs` 是构建时从 NuGet
> 生成/覆盖的，不要手改，也不要提交 `tcp/`、`bin/`、`obj/`。
> 你的验收底线是 `dotnet build NTRSimulator.sln -c Release` 0 error；运行时验证由我做，
> 所以请把「已证明」和「待实测」分开写。做完 push 到 `ai/issue-XXXX-<slug>` 分支，
> 并按 `PROTOCOL.md` 回填 issue 的 `## Resolution` 与 `STATUS.md`，不要合并 main。
> 如果 issue 里「已排除」写了某个原因，就不要再验证那个原因；缺信息就把状态改成
> `needs-evidence` 并在 issue 里写清需要哪一条日志。

