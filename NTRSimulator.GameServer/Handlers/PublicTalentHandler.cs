using NTRSimulator.Common.Networking;
using NTRSimulator.Common.Proto;
using NTRSimulator.Database.Core;
using NTRSimulator.Database.Entities;
using NTRSimulator.Database.Services;
using Serilog;

namespace NTRSimulator.GameServer.Handlers
{
    public sealed class PublicTalentHandler(
        IAccountService accountService,
        NTRSimulatorDbContext db) : PublicTalentHandlerBase
    {
        /// <summary>
        /// The pool of talent keys ("位键") the account owns. The client resolves the ids
        /// stored on each Gun against this pool, so it has to mirror the gun snapshots
        /// instead of the three hardcoded entries it used to return.
        /// </summary>
        public override void HandlePublicTalentSkillItems(CS_PublicTalentSkillItems request, Connection connection)
        {
            var response = new SC_PublicTalentSkillItems();

            if (connection.Account is not null)
            {
                AccountEntity? account = accountService.GetByUid(connection.Account.Uid);
                if (account is not null)
                {
                    foreach (GunEntity gun in account.Guns)
                    {
                        for (int i = 0; i < gun.PublicTalentSkillItems.Length; i++)
                        {
                            uint stcId = gun.PublicTalentSkillItems[i];
                            if (stcId == 0) continue;

                            ulong uid = i < gun.PublicTalentSkillItemsUid.Length
                                ? gun.PublicTalentSkillItemsUid[i]
                                : 0UL;

                            if (uid == 0) continue;

                            response.PublicSkillItems.Add(new PublicSkillItem
                            {
                                Id = uid,
                                StcId = stcId,
                                GunId = gun.GunId,
                                Locked = 0,
                                MDFIDAFPBJN = false,
                            });
                        }
                    }
                }
            }

            connection.Send(response);
        }

        public override void HandlePublicTalentItemLevelUp(CS_PublicTalentItemLevelUp request, Connection connection)
        {
            Log.Information("PublicTalentItemLevelUp: id {Id} type {Type} index {Index} level {Level}",
                request.Id, request.Type, request.Index, request.Level);

            connection.Send(new SC_PublicTalentItemLevelUp
            {
                Id = request.Id,
                Type = request.Type,
                Index = request.Index,
                Level = request.Level,
                NLHNEDAJMAD = request.NLHNEDAJMAD,
                Locked = request.Locked,
            });
        }
    }
}
