using NTRSimulator.Common.Networking;
using NTRSimulator.Common.Proto;
using NTRSimulator.Common.Protocol;
using NTRSimulator.Common.Table;
using NTRSimulator.Database.Core;
using NTRSimulator.Database.Entities;
using NTRSimulator.Database.Services;
using NTRSimulator.GameServer.Extensions;
using NTRSimulator.GameServer.Services;
using NTRSimulator.PcapParser;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NTRSimulator.GameServer.Handlers
{
    public sealed class GunHandler(
        IInventoryService inventoryService,
        IAccountService accountService,
        ITableService tableService,
        NTRSimulatorDbContext db) : GunHandlerBase
    {
        public override void HandleGuns(CS_Guns request, Connection connection)
        {
            if (connection.Account == null) return;

            SC_Guns scGuns = new SC_Guns();
            bool talentSeeded = false;

            foreach (GunEntity gun in inventoryService.GetPlayerInventory<GunEntity>(connection.Account.Uid))
            {
                if (EnsureTalentSlots(gun))
                    talentSeeded = true;

                scGuns.Guns.Add(gun.ToProtoGunCharacter());

            }

            if (talentSeeded)
                db.SaveChanges();

            //uint[] chars = new uint[] { 1017, 1024, 1001, 1008 };
            //uint[] chars = new uint[] { 1032, 1063 };
            //scGuns.Guns.Add(CreateNewGunCharacter(1032, 20));
            //scGuns.Guns.Add(CreateNewGunCharacter(1063, 20));
            
            connection.SendAutoEncrypted(scGuns);
        }

        public override void HandleGunRemouldingPlugins(CS_GunRemouldingPlugins request, Connection connection)
        {
                connection.Send(4,
                    new SC_GunRemouldingPlugins
                    {
                        RemouldingPlugins =
                        {
                            new GunRemouldingPlugin
                            {
                                Id = 1835910277177040896UL,
                                StcId = 983201,
                                ACEIFDEGLMH =
                                {
                                    1200201,
                                    2300501,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1846099719155113984UL,
                                StcId = 984102,
                                ACEIFDEGLMH =
                                {
                                    1100302,
                                    2100701,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1843288636979699712UL,
                                StcId = 983301,
                                ACEIFDEGLMH =
                                {
                                    1300101,
                                    2100201,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1839071274439041024UL,
                                StcId = 983101,
                                ACEIFDEGLMH =
                                {
                                    1100201,
                                    2100301,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1829565371798020096UL,
                                StcId = 984202,
                                ACEIFDEGLMH =
                                {
                                    1200402,
                                    2400701,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1846544928750985216UL,
                                StcId = 983101,
                                ACEIFDEGLMH =
                                {
                                    1100401,
                                    2300501,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1845186142339620864UL,
                                StcId = 984302,
                                ACEIFDEGLMH =
                                {
                                    1300302,
                                    2200201,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1830929806184701952UL,
                                StcId = 983101,
                                ACEIFDEGLMH =
                                {
                                    1100301,
                                    2400201,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1832835441797128192UL,
                                StcId = 983301,
                                ACEIFDEGLMH =
                                {
                                    1300401,
                                    2100701,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1845005422894800896UL,
                                StcId = 984302,
                                ACEIFDEGLMH =
                                {
                                    1300402,
                                    2300801,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1858088292359102464UL,
                                StcId = 983101,
                                ACEIFDEGLMH =
                                {
                                    1100301,
                                    2400101,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1836550333413744640UL,
                                StcId = 983401,
                                ACEIFDEGLMH =
                                {
                                    1400101,
                                    2300101,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1841010189906501632UL,
                                StcId = 984402,
                                ACEIFDEGLMH =
                                {
                                    1400202,
                                    2100201,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1835280701670318080UL,
                                StcId = 984202,
                                ACEIFDEGLMH =
                                {
                                    1200302,
                                    2200701,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1838893343599255552UL,
                                StcId = 984402,
                                ACEIFDEGLMH =
                                {
                                    1400102,
                                    2200301,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1842370612705648640UL,
                                StcId = 984402,
                                ACEIFDEGLMH =
                                {
                                    1400102,
                                    2100601,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1857996740069711872UL,
                                StcId = 983301,
                                ACEIFDEGLMH =
                                {
                                    1300401,
                                    2200801,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1843288855838482432UL,
                                StcId = 984402,
                                ACEIFDEGLMH =
                                {
                                    1400302,
                                    2200801,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1834636826666622976UL,
                                StcId = 983101,
                                ACEIFDEGLMH =
                                {
                                    1100101,
                                    2100801,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1845459095485702144UL,
                                StcId = 984202,
                                ACEIFDEGLMH =
                                {
                                    1200202,
                                    2400401,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1840808736761864192UL,
                                StcId = 983401,
                                ACEIFDEGLMH =
                                {
                                    1400201,
                                    2400201,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1842370402064556032UL,
                                StcId = 983101,
                                ACEIFDEGLMH =
                                {
                                    1100101,
                                    2200601,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1830196550596321280UL,
                                StcId = 983401,
                                ACEIFDEGLMH =
                                {
                                    1400301,
                                    2400401,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1831464973352591360UL,
                                StcId = 983401,
                                ACEIFDEGLMH =
                                {
                                    1400401,
                                    2300401,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1842097119480012800UL,
                                StcId = 985102,
                                ACEIFDEGLMH =
                                {
                                    1100203,
                                    2400101,
                                    2101001,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1827044870051618816UL,
                                StcId = 984302,
                                ACEIFDEGLMH =
                                {
                                    1300302,
                                    2200101,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1834013572877803520UL,
                                StcId = 983101,
                                ACEIFDEGLMH =
                                {
                                    1100201,
                                    2200701,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1856336655181438976UL,
                                StcId = 983201,
                                ACEIFDEGLMH =
                                {
                                    1200301,
                                    2100301,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1845640086511706112UL,
                                StcId = 984302,
                                ACEIFDEGLMH =
                                {
                                    1300302,
                                    2300501,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1828925846182715392UL,
                                StcId = 985102,
                                ACEIFDEGLMH =
                                {
                                    1100303,
                                    2400202,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = true,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1826204793002024960UL,
                                StcId = 983401,
                                ACEIFDEGLMH =
                                {
                                    1400301,
                                    2400201,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1826383457987616768UL,
                                StcId = 983401,
                                ACEIFDEGLMH =
                                {
                                    1400101,
                                    2400201,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1833379456729767936UL,
                                StcId = 983201,
                                ACEIFDEGLMH =
                                {
                                    1200301,
                                    2200401,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1844548013226221568UL,
                                StcId = 984102,
                                ACEIFDEGLMH =
                                {
                                    1100102,
                                    2300101,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1845818391211827200UL,
                                StcId = 984202,
                                ACEIFDEGLMH =
                                {
                                    1200302,
                                    2200101,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1839905421879435264UL,
                                StcId = 984402,
                                ACEIFDEGLMH =
                                {
                                    1400302,
                                    2100401,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1846545133357522944UL,
                                StcId = 984302,
                                ACEIFDEGLMH =
                                {
                                    1300302,
                                    2400201,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1832285033641041920UL,
                                StcId = 983201,
                                ACEIFDEGLMH =
                                {
                                    1200301,
                                    2300501,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1837905451422867456UL,
                                StcId = 984302,
                                ACEIFDEGLMH =
                                {
                                    1300202,
                                    2100301,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1827847029261361152UL,
                                StcId = 983401,
                                ACEIFDEGLMH =
                                {
                                    1400101,
                                    2300701,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                            new GunRemouldingPlugin
                            {
                                Id = 1828489963575992320UL,
                                StcId = 983301,
                                ACEIFDEGLMH =
                                {
                                    1300101,
                                    2200601,
                                },
                                GunId = 0,
                                MDFIDAFPBJN = false,
                            },
                        },
                    });
        }

        public override void HandleGunCostume(CS_GunCostume request, Connection connection)
        {
                
                connection.Send(new SC_GunCostume
                {
                    GunId = request.GunId,
                    CostumeId = request.CostumeId,
                });
        }

        public override void HandleGunCostumeParts(CS_GunCostumeParts request, Connection connection)
        {
            connection.Send(new SC_GunCostumeParts
            {
                CostumeId = request.CostumeId,
                CostumeParts = request.CostumeParts,
                LLLFHFLGNCH = request.LLLFHFLGNCH,
            });
        }

        public override void HandleGetGunRemouldingPluginLockPlan(CS_GetGunRemouldingPluginLockPlan request, Connection connection)
        {
                connection.Send(new SC_GetGunRemouldingPluginLockPlan
                {
                    DJNPEOFHKHD = new AOEAJGGGBBM
                    {
                        COFDFFJMNMA = false,
                    },
                });
        }

        public override void HandleGunSelected(CS_GunSelected request, Connection connection)
        {
            connection.Send(new SC_GunSelected
            {
                GunId = request.GunId,
                KOPLHBNFPIN = request.KOPLHBNFPIN,
            });
        }

        // 角色等级：客户端只上报「目标等级」，服务端按 GunLevelExpData 校验上限后落库。
        public override void HandleGunLevelUp(CS_GunLevelUp request, Connection connection)
        {
            if (connection.Account is null) return;

            AccountEntity? account = accountService.GetByUid(connection.Account.Uid);
            if (account is null) return;

            GunEntity? gun = account.Guns.FirstOrDefault(g => g.GunId == request.GunId);
            if (gun is null)
            {
                Log.Warning("GunLevelUp: account {Uid} does not own gun {GunId}", account.Uid, request.GunId);
                return;
            }

            uint maxLevel = MaxGunLevel();
            uint targetLevel = Math.Clamp(request.Level, 1u, maxLevel);

            gun.Level = (int)targetLevel;
            gun.Exp = 0;
            db.SaveChanges();

            Log.Information("GunLevelUp: gun {GunId} -> Lv{Level} (account {Uid}, requested {Requested})",
                gun.GunId, targetLevel, account.Uid, request.Level);

            connection.SendAutoEncrypted(new SC_GunLevelUp
            {
                GunId = gun.GunId,
                Level = targetLevel,
                Exp = gun.Exp,
            });
        }

        // 心智螺旋（Gun.talent_tree）：客户端按 group_id 记录节点等级。
        // group_id 的编码方式没有现成样本，所以这里做「能映射到角色就落库、映射不到只回包 + 记日志」的保守实现：
        // 先保证界面上点节点有反馈，同时把真实参数写进日志，方便下一步和客户端对齐。
        public override void HandleGunTalentLvUp(CS_GunTalentLvUp request, Connection connection)
        {
            if (connection.Account is null) return;

            AccountEntity? account = accountService.GetByUid(connection.Account.Uid);
            if (account is null) return;

            GunEntity? gun = account.Guns.FirstOrDefault(g => g.TalentTree.ContainsKey(request.GroupId))
                            ?? account.Guns.FirstOrDefault(g => g.GunId == (uint)(request.GroupId >> 32))
                            ?? account.Guns.FirstOrDefault(g => g.GunId == request.TalentId);

            uint newLevel = 1;

            if (gun is null)
            {
                Log.Warning("GunTalentLvUp: talent {TalentId} group {GroupId} cannot be mapped to a gun (account {Uid})",
                    request.TalentId, request.GroupId, account.Uid);
            }
            else
            {
                gun.TalentTree.TryGetValue(request.GroupId, out uint current);
                newLevel = current + 1;
                gun.TalentTree[request.GroupId] = newLevel;
                db.SaveChanges();

                Log.Information("GunTalentLvUp: gun {GunId} talent {TalentId} group {GroupId} -> Lv{Level} (account {Uid})",
                    gun.GunId, request.TalentId, request.GroupId, newLevel, account.Uid);
            }

            connection.SendAutoEncrypted(new SC_GunTalentLvUp
            {
                TalentId = request.TalentId,
                GroupId = request.GroupId,
                Level = newLevel,
            });
        }

        public override void HandleGunTalentReset(CS_GunTalentReset request, Connection connection)
        {
            if (connection.Account is null) return;

            AccountEntity? account = accountService.GetByUid(connection.Account.Uid);
            if (account is null) return;

            foreach (GunEntity gun in account.Guns)
            {
                if (gun.TalentTree.Count == 0) continue;

                List<ulong> keys = gun.TalentTree.Keys
                    .Where(k => k == request.TalentId || (uint)(k & 0xFFFFFFFF) == request.TalentId)
                    .ToList();

                foreach (ulong key in keys)
                    gun.TalentTree.Remove(key);

                if (keys.Count > 0)
                    gun.TalentResetNum += 1;
            }

            db.SaveChanges();

            Log.Information("GunTalentReset: talent {TalentId} reset (account {Uid})", request.TalentId, account.Uid);

            connection.SendAutoEncrypted(new SC_GunTalentReset
            {
                TalentId = request.TalentId,
            });
        }

        /// <summary>
        /// The spiral ("心智螺旋") page never asks the server for anything - it renders
        /// straight from the Gun snapshot handed out at login. Without talent slots the
        /// client shows every node locked behind a "人形升至X级" requirement, so we seed
        /// 3 private + 3 public talent keys per character from TalentKeyData.
        /// </summary>
        private List<uint> TalentKeysOf(uint gunId)
        {
            try
            {
                return tableService.GetTable<TalentKeyData>()
                    .Where(k => k.TalentKeyType == 1)
                    .Where(k => k.GunId.Contains(gunId))
                    .Select(k => k.TalentKeyId)
                    .Where(id => id != 0)
                    .OrderBy(id => id)
                    .ToList();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Could not read TalentKeyData for gun {GunId}", gunId);
                return [];
            }
        }

        private static ulong TalentGroupKey(uint gunId, uint keyId) => ((ulong)gunId << 32) | keyId;

        private static ulong TalentInstanceUid(uint gunId, uint keyId)
            => 0x1900000000000000UL | ((ulong)gunId << 24) | (keyId & 0xFFFFFFUL);

        /// <summary>Fills the 3 private slots (and their node levels) if the gun has none yet.</summary>
        /// <remarks>
        /// Public slots are deliberately left empty: the client only offers its "领取"
        /// button while <c>IsGetPublicTalentSkillItem</c> is false, and claiming is what
        /// sends CS_GetGunPublicSkillItem. Pre-filling them made the button dead.
        /// </remarks>
        private bool EnsureTalentSlots(GunEntity gun)
        {
            if (gun.PublicTalentSkillItems.Any(id => id != 0) ||
                gun.PrivateTalentSkillItems.Any(id => id != 0))
            {
                return false;
            }

            List<uint> keys = TalentKeysOf(gun.GunId);
            if (keys.Count < 3)
                return false;

            gun.PrivateTalentSkillItems = keys.Take(3).ToArray();
            gun.PublicTalentSkillItems = [0, 0, 0];
            gun.PublicTalentSkillItemsUid = [0, 0, 0];

            // Every node starts at level 1 (activated). The value is the node level.
            foreach (uint keyId in keys)
                gun.TalentTree[TalentGroupKey(gun.GunId, keyId)] = 1;

            gun.IsAllTalentUnlock = true;
            gun.IsGetPublicTalentSkillItem = false;

            Log.Information("Seeded {Count} spiral nodes for gun {GunId}", keys.Count, gun.GunId);
            return true;
        }

        /// <summary>
        /// "领取" on the spiral page. The client asks for the character's public talent
        /// key; before this existed the request threw and the button did nothing.
        /// </summary>
        public override void HandleGetGunPublicSkillItem(CS_GetGunPublicSkillItem request, Connection connection)
        {
            if (connection.Account is null) return;

            AccountEntity? account = accountService.GetByUid(connection.Account.Uid);
            if (account is null) return;

            GunEntity? gun = account.Guns.FirstOrDefault(g => g.GunId == request.GunId);
            uint granted = 0;

            if (gun is null)
            {
                Log.Warning("GetGunPublicSkillItem: gun {GunId} not found for account {Uid}", request.GunId, account.Uid);
                granted = TalentKeysOf(request.GunId).Skip(3).FirstOrDefault();
            }
            else
            {
                EnsureTalentSlots(gun);

                // One claim fills one empty public slot, so repeated clicks walk the
                // three keys instead of returning the same one forever.
                List<uint> publicKeys = TalentKeysOf(gun.GunId).Skip(3).Take(3).ToList();
                int slot = Array.IndexOf(gun.PublicTalentSkillItems, 0u);

                if (slot >= 0 && slot < publicKeys.Count)
                {
                    granted = publicKeys[slot];
                    gun.PublicTalentSkillItems[slot] = granted;
                    gun.PublicTalentSkillItemsUid[slot] = TalentInstanceUid(gun.GunId, granted);
                }
                else
                {
                    granted = gun.PublicTalentSkillItems.FirstOrDefault();
                }

                gun.IsGetPublicTalentSkillItem =
                    gun.PublicTalentSkillItems.Length == 0 ||
                    gun.PublicTalentSkillItems.All(id => id != 0);

                db.SaveChanges();

                Log.Information("GetGunPublicSkillItem: gun {GunId} slot {Slot} -> public talent {TalentKey}",
                    gun.GunId, slot, granted);
            }

            connection.Send(new SC_GetGunPublicSkillItem
            {
                GunId = request.GunId,
                PublicTalentSkill = granted,
            });
        }

        private uint MaxGunLevel()
        {
            uint max = 0;
            foreach (GunLevelExpData row in tableService.GetTable<GunLevelExpData>())
            {
                if (row.Level > max) max = row.Level;
            }

            return max == 0 ? 60u : max;
        }
    }
}
