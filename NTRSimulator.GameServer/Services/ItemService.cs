using NTRSimulator.Database.Entities;
using NTRSimulator.Database.Repositories;
using NTRSimulator.Database.Services;
using NTRSimulator.Common.Table;

namespace NTRSimulator.GameServer.Services
{
    public sealed class ItemService(
        IItemRepository itemRepository,
        IAccountService accountService,
        ITableService tableService) : IItemService
    {
        // 升级材料/经验道具一次只点得动一级，本质是堆叠数量不够（999 撑不到 60 级）。
        // 直接把堆叠拉到 9999，并允许 /inventory addall item 重复执行时把已有物品也补满。
        private const int DefaultItemCount = 9999;

        public void AddAllItems(uint accountUid)
        {
            var account = accountService.GetByUid(accountUid)
                ?? throw new InvalidOperationException($"Account with uid '{accountUid}' was not found.");
            List<ItemData> itemData = tableService.GetTable<ItemData>();
            var existing = account.Items.ToDictionary(i => i.ItemId, i => i);

            foreach (ItemData data in itemData.Where(d => d.Id != 0))
            {
                if (existing.TryGetValue(data.Id, out ItemEntity? item))
                {
                    if (item.Count < DefaultItemCount)
                        item.Count = DefaultItemCount;
                    continue;
                }

                account.Items.Add(new ItemEntity
                {
                    ItemId = data.Id,
                    Type = data.Type,
                    Count = DefaultItemCount,
                });
            }

            itemRepository.SaveChanges();
        }

        public ItemEntity[] GetPlayerItems(uint accountUid)
        {
            var account = accountService.GetByUid(accountUid)
                ?? throw new InvalidOperationException($"Account with uid '{accountUid}' was not found.");
            return account.Items.ToArray();
        }

        public void AddItem(uint accountUid, ItemEntity item)
        {
            var account = accountService.GetByUid(accountUid)
                ?? throw new InvalidOperationException($"Account with uid '{accountUid}' was not found.");
            account.Items.Add(item);
            itemRepository.SaveChanges();
        }

        public bool RemoveItem(uint accountUid, ItemEntity item)
        {
            var account = accountService.GetByUid(accountUid)
                ?? throw new InvalidOperationException($"Account with uid '{accountUid}' was not found.");
            if (!account.Items.Remove(item))
                return false;

            itemRepository.SaveChanges();
            return true;
        }
    }

    public interface IItemService : IGameService
    {
        ItemEntity[] GetPlayerItems(uint accountUid);
        void AddItem(uint accountUid, ItemEntity item);
        bool RemoveItem(uint accountUid, ItemEntity item);
        void AddAllItems(uint accountUid);
    }
}
