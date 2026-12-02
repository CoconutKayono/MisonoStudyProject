using System;

namespace Study.Items
{
    public enum ItemStatus
    {
        Changed, Unchanged, InvalidItem, InvalidId, AlreadyOwned, NotOwned,
        AnchorNotOwned, NotEquippable, EquipmentLocked, ReentrantOperation
    }

    public sealed class ItemResult
    {
        public ItemStatus Status { get; }
        public bool Succeeded => Status == ItemStatus.Changed || Status == ItemStatus.Unchanged;

        internal ItemResult(ItemStatus status)
        {
            Status = status;
        }
    }

    public enum ItemChangeKind { Added, Removed, Moved, EquipmentChanged }

    /// <summary>Indices address the ownership list. A missing index means the item was absent.</summary>
    public sealed class ItemChange
    {
        public ItemChangeKind Kind { get; }
        public Guid ItemId { get; }
        public int? OldIndex { get; }
        public int? NewIndex { get; }
        public Guid? PreviousEquipment { get; }
        public Guid? CurrentEquipment { get; }

        internal ItemChange(ItemChangeKind kind, Guid itemId, int? oldIndex, int? newIndex,
            Guid? previousEquipment, Guid? currentEquipment)
        {
            Kind = kind;
            ItemId = itemId;
            OldIndex = oldIndex;
            NewIndex = newIndex;
            PreviousEquipment = previousEquipment;
            CurrentEquipment = currentEquipment;
        }
    }

    /// <summary>Read-only, repeatable eligibility check used by queries and player commands.</summary>
    public interface IEquipmentReleasePolicy
    {
        bool CanRelease(Guid equippedId);
    }

    /// <summary>Give this port only to acquisition and gameplay settlement code.</summary>
    public interface IItemSettlement
    {
        ItemResult Add(ItemInstance item);
        ItemResult Remove(Guid id);
    }
}
