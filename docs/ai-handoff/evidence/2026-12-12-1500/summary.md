# 2026-12-12-1500 · ISSUE-0009 编码员分支审查 / 编译 / 部署验收

## 结论

编码员推的 `fork/ai/issue-0009-unified-reply @ c71c856` 已按 Windows 验收清单全部跑通并部署上线，
**服务 14:58:22 起在线**，但**客户端尚未重登**，运行时效果未验证。

| 环节 | 结果 |
|---|---|
| diff 审查 | 9 文件 +207/-27；5 个运行时文件 + 1 个测试项目 + 文档；无越界改动（未碰 0008/0010/0006/0007） |
| 全量 Release 编译 | exit 0，**0 error / 77 warning** |
| 隔离回包测试 | `4 loopback reply checks passed.`（EventId/序号、未知 type、原推荐位不变、无额外回包） |
| 部署 | 同一次构建的两个 DLL 一起替换；旧 DLL 与旧日志已备份 |
| 启动健康检查 | 443/80/7001/55432 监听；日志 0 FTL / 0 error；活动档期 13 个 |
| 运行时实测 | **待用户重登** |

## 与「统一解」预期的差异（重要）

用户诉求是「这类点了没反应、按钮全锁能不能统一解」。编码员交付的是
**统一框架 + 精确注册**，不是「每个 `CS_*` 必有一个 `SC_*`」的无条件兜底：

- `PacketDispatcher` 只在「已解析、已注册、handler 方法声明类型是生成抽象基类并抛
  `NotImplementedException`」时发兜底回包，且先校验声明的 ReplyMsgId 与 `MsgIdResolver`。
- 当前 DI 里**只注册了 1 条** `MsgCsLobbyFinishEvent → MsgScLobbyFinishEvent`（回原 EventId）。
- 已实现的 override、其它异常、未知包、未注册消息保持原行为。
- `ActivityHandler` 另补了 `default` 回 `SC_PlanActivity { Type = request.Type }`（空集合）。

因此本次能修的是「点活动层角色列表」这一具体卡死；其它未注册入口仍可能复发同类卡死。
编码员也指出历史统计 10 类/108 次与逐项 11 类/118 次矛盾且含已修请求，
**不要以「全轨迹 in 无 out 归零」作为本修复验收标准**。是否把注册面扩展到其它 9 类，
建议等这次实测确认机制有效后再决定（需编码员按 Kickoff 的映射规则逐条核对，不能盲发空包）。

## 两个环境 gotcha（已记入 `build-deploy.txt`）

1. 干净 worktree / CI 克隆编译会 393 error：`NTRSimulator.Common.Proto/tcp/` 下 44MB 协议生成代码
   被 gitignore，Windows 全量构建必须在带本地产物的主仓库做。
2. `start.cmd` 在非交互会话不可用：`:waitdb` 的 `timeout /t` 报
   `ERROR: Input redirection is not supported`，且 `pg_isready -q` / `pg_ctl -w` 不带 `-U`，
   用默认用户 `IKUN_DL` 探活 → pglog `致命错误: 角色 "IKUN_DL" 不存在` → 误判 PG 未就绪。
   本轮改为单独 `pg_ctl` 起 PG + 按 start.cmd 的同一组环境变量直接运行 `NTRSimulator.exe`。
   **当前 `pg_ctl -w` 后台任务仍在，不要 kill，否则 PG 会被连带停止。**

## 待用户动作（唯一卡点）

1. 重登客户端 → 点活动层角色列表 → 报「其它按钮能否继续点 + 大概几点」。
2. 再进一个原本可用的活动（如第 23 期 `3601`），确认无回退。

采集员随后：按编码员 Windows 验收第 3 条，用 `(conn,seq)` 比对
`MsgCsLobbyFinishEvent` / `MsgScLobbyFinishEvent` 的 EventId 与唯一回包，
确认对应 `unimpl` 诊断仍在（预期），并跑一次 `collect-diag.ps1` 落证据、回填 STATUS / issue。
