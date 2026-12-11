# 证据目录 / Evidence

每一次「用户报告一个现象」都留一份快照，命名 `evidence/YYYY-MM-DD-HHMM/`，
由 `scripts/collect-diag.ps1` 生成，采集员补写 `summary.md`。

## 为什么原始日志也要进仓库

两个 AI 之间没有共享上下文，也没有共享文件系统。聊天记录不会传过去，
本机路径在对方机器上不存在。**仓库是唯一的共享内存。**

## 目录内容

| 文件 | 内容 | 大小控制 |
|---|---|---|
| `meta.txt` | 采集时间、git rev/branch、端口监听、各 dll 时间戳、被测版本 | 小 |
| `rpc.txt` | 最近 N 条 RPC，一行一条（in/out/unimpl/error） | 最后 3000 行 |
| `unimpl.txt` | 本次会话里**被调用但没实现**的 RPC，去重 + 首次 payload | 小 |
| `requests.txt` | RPC 直方图（哪个接口被调了多少次） | 小 |
| `server-tail.txt` | `applog.txt` 转 UTF-8 后的尾部 | 最后 2000 行 |
| `client-tail.txt` | `Player.log` 里的异常/错误 + 尾部 | 最后 800 行 |
| `db.txt` | 关键表快照（角色等级、物品数量、货币、螺旋字段） | 小 |
| `summary.md` | **采集员写的解读**：现象 → 判断 → 结论 → 指向哪个 issue | 小 |

## 脱敏规则（脚本自动做）

- 邮箱 `xxx@yyy` → `***@yyy`
- `access_token` / `Authorization` 后面的长串 → `<token>`
- 数据库口令、`session.key` 内容一律不采集

## 体积纪律

单个 evidence 目录控制在 **1 MB 以内**。日志只留尾部，不要整份提交。
如果确实需要完整日志，压缩成 `.7z` 放在 `evidence/<ts>/raw/` 并在 `summary.md` 里说明。

## summary.md 该写什么

```markdown
# 2026-12-11 19:35 抽卡没反应

## 用户描述
「点限定池单抽，转了个圈，什么都没发生」

## 我看到的
- rpc-trace：19:31:02 in MsgCsGachaOnetime {"gachaId":234002}
- 没有对应的 out 记录
- unimpl.txt 里有 MsgCsGachaOnetime → HandleGachaOnetime

## 判断
限定池单抽未实现（常驻池十分抽是好的，所以不是抽卡整体坏了）

## 结论 / 待办
→ 见 ISSUE-0007
```

关键差别：**「我看到的」是数据，「判断」是推理，「结论」是行动**。三段分开写，
编码员就能自己复核推理，而不是只能信或不信。
