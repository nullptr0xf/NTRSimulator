using System.Data;
using Google.Protobuf;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NTRSimulator.Common.Networking;
using NTRSimulator.Common.Proto;
using NTRSimulator.Common.Protocol;
using NTRSimulator.Common.Table;
using NTRSimulator.Database.Core;
using NTRSimulator.GameServer.Services;
using Serilog;

namespace NTRSimulator.GameServer.Handlers;

public sealed class LoveHandler(ITableService tables, NTRSimulatorDbContext db) : LoveHandlerBase
{
    public override void HandleLoveSendGift(CS_LoveSendGift request, Connection connection)
    {
        if (connection.Account is not { } account)
        {
            Reject(connection, HNINDAOJCKP.UserLoginUidInvalid);
            return;
        }

        if (request.MLDDFFDLNHD.Count == 0 || request.MLDDFFDLNHD.Values.Any(count => count == 0))
        {
            Reject(connection, HNINDAOJCKP.ClientInputInvalid);
            return;
        }

        var gifts = tables.GetTable<LoveGiftData>().ToDictionary(row => row.ItemId, row => row.ABOJJOJODME);
        var levels = tables.GetTable<LoveLevelData>().ToDictionary(row => row.KFIAKLNJHMB, row => row.ABOJJOJODME);
        if (levels.Count == 0)
        {
            Reject(connection, HNINDAOJCKP.TableDataNotValid);
            return;
        }

        var maxLevel = levels.Keys.Max();
        var replies = new List<IMessage>();
        try
        {
            // Read stock and experience together, then commit both or neither. Concurrent
            // gift requests that write overlapping rows cannot both spend the old balance.
            using var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
            var gun = db.Guns.SingleOrDefault(row =>
                EF.Property<uint>(row, "AccountUid") == account.Uid && row.GunId == request.GunId);
            if (gun is null)
            {
                Reject(connection, HNINDAOJCKP.LoveNotHasGun);
                return;
            }

            if (gun.LoveLevel >= maxLevel)
            {
                Reject(connection, HNINDAOJCKP.LoveLevelMax);
                return;
            }

            var giftIds = request.MLDDFFDLNHD.Keys.ToArray();
            var balances = db.Items.Where(row =>
                    EF.Property<uint>(row, "AccountUid") == account.Uid && giftIds.Contains(row.ItemId))
                .ToDictionary(row => row.ItemId);

            ulong gained = 0;
            foreach (var (id, count) in request.MLDDFFDLNHD)
            {
                if (!gifts.TryGetValue(id, out uint grant) || grant == 0)
                {
                    Reject(connection, HNINDAOJCKP.LoveGiftIdInvalid);
                    return;
                }

                if (!balances.TryGetValue(id, out var stock) || stock.Count < count)
                {
                    Reject(connection, HNINDAOJCKP.LoveGiftNumEnough);
                    return;
                }

                // One product fits in ulong; saturate the sum without wrapping.
                gained += Math.Min(ulong.MaxValue - gained, (ulong)grant * count);
            }

            if (!LoveProgression.TryAdvance(gun.LoveLevel, gun.LoveExp, gained, maxLevel, levels,
                    out uint nextLevel, out uint nextExp))
            {
                Reject(connection, HNINDAOJCKP.TableDataNotValid);
                return;
            }

            bool levelChanged = nextLevel != gun.LoveLevel;
            gun.LoveLevel = nextLevel;
            gun.LoveExp = nextExp;
            foreach (var (id, count) in request.MLDDFFDLNHD)
                balances[id].Count -= (int)count;

            db.SaveChanges();
            transaction.Commit();

            replies.Add(new SC_LoveSendGift
            {
                GunId = gun.GunId,
                JLHFICPMAEI = nextLevel,
                FDKIHAPHHPD = nextExp,
                JKGBIKEDACK = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            });
            if (levelChanged)
            {
                replies.Add(new SC_LoveLevelUpdate
                {
                    GunId = gun.GunId,
                    JLHFICPMAEI = nextLevel,
                    FDKIHAPHHPD = nextExp,
                });
            }
            foreach (uint id in giftIds)
                replies.Add(new SC_UpdateItem { ItemId = id, ItemNum = balances[id].Count });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure)
        {
            RetryRequired(connection);
            return;
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure })
        {
            RetryRequired(connection);
            return;
        }

        // Keep request reply, level push and stock updates in order, after the commit.
        connection.Send<IMessage>(replies.ToArray());
    }

    // 誓约：客户端在好感满级后会主动发这条（ISSUE-0004 证据里 1074 发过 1 次），
    // 之前没有 override，包被 Dispatcher 当未实现丢掉。这里只回显，不落库。
    public override void HandleLoveVow(CS_LoveVow request, Connection connection)
    {
        connection.Send(new SC_LoveVow
        {
            GunId = request.GunId,
            PCPEAMOJPCF = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        });
    }

    private static void RetryRequired(Connection connection)
    {
        Log.Warning("LoveSendGift was rolled back due to a concurrent write; client may retry");
        Reject(connection, HNINDAOJCKP.UserDataInvalid);
    }

    private static void Reject(Connection connection, HNINDAOJCKP error) =>
        connection.Send(new SC_ReportError
        {
            ProtocolId = (uint)MsgId.MsgCsLoveSendGift,
            ErrorNo = (int)error,
        });
}
