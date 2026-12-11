using NTRSimulator.Common.Networking;
using NTRSimulator.Common.Proto;
using NTRSimulator.Common.Protocol;
using NTRSimulator.Common.Table;
using NTRSimulator.Database.Entities;
using NTRSimulator.Database.Repositories;
using NTRSimulator.Database.Services;
using NTRSimulator.GameServer.Extensions;
using NTRSimulator.GameServer.Services;
using Serilog;
using System;
using System.Linq;
using static NTRSimulator.Common.Proto.DarkZoneBuff.Types;

namespace NTRSimulator.GameServer.Handlers
{
    public sealed class GunWeaponHandler(
        IInventoryService inventoryService,
        IWeaponRepository weaponRepository,
        IAccountService accountService,
        ITableService tableService) : GunWeaponHandlerBase
    {
        public override void HandleGunWeapons(CS_GunWeapons request, Connection connection)
        {
            if (connection.Account == null) return;

            SC_GunWeapons scGunWeapons = new SC_GunWeapons();

            foreach (WeaponEntity weapon in inventoryService.GetPlayerInventory<WeaponEntity>(connection.Account.Uid))
            {
                scGunWeapons.Weapons.Add(weapon.ToProtoWeapon());

                if (weapon.GunId != 0)
                    scGunWeapons.FEDCFGGDNBN[weapon.Id] = weapon.GunId;
            }

            connection.SendAutoEncrypted(scGunWeapons);
        }

        public override void HandleGetGunWeaponModLockPlan(CS_GetGunWeaponModLockPlan request, Connection connection)
        {
                (uint Index, uint[] Slots, uint PlanField2)[] plans =
                {
                    (0, new uint[] { 1, 2, 9 }, 2),
                    (1, new uint[] { 1, 2, 4 }, 2),
                    (2, new uint[] { 1, 2, 9 }, 2),
                    (3, new uint[] { 1, 2, 10 }, 3),
                    (4, new uint[] { 1, 2, 4 }, 2),
                    (5, new uint[] { 1, 2, 4 }, 2),
                    (6, new uint[] { 1, 2, 4 }, 2),
                    (7, new uint[] { 1, 2, 10 }, 3),
                    (8, new uint[] { 1, 2, 10 }, 3),
                    (9, new uint[] { 1, 2, 10 }, 3),
                    (10, new uint[] { 1, 2, 10 }, 3),
                    (11, new uint[] { 1, 2, 10 }, 3),
                    (12, new uint[] { 1, 2, 10 }, 3),
                    (13, new uint[] { 1, 2, 9 }, 3),
                    (14, new uint[] { 1, 2, 9 }, 3),
                    (15, new uint[] { 1, 2, 9 }, 3),
                    (16, new uint[] { 1, 2, 9 }, 3),
                };
                SC_GetGunWeaponModLockPlan response = new SC_GetGunWeaponModLockPlan
                {
                    DEOAAPJBIGP = new FJKJEJJPNLI
                    {
                        KJDFHNBFOMB = false,
                    },
                };
                foreach ((uint Index, uint[] Slots, uint PlanField2) plan in plans)
                {
                    SimCombatMythicInfo entry = new SimCombatMythicInfo
                    {
                        BEFHELAINLN = plan.Index,
                    };
                    SimCombatMythicInfo.Types.DCDLLEBGAHH planValue = new SimCombatMythicInfo.Types.DCDLLEBGAHH
                    {
                        IFKCJEAGCFH = plan.PlanField2,
                    };
                    planValue.CEAEBKMHDCJ.AddRange(plan.Slots);
                    entry.LCPMEOFCFPB[1] = planValue;
                    response.DEOAAPJBIGP.PMDFJCLFFPB.Add(entry);
                }
                connection.Send(1, response);
        }

        public override void HandleGunWeaponMods(CS_GunWeaponMods request, Connection connection)
        {
            if (connection.Account == null) return;

            WeaponModEntity[] mods = inventoryService.GetPlayerInventory<WeaponModEntity>(connection.Account.Uid);
            SC_GunWeaponMods response = new SC_GunWeaponMods();
            foreach (WeaponModEntity mod in mods)
                response.Mods.Add(mod.ToProtoWeaponMod());

            connection.SendAutoEncrypted(response);
        }

        public override void HandleGunWeaponSkinItems(CS_GunWeaponSkinItems request, Connection connection)
        {
            if (connection.Account == null)
            {
                connection.Send(new SC_GunWeaponSkinItems { PGMKLGCFAOF = { } });
                return;
            }

            SC_GunWeaponSkinItems response = new SC_GunWeaponSkinItems();
            foreach (WeaponSkinEntity weaponSkin in inventoryService.GetPlayerInventory<WeaponSkinEntity>(connection.Account.Uid))
                response.PGMKLGCFAOF[weaponSkin.WeaponSkinId] = 1;

            connection.Send(response);
        }

        public override void HandleGunWeaponModGetContinuouslyPolarization(CS_GunWeaponModGetContinuouslyPolarization request, Connection connection)
        {
                connection.Send(new SC_GunWeaponModGetContinuouslyPolarization
                {
                    NHJFCEMIPEO = new GEDLLJGMIED
                    {
                        AMKICOIHKPD = 0,
                        DDGMKANMOLN = 0,
                        GENGCMEPHFM = { },
                    },
                });
        }

        public override void HandleReplaceGunWeaponSkin(CS_ReplaceGunWeaponSkin request, Connection connection)
        {
            connection.Send(new SC_ReplaceGunWeaponSkin
            {
                Id = request.Id,
                GunId = request.GunId,
            });
        }

        public override void HandleUseGunWeaponSkin(CS_UseGunWeaponSkin request, Connection connection)
        {
            connection.Send(new SC_UseGunWeaponSkin
            {
                Id = request.Id,
                PMKFBMGBDNP = request.PMKFBMGBDNP,
            });
        }

        public override void HandleUnlockGunWeaponModSkin(CS_UnlockGunWeaponModSkin request, Connection connection)
        {
            connection.Send(new SC_UnlockGunWeaponModSkin
            {
                GunId = request.GunId,
            });
        }

        public override void HandleGunWeaponRedDotClear(CS_GunWeaponRedDotClear request, Connection connection)
        {
            connection.Send(new SC_GunWeaponRedDotClear
            {
                KNGOGHKBHBE = { request.KNGOGHKBHBE },
            });
        }

        public override void HandleGunWeaponBelong(CS_GunWeaponBelong request, Connection connection)
        {
            if (connection.Account == null) return;

            WeaponEntity[] weapons = inventoryService.GetPlayerInventory<WeaponEntity>(connection.Account.Uid);
            GunEntity[] guns = inventoryService.GetPlayerInventory<GunEntity>(connection.Account.Uid);

            GunEntity gun = guns.First(g => g.GunId == request.GunId);
            WeaponEntity previous = weapons.First(w => w.Id == gun.WeaponId);
            WeaponEntity weapon = weapons.First(w => w.Id == request.Id);

            if (previous.Id == weapon.Id)
            {
                connection.Send(new SC_GunWeaponBelong
                {
                    Id = request.Id,
                    GunId = request.GunId,
                });
                return;
            }

            if (weapon.GunId != 0 && weapon.GunId != request.GunId)
            {
                GunEntity otherGun = guns.First(g => g.GunId == weapon.GunId);
                otherGun.WeaponId = previous.Id;
                previous.GunId = otherGun.GunId;
            }
            else
            {
                previous.GunId = 0;
            }

            weapon.GunId = request.GunId;
            gun.WeaponId = request.Id;
            weaponRepository.SaveChanges();

            connection.Send(
                new SC_GunWeaponBelong { Id = previous.Id, GunId = previous.GunId },
                new SC_GunWeaponBelong { Id = weapon.Id, GunId = weapon.GunId });
        }

        // 武器等级：CS 用的是武器实例 Id，按 GunWeaponExpData 的 WeaponLevelMax 校验上限。
        public override void HandleGunWeaponLvUp(CS_GunWeaponLvUp request, Connection connection)
        {
            if (connection.Account is null) return;

            AccountEntity? account = accountService.GetByUid(connection.Account.Uid);
            if (account is null) return;

            WeaponEntity? weapon = account.Weapons.FirstOrDefault(w => w.Id == request.Id);
            if (weapon is null)
            {
                Log.Warning("GunWeaponLvUp: account {Uid} does not own weapon {WeaponId}", account.Uid, request.Id);
                return;
            }

            uint maxLevel = MaxWeaponLevel();
            uint targetLevel = Math.Clamp(request.Level, 1u, maxLevel);

            weapon.Level = (int)targetLevel;
            weapon.CurExp = 0;
            weaponRepository.SaveChanges();

            Log.Information("GunWeaponLvUp: weapon {WeaponId} (stc {StcId}) -> Lv{Level} (account {Uid}, requested {Requested})",
                weapon.Id, weapon.WeaponId, targetLevel, account.Uid, request.Level);

            connection.SendAutoEncrypted(new SC_GunWeaponUp
            {
                Id = weapon.Id,
                Level = targetLevel,
                Exp = 0,
                IsOverflow = false,
            });
        }

        private uint MaxWeaponLevel()
        {
            uint max = 0;
            foreach (GunWeaponExpData row in tableService.GetTable<GunWeaponExpData>())
            {
                if (row.WeaponLevelMax > max) max = row.WeaponLevelMax;
            }

            return max == 0 ? 60u : max;
        }
    }
}
