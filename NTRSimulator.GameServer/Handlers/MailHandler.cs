using System;
using System.Collections.Generic;
using System.Linq;
using NTRSimulator.Common.Networking;
using NTRSimulator.Common.Proto;
using Serilog;

namespace NTRSimulator.GameServer.Handlers
{
    public sealed class MailHandler : MailHandlerBase
    {
        // 单一数据源：列表、详情、领取、删除都基于这一份，避免各处硬编码各自为政
        private static readonly List<Mail> AllMails = BuildMails();

        private static Mail Make(
            uint id,
            MailType type,
            uint tempId,
            string title,
            bool read,
            bool attached,
            long receiveTime,
            long expireTime,
            uint boxGroup)
        {
            return new Mail
            {
                Id = id,
                Type = type,
                MailTempId = tempId,
                Title = title,
                Content = "",
                HintText = "",
                Read = read,
                Attached = attached,
                ReceiveTime = receiveTime,
                ExpireTime = expireTime,
                DeleteTime = 0L,
                Sender = 0,
                JOPJNGBLLDB = (DGNEONELCLC)0,
                HEJAAMLHNHH = boxGroup,
                BAFMGKOFPDJ = type == (MailType)1 ? 0u : tempId,
                HCOFMFNBFJC = 0,
                FCHMDDAOMGI = "",
            };
        }

        private static List<Mail> BuildMails()
        {
            return new List<Mail>
            {
                Make(10264, (MailType)1, 3005, "", false, false, 1779500060L, 1782092060L, 1),
                Make(10267, (MailType)2, 1623, "5月19日停机维护补偿", false, false, 1779152400L, 1779724799L, 2),
                Make(10043, (MailType)2, 331, "甜蜜的小礼物", true, true, 1722913200L, 2038446000L, 1),
                Make(10250, (MailType)2, 1413, "【年终奖兑换成功】您的衣装自选凭证已送达", true, true, 1769140800L, 1798732799L, 1),
                Make(10233, (MailType)2, 1161, "全新功能【定向演化】现已开放", true, true, 1759190400L, 1790726400L, 3),
                Make(10265, (MailType)2, 1611, "好心的指挥官，帮帮忙吧", false, false, 1777582800L, 1780261200L, 3),
                Make(10266, (MailType)2, 1624, "从日出到烛光晚餐，指挥官都要陪我哦", false, false, 1779224400L, 1781902800L, 3),
                Make(10137, (MailType)2, 833, "指挥官性别修改功能现已开放", true, true, 1746484310L, 2064153600L, 1),
                Make(10232, (MailType)2, 1160, "【配件拆解】功能迭代补偿", true, true, 1759190400L, 1790726400L, 2),
            };
        }

        private static Mail? Find(uint id)
        {
            return AllMails.FirstOrDefault(mail => mail.Id == id);
        }

        public override void HandleMails(CS_Mails request, Connection connection)
        {
            SC_Mails response = new SC_Mails { Active = true };

            foreach (Mail mail in AllMails)
            {
                if (mail.Type == (MailType)1)
                {
                    response.TotalMails.Add(mail.Clone());
                }
                else
                {
                    response.DMLHKOACPIC.Add(mail.Clone());
                }
            }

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
                Mail = mail.Clone(),
                Type = request.Type,
            });

            // 通知列表页刷新已读状态
            connection.Send(new SC_MailUpdate
            {
                MailId = mail.Id,
            });
        }

        public override void HandleMailGetAttachment(CS_MailGetAttachment request, Connection connection)
        {
            Mail? mail = Find(request.Id);
            if (mail is null)
            {
                Log.Warning("MailGetAttachment: mail {MailId} not found", request.Id);
                return;
            }

            mail.Attached = true;

            connection.Send(new SC_MailGetAttachment
            {
                Id = mail.Id,
                Type = request.Type,
                Attached = true,
            });
        }

        public override void HandleMailGetAttachments(CS_MailGetAttachments request, Connection connection)
        {
            SC_MailGetAttachments response = new SC_MailGetAttachments();

            foreach (Mail mail in AllMails)
            {
                if (mail.Attached)
                {
                    continue;
                }

                mail.Attached = true;
                response.IdList.Add(mail.Id);
            }

            connection.Send(response);
        }

        public override void HandleMailDel(CS_MailDel request, Connection connection)
        {
            SC_MailDel response = new SC_MailDel();

            foreach (uint id in request.IdList)
            {
                Mail? mail = Find(id);
                if (mail is null)
                {
                    continue;
                }

                AllMails.Remove(mail);
                response.IdList.Add(id);
            }

            connection.Send(response);
        }
    }
}
