---
id: ISSUE-0009
title: 活动层角色列表点击后，按钮卡在等待态
status: in-progress
severity: critical
area: framework
created: 2026-12-12
updated: 2026-12-12
branch: ai/issue-0009-unified-reply
---

## 已知现象

Windows 复现时客户端仍能转动视角，心跳正常，但点角色列表后按钮无法操作。
两条已解析的 `CS_LobbyFinishEvent` 进入未实现分支，没有对应回复。旁边的
`CS_LobbyTriggerEvent` 有回复。这里与 #0008 的「点击未发任何请求」不同。

本分支只交接代码和脱敏结论。与采集分支 `920d236` 的运行源码一致，
但以 `a067efe` 为父提交，不给随后上传的原始取证材料增加新的分支引用。

## Resolution

- 分发器新增显式注册的回包兜底，仅在已解析、已注册的消息触发生成基类的
  未实现异常时使用。已实现的 override、其它异常、未知包和未注册消息保持原行为；
  不按消息编号相邻关系猜配对，不对全轨迹一刀切。
- 当前只注册 `CS_LobbyFinishEvent → SC_LobbyFinishEvent`。核对了项目固定的
  GoogIe.Protobuf 0.1.8：两侧都有 `event_id`，故按原序号回原事件 ID，
  不发送空 ID，不发奖励，也不写进度或存档。仍保留原有未实现诊断，另记
  `Fallback reply …` 和发送 trace。
- `ActivityHandler` 的未知请求类型回显该类型、保留空活动集合。
  已知类型（含原主页推荐位）不变。未涉及 #0008 / #0010 的开放或展示规则。
- 旧统计标题的 10 类 / 108 次与逐项合计 11 类 / 118 次矛盾，且包含此前已修
  的请求；不要以该历史总数归零作为本修复的验收标准。

## Windows 验收

1. 先执行 `dotnet build NTRSimulator.sln -c Release`，再运行
   `dotnet run --project scripts/tests/ActivityReplyCheck -c Release`。
   后者不启动数据库或访问外网：使用临时本机端口，验证两次回包的事件 ID 和
   请求序号、未知活动类型的空列表、原有推荐位不变。
2. 停止本地服务后，从同一次 Release 构建的宿主输出目录一起更新 `NTRSimulator.Common.dll` 和 `NTRSimulator.GameServer.dll`，不要只换 GameServer DLL。先保留旧 DLL 以便回滚，保留现有配置和数据库，再用原启动方式启动。实机重登后从活动层点角色列表，
   确认其它按钮仍可点击。再进一个原本可用的活动，确认无回退。
3. 从更新后的日志比对同一连接和请求序号的 `MsgCsLobbyFinishEvent` 与
   `MsgScLobbyFinishEvent`；事件 ID 应相同且只有一次回复。仍存在对应的
   `unimpl` 诊断属于预期，不代表漏回包。只推脱敏摘要，不上传日志原件或数据库快照。

Linux 已编译 Common 项目。使用原协议的两个事件消息、真实分发器和本机 TCP 的隔离测试通过：两次都保持原序号和事件 ID，未注册的请求不生成回包。完整 Windows 测试工具已加入仓库，尚未运行。全量构建受依赖 `Raphael.Tcp.Tools 2.0.1` 只提供
Windows 协议生成器限制，Windows 全量构建与客户端实测仍待验收。
