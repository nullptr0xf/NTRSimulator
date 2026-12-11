using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Google.Protobuf;
using NTRSimulator.Common.Networking;
using NTRSimulator.Common.Proto;
using NTRSimulator.Common.Table;
using NTRSimulator.Database.Core;
using NTRSimulator.Database.Entities;
using NTRSimulator.Database.Services;
using Serilog;

namespace NTRSimulator.GameServer.Handlers
{
    /// <summary>
    /// Mailbox. Titles and bodies come from the client's own mail templates
    /// (MailTempData + LangPackageTableCnData, exported to mail_templates.json), so the
    /// detail pane is no longer blank.
    /// </summary>
    public sealed class MailHandler(
        IAccountService accountService,
        ITableService tableService,
        NTRSimulatorDbContext db) : MailHandlerBase
    {
        /// <summary>How many templates to surface as mails; the mailbox holds 350.</summary>
        private const int MaxMails = 80;

        private static readonly object Sync = new();
        private static List<Mail>? _mails;

        private static Mail NewMail(MailTemplate template)
        {
            var mail = new Mail
            {
                Id = template.TempId,
                Type = (MailType)2,
                MailTempId = template.TempId,
                Title = template.Title,
                Content = template.Content,
                HintText = string.Empty,
                Read = false,
                Attached = template.ItemId == 0,
                ReceiveTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                ExpireTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + template.ExpireSeconds,
                DeleteTime = 0L,
                Sender = 0,
                JOPJNGBLLDB = (DGNEONELCLC)0,
                HEJAAMLHNHH = 1,
                BAFMGKOFPDJ = template.TempId,
                HCOFMFNBFJC = 0,
                FCHMDDAOMGI = string.Empty,
            };

            if (template.ItemId != 0)
                mail.AttachmentItems[template.ItemId] = (uint)template.ItemCount;

            return mail;
        }

        private static List<Mail> AllMails()
        {
            if (_mails is not null)
                return _mails;

            lock (Sync)
            {
                if (_mails is not null)
                    return _mails;

                List<MailTemplate> templates = MailTemplate.Load();

                // Newest templates first; only the newest slice fits the mailbox.
                _mails = templates
                    .OrderByDescending(t => t.TempId)
                    .Take(MaxMails)
                    .Select(NewMail)
                    .ToList();

                // Stagger receive times so the list is not all "now".
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                for (int i = 0; i < _mails.Count; i++)
                    _mails[i].ReceiveTime = now - i * 3600L;

                Log.Information("Mailbox initialised with {Count} mails from templates", _mails.Count);
                return _mails;
            }
        }

        private static Mail? Find(uint id) => AllMails().FirstOrDefault(m => m.Id == id);

        /// <summary>Copy of the mail with the {0} placeholder filled in.</summary>
        private static Mail Render(Mail mail, string playerName)
        {
            Mail copy = mail.Clone();
            if (copy.Content.Contains("{0}"))
                copy.Content = copy.Content.Replace("{0}", playerName);
            return copy;
        }

        private static string PlayerName(Connection connection)
        {
            string email = connection.Account?.Email ?? string.Empty;
            int at = email.IndexOf('@');
            return at > 0 ? email[..at] : "指挥官";
        }

        public override void HandleMails(CS_Mails request, Connection connection)
        {
            SC_Mails response = new SC_Mails { Active = true };
            string name = PlayerName(connection);

            foreach (Mail mail in AllMails())
                response.DMLHKOACPIC.Add(Render(mail, name));

            connection.Send(response);
        }

        public override void HandleMailDetail(CS_MailDetail request, Connection connection)
        {
            Mail? mail = Find(request.MailId);
            if (mail is null)
            {
                Log.Warning("MailDetail: mail {MailId} not found", request.MailId);
                return;
            }

            mail.Read = true;

            connection.Send(new SC_MailDetail
            {
                Mail = Render(mail, PlayerName(connection)),
                Type = request.Type,
            });

            connection.Send(new SC_MailUpdate { MailId = mail.Id });
        }

        public override void HandleMailGetAttachment(CS_MailGetAttachment request, Connection connection)
        {
            Mail? mail = Find(request.Id);
            if (mail is null)
            {
                Log.Warning("MailGetAttachment: mail {MailId} not found", request.Id);
                return;
            }

            List<SC_UpdateItem> updates = Grant(connection, mail);

            connection.Send(new SC_MailGetAttachment
            {
                Id = mail.Id,
                Type = request.Type,
                Attached = true,
            });
            connection.Send(new SC_MailUpdate { MailId = mail.Id });

            SendItemUpdates(connection, updates);
        }

        public override void HandleMailGetAttachments(CS_MailGetAttachments request, Connection connection)
        {
            SC_MailGetAttachments response = new SC_MailGetAttachments();
            List<SC_UpdateItem> updates = new();

            foreach (Mail mail in AllMails())
            {
                if (mail.Attached || mail.AttachmentItems.Count == 0)
                    continue;

                updates.AddRange(Grant(connection, mail));
                response.IdList.Add(mail.Id);
            }

            connection.Send(response);
            SendItemUpdates(connection, updates);
        }

        private static void SendItemUpdates(Connection connection, List<SC_UpdateItem> updates)
        {
            if (updates.Count == 0)
                return;

            connection.SendAutoEncrypted<IMessage>(updates.Cast<IMessage>().ToArray());
        }

        /// <summary>Marks the mail claimed and adds its items to the inventory.</summary>
        private List<SC_UpdateItem> Grant(Connection connection, Mail mail)
        {
            List<SC_UpdateItem> updates = new();

            if (mail.Attached || connection.Account is null)
                return updates;

            AccountEntity? account = accountService.GetByUid(connection.Account.Uid);
            if (account is null)
                return updates;

            foreach ((uint itemId, uint count) in mail.AttachmentItems)
            {
                ItemEntity? item = account.Items.FirstOrDefault(i => i.ItemId == itemId);

                if (item is null)
                {
                    int type = tableService.GetTable<ItemData>()
                        .FirstOrDefault(d => d.Id == itemId)?.Type ?? 0;

                    item = new ItemEntity { ItemId = itemId, Type = type, Count = 0 };
                    account.Items.Add(item);
                }

                item.Count += (int)count;
                updates.Add(new SC_UpdateItem { ItemId = itemId, ItemNum = item.Count });
            }

            mail.Attached = true;
            mail.Read = true;
            db.SaveChanges();

            Log.Information("Mail {MailId}: granted {Count} attachment stacks to account {Uid}",
                mail.Id, mail.AttachmentItems.Count, account.Uid);

            return updates;
        }

        public override void HandleMailDel(CS_MailDel request, Connection connection)
        {
            SC_MailDel response = new SC_MailDel();

            foreach (uint id in request.IdList)
            {
                Mail? mail = Find(id);
                if (mail is null)
                    continue;

                AllMails().Remove(mail);
                response.IdList.Add(id);
            }

            connection.Send(response);
        }
    }

