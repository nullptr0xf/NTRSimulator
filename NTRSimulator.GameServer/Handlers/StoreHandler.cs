using Google.Protobuf;
using NTRSimulator.Common.Networking;
using NTRSimulator.Common.Proto;
using NTRSimulator.Common.Table;
using NTRSimulator.Database.Core;
using NTRSimulator.Database.Entities;
using NTRSimulator.Database.Services;
using Serilog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NTRSimulator.GameServer.Handlers
{
    public sealed class StoreHandler(
        IAccountService accountService,
        ITableService tableService,
        NTRSimulatorDbContext db) : StoreHandlerBase
    {
        public override void HandleStore(CS_Store request, Connection connection)
        {
            connection.Send(8,
                new SC_Store
                {
                    Histories =
                    {
                    {
                        1200u,
                        new StoreHistory
                        {
                            Count = 0u,
                            Total = 233u,
                            Cost = 0u,
                        }
                    },
                    {
                        1201u,
                        new StoreHistory
                        {
                            Count = 0u,
                            Total = 30u,
                            Cost = 0u,
                        }
                    },
                    {
                        13254u,
                        new StoreHistory
                        {
                            Count = 1u,
                            Total = 1u,
                            Cost = 0u,
                        }
                    },
                    {
                        14001u,
                        new StoreHistory
                        {
                            Count = 0u,
                            Total = 0u,
                            Cost = 0u,
                        }
                    },
                    {
                        14002u,
                        new StoreHistory
                        {
                            Count = 0u,
                            Total = 0u,
                            Cost = 0u,
                        }
                    },
                    {
                        14003u,
                        new StoreHistory
                        {
                            Count = 0u,
                            Total = 0u,
                            Cost = 0u,
                        }
                    },
                    {
                        14004u,
                        new StoreHistory
                        {
                            Count = 0u,
                            Total = 0u,
                            Cost = 0u,
                        }
                    },
                    {
                        14005u,
                        new StoreHistory
                        {
                            Count = 0u,
                            Total = 0u,
                            Cost = 0u,
                        }
                    },
                    },
                    Mayling = new Mayling
                    {
                        Total = 0.0,
                        ECHOLCLCIPE = 0u,
                    },
                    Refresh = new StoreRefresh
                    {
                        Tags =
                        {
                        { 105u, 1779570000L },
                        { 106u, 1780261200L },
                        { 205u, 1779570000L },
                        { 208u, 1779656400L },
                        { 209u, 1779570000L },
                        { 210u, 1779570000L },
                        { 212u, 1779570000L },
                        { 801u, 1779656400L },
                        },
                        Goods =
                        {
                        { 1104u, 1780261200L },
                        { 1105u, 1780261200L },
                        { 1106u, 1780261200L },
                        { 1109u, 1780261200L },
                        { 1124u, 1780261200L },
                        { 1125u, 1780261200L },
                        { 1126u, 1779570000L },
                        { 1130u, 1779656400L },
                        { 1131u, 1779656400L },
                        { 1132u, 1779656400L },
                        { 1133u, 1779656400L },
                        { 1134u, 1779570000L },
                        { 1143u, 1779570000L },
                        { 1147u, 1779570000L },
                        { 1167u, 1779570000L },
                        { 1200u, 1779570000L },
                        { 1201u, 1779656400L },
                        { 1206u, 1779570000L },
                        { 1207u, 1779570000L },
                        { 1208u, 1779570000L },
                        { 1209u, 1779570000L },
                        { 1210u, 1779656400L },
                        { 1211u, 1779656400L },
                        { 1212u, 1779656400L },
                        { 1214u, 1779656400L },
                        { 1217u, 1780261200L },
                        { 1218u, 1780261200L },
                        { 1219u, 1780261200L },
                        { 3006u, 1779570000L },
                        { 3030u, 1779570000L },
                        { 3031u, 1779570000L },
                        { 3032u, 1779570000L },
                        { 4001u, 1780261200L },
                        { 4002u, 1780261200L },
                        { 4003u, 1780261200L },
                        { 4004u, 1780261200L },
                        { 4005u, 1780261200L },
                        { 4006u, 1780261200L },
                        { 4007u, 1780261200L },
                        { 4008u, 1780261200L },
                        { 4009u, 1780261200L },
                        { 4010u, 1780261200L },
                        { 4011u, 1780261200L },
                        { 4012u, 1780261200L },
                        { 4013u, 1780261200L },
                        { 4014u, 1780261200L },
                        { 4017u, 1780261200L },
                        { 5002u, 1780261200L },
                        { 5003u, 1780261200L },
                        { 5004u, 1780261200L },
                        { 5005u, 1780261200L },
                        { 5006u, 1780261200L },
                        { 5007u, 1780261200L },
                        { 5010u, 1780261200L },
                        { 5011u, 1780261200L },
                        { 5012u, 1780261200L },
                        { 5013u, 1779656400L },
                        { 5029u, 1780261200L },
                        { 5086u, 1780261200L },
                        { 5099u, 1780261200L },
                        { 5100u, 1780261200L },
                        { 5107u, 1780261200L },
                        { 5108u, 1780261200L },
                        { 13003u, 1779570000L },
                        { 13012u, 1779570000L },
                        { 13024u, 1779570000L },
                        { 13069u, 1779570000L },
                        { 13070u, 1779570000L },
                        { 13071u, 1779570000L },
                        { 13086u, 1779570000L },
                        { 13087u, 1779570000L },
                        { 13088u, 1779570000L },
                        { 13101u, 1779570000L },
                        { 13102u, 1779570000L },
                        { 13103u, 1779570000L },
                        { 13117u, 1779570000L },
                        { 13118u, 1779570000L },
                        { 13119u, 1779570000L },
                        { 13120u, 1779656400L },
                        { 13121u, 1779656400L },
                        { 13122u, 1779656400L },
                        { 13136u, 1779570000L },
                        { 13137u, 1779570000L },
                        { 13138u, 1779570000L },
                        { 13139u, 1779570000L },
                        { 13140u, 1779656400L },
                        { 13141u, 1779656400L },
                        { 13142u, 1779656400L },
                        { 13157u, 1779570000L },
                        { 13158u, 1779570000L },
                        { 13159u, 1779570000L },
                        { 13160u, 1779570000L },
                        { 13161u, 1779656400L },
                        { 13162u, 1779656400L },
                        { 13163u, 1779656400L },
                        { 13181u, 1779570000L },
                        { 13182u, 1779570000L },
                        { 13183u, 1779570000L },
                        { 13184u, 1779570000L },
                        { 13185u, 1779656400L },
                        { 13186u, 1779656400L },
                        { 13187u, 1779656400L },
                        { 13222u, 1779570000L },
                        { 13340u, 1779570000L },
                        { 14001u, 1779570000L },
                        { 17001u, 1780261200L },
                        { 17011u, 1780261200L },
                        { 17012u, 1779656400L },
                        { 17013u, 1779656400L },
                        { 17014u, 1779656400L },
                        { 17015u, 1779656400L },
                        { 17016u, 1779656400L },
                        { 17017u, 1779656400L },
                        { 17018u, 1779656400L },
                        { 17019u, 1779656400L },
                        { 17021u, 1779656400L },
                        { 17022u, 1779656400L },
                        { 52020u, 1779656400L },
                        { 52021u, 1779656400L },
                        { 52022u, 1779656400L },
                        { 52025u, 1780261200L },
                        { 52026u, 1780261200L },
                        { 52027u, 1780261200L },
                        { 52120u, 1779656400L },
                        { 52121u, 1779656400L },
                        { 52122u, 1779656400L },
                        { 52125u, 1780261200L },
                        { 52126u, 1780261200L },
                        { 52127u, 1780261200L },
                        { 52220u, 1779656400L },
                        { 52221u, 1779656400L },
                        { 52222u, 1779656400L },
                        { 52225u, 1780261200L },
                        { 52226u, 1780261200L },
                        { 52227u, 1780261200L },
                        { 80101u, 1779656400L },
                        { 80102u, 1779656400L },
                        { 80103u, 1779656400L },
                        { 80104u, 1779656400L },
                        { 80105u, 1779656400L },
                        { 80106u, 1779656400L },
                        { 80107u, 1779656400L },
                        { 80108u, 1779656400L },
                        { 80109u, 1779656400L },
                        { 80110u, 1779656400L },
                        { 80111u, 1779656400L },
                        { 80112u, 1779656400L },
                        { 80113u, 1779656400L },
                        { 90101u, 1779656400L },
                        { 90102u, 1779656400L },
                        { 90103u, 1779656400L },
                        { 90104u, 1779656400L },
                        { 90105u, 1779656400L },
                        { 90106u, 1779656400L },
                        { 90107u, 1779656400L },
                        { 90108u, 1779656400L },
                        { 90109u, 1779656400L },
                        { 90110u, 1779656400L },
                        { 90111u, 1779656400L },
                        { 90112u, 1779656400L },
                        { 90113u, 1779656400L },
                        { 90114u, 1779656400L },
                        { 90115u, 1779656400L },
                        { 90116u, 1779656400L },
                        { 108001u, 1779656400L },
                        { 108002u, 1779656400L },
                        { 108003u, 1779656400L },
                        { 108004u, 1780261200L },
                        { 108005u, 1780261200L },
                        { 108006u, 1780261200L },
                        { 108007u, 1779656400L },
                        { 108008u, 1779656400L },
                        { 108009u, 1779656400L },
                        { 108010u, 1779656400L },
                        { 108011u, 1779656400L },
                        { 108012u, 1779656400L },
                        { 108013u, 1779656400L },
                        { 108014u, 1779656400L },
                        { 108015u, 1779656400L },
                        { 108016u, 1779656400L },
                        { 108017u, 1779656400L },
                        { 108020u, 1779656400L },
                        { 108021u, 1779656400L },
                        },
                    },
                    Tags = { },
                    ManualRefreshTimes = { },
                    Test = new StoreTest
                    {
                        Age = new StoreTest.Types.Age
                        {
                            Data = 34,
                        },
                        MonthlyRecharge = { },
                        FCEIPHMABIL = { },
                    },
                    DBCBJAHBHPH =
                    {
                    { 1213u, 1755604449L },
                    },
                    AAGEPBGKAMF =
                    {
                    { 1200u, 23u },
                    },
                    IJCLIMKPFAA =
                    {
                    { 1240u, true },
                    { 73003u, true },
                    },
                    GMCGHLPFHND = 0u,
                    JGKJGOBNBGD = { },
                });
        }

        public override void HandleStoreBuy(CS_StoreBuy request, Connection connection)
        {
            connection.SendAutoEncrypted(Buy(connection, request.GoodsId, request.PriceType));
        }

        public override void HandleStoreBatchBuy(CS_StoreBatchBuy request, Connection connection)
        {
            SC_StoreBatchBuy response = new();

            foreach (CS_StoreBuy item in request.HDNGMDLJHGJ)
            {
                response.HDNGMDLJHGJ.Add(Buy(connection, item.GoodsId, item.PriceType));
            }

            connection.SendAutoEncrypted(response);
        }

        // 商品定义在客户端本地的 StoreGoodData 里，服务端只需要按 Reward 字段发货。
        // Reward 形如 "10:60;"，即 "物品Id:数量"，可重复多段。
        private SC_StoreBuy Buy(Connection connection, uint goodsId, uint priceType)
        {
            SC_StoreBuy response = new()
            {
                GoodsId = goodsId,
                PriceType = priceType,
                Code = MANKAOBLPBJ.Types.Code.Normal,
            };

            if (connection.Account is null) return response;

            AccountEntity? account = accountService.GetByUid(connection.Account.Uid);
            if (account is null) return response;

            StoreGoodData? good = tableService.GetTable<StoreGoodData>()
                .FirstOrDefault(g => g.Id == goodsId);

            if (good is null)
            {
                Log.Warning("StoreBuy: unknown goods {GoodsId} (account {Uid})", goodsId, account.Uid);
                return response;
            }

            List<(uint ItemId, int Count)> rewards = ParseReward(good.Reward);
            if (rewards.Count == 0)
            {
                Log.Warning("StoreBuy: goods {GoodsId} has no parsable reward ('{Reward}')", goodsId, good.Reward);
                return response;
            }

            List<IMessage> updates = new();

            foreach ((uint itemId, int count) in rewards)
            {
                ItemEntity? item = account.Items.FirstOrDefault(i => i.ItemId == itemId);

                if (item is null)
                {
                    int itemType = tableService.GetTable<ItemData>()
                        .FirstOrDefault(d => d.Id == itemId)?.Type ?? 0;

                    item = new ItemEntity
                    {
                        ItemId = itemId,
                        Type = itemType,
                        Count = 0,
                    };

                    account.Items.Add(item);
                }

                item.Count += count;
                updates.Add(new SC_UpdateItem { ItemId = itemId, ItemNum = item.Count });
            }

            db.SaveChanges();

            Log.Information("StoreBuy: goods {GoodsId} -> {Count} item stacks granted (account {Uid})",
                goodsId, rewards.Count, account.Uid);

            if (updates.Count > 0)
            {
                connection.SendAutoEncrypted<IMessage>(updates.ToArray());
            }

            return response;
        }

        private static List<(uint ItemId, int Count)> ParseReward(string reward)
        {
            List<(uint, int)> result = new();

            if (string.IsNullOrWhiteSpace(reward)) return result;

            foreach (string part in reward.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] pair = part.Split(':');
                if (pair.Length < 2) continue;

                if (!uint.TryParse(pair[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out uint itemId)) continue;
                if (!int.TryParse(pair[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)) continue;

                if (itemId == 0 || count == 0) continue;

                result.Add((itemId, count));
            }

            return result;
        }
    }
}
