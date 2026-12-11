---
id: ISSUE-0002
title: 邮件正文空白、附件点了没反应
status: done
severity: major
area: mail
created: 2026-12-11
updated: 2026-12-11
evidence: evidence/2026-12-11-1935
branch: main (49d4f33)
---

> 这是一个**已完成 issue 的范例**，展示期望的填写粒度。新 issue 照着这个写。

## 现象

1. 打开邮件，列表能看到条目
2. 点进去，**正文是空的**（只有标题和发件人）
3. 带附件的邮件点「领取」，转一下圈、没有反应、背包没变化

## 预期

正文显示真实邮件内容；附件能领进背包。

## 已确认的证据

服务端下发的邮件是**硬编码 9 封**，正文直接写成空串：

```csharp
// 旧 MailHandler.cs
new Mail { Id = 1, Title = "Welcome", Content = "" }   // <- Content 空白
```

客户端详情页只是把 `Mail.content` 渲染出来，服务端给空串，界面自然空白。
协议里没有「取正文」的二次请求（`SC_MailDetail` 只回已读状态），所以**服务端必须发全**。

配置表里其实有完整模板：

```
MailTempData 326 行：f1=模板id, f2={1:标题langId}, f4={1:正文langId},
                     f5={1:物品id,2:数量}(57 行有), f9=类型, f10=有效期秒
LangPackageTableCnData 539418 行：f1=langId, f2=文本
```

## 已排除

- 不是客户端渲染问题（同一套 UI 在官服正常）
- 不是协议缺字段（`Mail.content` 就是纯 string，长度不限）

## Resolution

- **根因**：邮件内容是假的、正文写死空串；附件领取只翻标志位不写背包
- **改动**：
  - 新增 `mail_templates.json`（326 条，标题/正文/附件，由 `MailTempData` + `LangPackageTableCnData` 导出）
  - `MailHandler` 改为构造函数注入 + 惰性加载 json，下发最新 80 封，正文 `{0}` 替换账号名
  - `GetAttachment(s)` 真正写 `Items` 并推 `SC_UpdateItem`
- **我能证明的**：326 条模板无空正文；附件物品 id 在 `ItemData` 里都存在
- **遗留**：已读/删除/领取状态仍在内存，重启回滚 → 已记入 `STATUS.md` 待办