    internal sealed class MailTemplate
    {
        public uint TempId { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Content { get; set; } = string.Empty;

        public string Sender { get; set; } = string.Empty;

        public long ExpireSeconds { get; set; } = 2592000;

        public uint ItemId { get; set; }

        public int ItemCount { get; set; }

        public static List<MailTemplate> Load()
        {
            foreach (string path in CandidatePaths())
            {
                try
                {
                    if (!File.Exists(path))
                        continue;

                    List<MailTemplate>? list = JsonSerializer.Deserialize<List<MailTemplate>>(
                        File.ReadAllText(path),
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (list is { Count: > 0 })
                    {
                        Log.Information("Loaded {Count} mail templates from {Path}", list.Count, path);
                        return list;
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Failed to load mail templates from {Path}", path);
                }
            }

            Log.Warning("mail_templates.json not found; using a single placeholder mail");
            return new List<MailTemplate>
            {
                new()
                {
                    TempId = 1,
                    Title = "欢迎回来，指挥官",
                    Content = "邮件模板未生成，请确认 mail_templates.json 与程序在同一目录。",
                },
            };
        }

        private static IEnumerable<string> CandidatePaths()
        {
            yield return Path.Combine(AppContext.BaseDirectory, "mail_templates.json");
            yield return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NTRSimulator", "mail_templates.json");
        }
    }
}
