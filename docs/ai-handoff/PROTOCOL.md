# 交接协议 / Handoff Protocol

> 这份文件定义「一个 issue 长什么样、什么算完成、怎么回写」。
> 双方都按这个格式来，就不用每次重新对齐。

---

## 1. Issue 文件格式

位置：`docs/ai-handoff/issues/ISSUE-<4位序号>-<kebab-slug>.md`
编号只增不减，关闭了也不删（它是知识库，不是待办清单）。

```markdown
---
id: ISSUE-0001
title: 心智螺旋页面锁定在「人形升至1级」，领取按钮无反应
status: open            # open | in-progress | blocked | needs-evidence | done | wontfix
severity: blocker       # blocker | major | minor
area: talent            # talent | gacha | mail | store | activity | battle | login | net
created: 2026-12-11
updated: 2026-12-11
evidence: evidence/2026-12-11-1935
branch:                 # 编码员接单后填 ai/issue-0001-xxx
---

## 现象
用户能看到什么、点了什么、期望什么。**只写观察，不写猜测。**

## 复现步骤
1. 登录 → 人形 → 选 1074 → 心智螺旋
2. 点击灰色节点
3. 无反应

## 预期
官服/合理行为是什么。

## 已确认的证据
- 时间戳 + 日志原文（贴关键几行，不要贴整份）
- 数据库查询结果
- 客户端异常栈

## 已排除（不要再查）
- 角色等级：库里 70 个角色全是 60 级 / 6 破 → 与等级无关
- 权限/登录态：同一会话其他功能正常

## 线索（代码位置 / 逆向结论）
- `GunHandler.HandleGetGunPublicSkillItem` 已实现，回 `SC_GetGunPublicSkillItem`
- `talent_tree` 是 `map<uint64, uint32>`，key 疑似 `gunId<<32|talentKeyId`（**未证实**）

## 验收标准
可以逐条打勾、且采集员能实测的东西：
- [ ] 点开页面，节点不再显示「人形升至1级」
- [ ] 点领取，服务端日志出现 `RPC in MsgCsGetGunPublicSkillItem` 且客户端有提示

## 给采集员的请求（可选）
需要对方做什么动作、日志里会出现什么。

## Resolution（编码员填）
- 根因：
- 改动文件：
- 我能证明的：
- 需要实测验证的：
```

## 2. 状态机

```
open ──接单──> in-progress ──push──> (等验证)
                  │                      │
                  │                      ├─通过─> done
                  └─缺信息─> needs-evidence ──补证据──> open
                                          └─不通过─> open（追加「实测结果」段）
blocked：需要用户决策 / 需要升级 proto 包 / 依赖别的 issue
wontfix：判断为上游设计如此或私服不该做，必须写理由
```

- **编码员只能把状态改成 `in-progress` 或 `done`（`done` 表示「代码已就绪，待实测」）。**
  真正置为 `done` 且合并 main，由采集员在实测通过后做。
- 采集员实测不通过时，**不要改回 open 就完事**，要在 issue 末尾追加：

```markdown
## 实测结果（2026-12-12）
- 现象：节点仍灰
- 新证据：evidence/2026-12-12-0940
- 日志：`MsgCsGunTalentLvUp {"talentId":207401,"groupId":...}` ← 拿到了真实 groupId
- 结论：key 编码假设错误，真实值见上
```

## 3. 分支与提交

| 项 | 规则 |
|---|---|
| 分支名 | `ai/issue-0001-spiral-talent` |
| 基线 | 永远从最新 `main` 切，不要从别的 ai 分支切 |
| 提交信息 | `fix(issue-0001): 用真实 groupId 编码螺旋节点 key` |
| 提交正文 | 根因 / 改动 / 验证方式，三行 |
| 合并 | 编码员**不合并**；只 push 分支。采集员实测通过后合并 |
| 冲突 | `git rebase origin/main`，不要 merge commit |

## 4. 验收

编码员交付时必须同时满足：

1. `dotnet build NTRSimulator.sln -c Release` → 0 error（0 warning 不强求）
2. 没有提交生成物（`tcp/`、`bin/`、`obj/`）与原始日志
3. issue 的 `## Resolution` 已填，`STATUS.md` 已更新
4. 明确区分「已证明」与「需实测」，不要写「应该可以了」

采集员交付时必须同时满足：

1. `evidence/<ts>/` 里有 `summary.md`，且 `meta.txt` 记录了被测版本（git rev）
2. issue 的「已排除」非空（否则编码员会重复劳动）
3. 一次只推进 1–2 个 issue，避免分支冲突

## 5. 双方都不做的事

- 不猜。猜错一次，双方各浪费一轮。宁可写 `needs-evidence`。
- 不改与本 issue 无关的代码（diff 越大，越无法验证）。
- 不把「用户环境相关」的东西写死进代码（绝对路径、账号、端口以外的地址）。
- 不为了让界面「看起来对」而伪造回包——这会让下一个 bug 更难查。已发生过的例子：
  为了让解锁图标变亮而无条件发解锁包，结果客户端动画重复播放、格子重复。
