using System;
using System.Collections.Generic;
using Study.Events;

namespace Study.Items
{
    /// <summary>
    /// One player's ordered ownership and hand slot. Call from the owning game thread.
    /// The composition root distributes the settlement port separately from player commands.
    /// </summary>
    public sealed class PlayerItems
    {
        private readonly List<ItemInstance> owned = new List<ItemInstance>();
        private readonly IEventPublisher publisher;
        private readonly IEquipmentReleasePolicy releasePolicy;
        private bool checkingRelease;
        private bool notifying;
        private bool InCallback => checkingRelease || notifying;

        /// <summary>Live read-only view in manual order. Use the IDs as command targets.</summary>
        public IReadOnlyList<ItemInstance> Owned { get; }
        public Guid? EquippedId { get; private set; }
        public EventTopic<ItemChange> Changes { get; } = new EventTopic<ItemChange>();

        public PlayerItems(IEventPublisher publisher, out IItemSettlement settlement,
            IEquipmentReleasePolicy releasePolicy = null)
        {
            this.publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
            this.releasePolicy = releasePolicy;
            Owned = owned.AsReadOnly();
            settlement = new Settlement(this);
        }

        public bool TryGetOwned(Guid id, out ItemInstance item)
        {
            int index = IndexOf(id);
            item = index >= 0 ? owned[index] : null;
            return item != null;
        }

        public bool IsEquipped(Guid id) => EquippedId == id;

        public bool IsPossessed(Guid id) => !IsEquipped(id) && IndexOf(id) >= 0;

        public IReadOnlyList<ItemInstance> GetPossessedItems()
        {
            return owned.FindAll(item => !IsEquipped(item.Id)).AsReadOnly();
        }

        /// <summary>Checks eligibility in the current state, including an already equipped item.
        /// Observers may query eligibility while command submission is suspended.</summary>
        public bool CanEquip(Guid id)
        {
            var status = CheckEquip(id);
            return status == ItemStatus.Changed || status == ItemStatus.Unchanged;
        }

        public ItemResult Equip(Guid id)
        {
            if (InCallback) return new ItemResult(ItemStatus.ReentrantOperation);
            var status = CheckEquip(id);
            return status == ItemStatus.Changed ? SetEquipment(id) : new ItemResult(status);
        }

        public ItemResult Unequip()
        {
            if (InCallback) return new ItemResult(ItemStatus.ReentrantOperation);
            if (!EquippedId.HasValue) return new ItemResult(ItemStatus.Unchanged);
            if (!CanRelease()) return new ItemResult(ItemStatus.EquipmentLocked);
            return SetEquipment(null);
        }

        public ItemResult Remove(Guid id) => Remove(id, enforceReleasePolicy: true);

        /// <summary>Move immediately before an owned anchor, or to the end when anchor is null.
        /// Self, adjacent-in-order and already-last moves succeed without a notification.</summary>
        public ItemResult MoveBefore(Guid id, Guid? anchor)
        {
            if (InCallback) return new ItemResult(ItemStatus.ReentrantOperation);
            if (id == Guid.Empty || anchor == Guid.Empty)
                return new ItemResult(ItemStatus.InvalidId);

            int from = IndexOf(id);
            if (from < 0) return new ItemResult(ItemStatus.NotOwned);
            int to = anchor.HasValue ? IndexOf(anchor.Value) : owned.Count;
            if (to < 0) return new ItemResult(ItemStatus.AnchorNotOwned);
            if (from < to) to--;
            if (from == to) return new ItemResult(ItemStatus.Unchanged);

            var item = owned[from];
            owned.RemoveAt(from);
            owned.Insert(to, item);
            return Publish(new ItemChange(ItemChangeKind.Moved, id, from, to, EquippedId, EquippedId));
        }

        private int IndexOf(Guid id) => owned.FindIndex(item => item.Id == id);

        private ItemStatus CheckEquip(Guid id)
        {
            if (id == Guid.Empty) return ItemStatus.InvalidId;
            if (!TryGetOwned(id, out var item)) return ItemStatus.NotOwned;
            if (!item.Definition.IsEquippable) return ItemStatus.NotEquippable;
            if (IsEquipped(id)) return ItemStatus.Unchanged;
            if (checkingRelease) return ItemStatus.ReentrantOperation;
            return CanRelease() ? ItemStatus.Changed : ItemStatus.EquipmentLocked;
        }

        private bool CanRelease()
        {
            if (!EquippedId.HasValue || releasePolicy == null) return true;
            // A policy may inspect state but cannot issue a command inside this validation.
            checkingRelease = true;
            try { return releasePolicy.CanRelease(EquippedId.Value); }
            finally { checkingRelease = false; }
        }

        private ItemResult SetEquipment(Guid? next)
        {
            var previous = EquippedId;
            Guid changedItem = next ?? previous.Value;
            int index = IndexOf(changedItem);
            EquippedId = next;
            return Publish(new ItemChange(ItemChangeKind.EquipmentChanged, changedItem, index, index, previous, next));
        }

        private ItemResult Add(ItemInstance item)
        {
            if (InCallback) return new ItemResult(ItemStatus.ReentrantOperation);
            if (item == null) return new ItemResult(ItemStatus.InvalidItem);
            if (IndexOf(item.Id) >= 0) return new ItemResult(ItemStatus.AlreadyOwned);

            int index = owned.Count;
            owned.Add(item);
            return Publish(new ItemChange(ItemChangeKind.Added, item.Id, null, index, EquippedId, EquippedId));
        }

        private ItemResult Remove(Guid id, bool enforceReleasePolicy)
        {
            if (InCallback) return new ItemResult(ItemStatus.ReentrantOperation);
            if (id == Guid.Empty) return new ItemResult(ItemStatus.InvalidId);
            int index = IndexOf(id);
            if (index < 0) return new ItemResult(ItemStatus.NotOwned);

            var previous = EquippedId;
            if (IsEquipped(id))
            {
                if (enforceReleasePolicy && !CanRelease()) return new ItemResult(ItemStatus.EquipmentLocked);
                EquippedId = null;
            }
            owned.RemoveAt(index);
            return Publish(new ItemChange(ItemChangeKind.Removed, id, index, null, previous, EquippedId));
        }

        private ItemResult Publish(ItemChange change)
        {
            notifying = true;
            try { publisher.Publish(Changes, change); }
            finally { notifying = false; }
            return new ItemResult(ItemStatus.Changed);
        }

        private sealed class Settlement : IItemSettlement
        {
            private readonly PlayerItems owner;
            public Settlement(PlayerItems owner) => this.owner = owner;
            public ItemResult Add(ItemInstance item) => owner.Add(item);
            public ItemResult Remove(Guid id) => owner.Remove(id, enforceReleasePolicy: false);
        }
    }
}
