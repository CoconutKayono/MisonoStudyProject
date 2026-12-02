using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Study.Events;

namespace Study.Items.Tests
{
    public sealed class PlayerItemsTests : IEventDiagnostics
    {
        private sealed class ReleasePolicy : IEquipmentReleasePolicy
        {
            public Func<Guid, bool> Check = _ => true;
            public bool CanRelease(Guid id) => Check(id);
        }

        private PlayerItems items;
        private IEventBus bus;
        private readonly List<Exception> reports = new List<Exception>();
        private bool failDiagnostics;

        void IEventDiagnostics.ReportSubscriberException<T>(EventTopic<T> topic, Action<T> handler, Exception error)
        {
            reports.Add(error);
            if (failDiagnostics) throw new InvalidOperationException("Diagnostic sink failed");
        }

        [TearDown]
        public void CheckForUnexpectedListenerFailures() => Assert.That(reports, Is.Empty);

        private IItemSettlement settlement;
        private ReleasePolicy policy;
        private ItemInstance swordA, ore, swordB;
        private readonly List<ItemChange> changes = new List<ItemChange>();

        [SetUp]
        public void SetUp()
        {
            var sword = new ItemDefinition(1703, "Iron sword", new EquipmentConfig());
            swordA = ItemInstance.Create(sword);
            swordB = ItemInstance.Create(sword);
            ore = ItemInstance.Create(new ItemDefinition(41, "Ore"));
            policy = new ReleasePolicy();
            reports.Clear();
            failDiagnostics = false;
            bus = new EventBus(this);
            items = new PlayerItems(bus, out settlement, policy);
            settlement.Add(swordA);
            settlement.Add(ore);
            settlement.Add(swordB);
            changes.Clear();
            bus.Subscribe(items.Changes, changes.Add);
        }

        [Test]
        public void SameDefinitionHasDistinctIdentityAndEachIdRoundTrips()
        {
            Assert.That(swordA.Definition, Is.SameAs(swordB.Definition));
            Assert.That(swordA.Id, Is.Not.EqualTo(swordB.Id));
            Assert.That(Guid.TryParse(swordA.Id.ToString(), out var id), Is.True);
            Assert.That(id, Is.Not.EqualTo(Guid.Empty));
            var restored = ItemInstance.Restore(id, swordA.Definition);
            Assert.That(restored.Id, Is.EqualTo(swordA.Id));
            Assert.That(restored.Definition.Id, Is.EqualTo(1703));
            Assert.That(items.TryGetOwned(id, out var found), Is.True);
            Assert.That(found, Is.SameAs(swordA));
            Assert.That(settlement.Add(restored).Status, Is.EqualTo(ItemStatus.AlreadyOwned));
            Assert.That(items.Owned, Is.EqualTo(new[] { swordA, ore, swordB }));
            Assert.That(changes, Is.Empty);
        }

        [Test]
        public void EmptyGuidCannotBeRestored()
        {
            Assert.Throws<ArgumentException>(() => ItemInstance.Restore(Guid.Empty, swordA.Definition));
        }

        [Test]
        public void ReconstructOrderedEntriesAndResolveHandByOriginalId()
        {
            items.MoveBefore(swordB.Id, swordA.Id);
            items.Equip(swordA.Id);
            var restored = new PlayerItems(bus, out var acquisition);
            foreach (var entry in items.Owned)
            {
                Assert.That(Guid.TryParse(entry.Id.ToString(), out var id), Is.True);
                var instance = ItemInstance.Restore(id, entry.Definition);
                Assert.That(acquisition.Add(instance).Status, Is.EqualTo(ItemStatus.Changed));
            }
            Assert.That(restored.Equip(items.EquippedId.Value).Status, Is.EqualTo(ItemStatus.Changed));
            Assert.That(restored.Owned.Select(item => item.Id),
                Is.EqualTo(new[] { swordB.Id, swordA.Id, ore.Id }));
            Assert.That(restored.GetPossessedItems().Select(item => item.Id),
                Is.EqualTo(new[] { swordB.Id, ore.Id }));
            Assert.That(restored.TryGetOwned(swordA.Id, out var handItem), Is.True);
            Assert.That(handItem, Is.Not.SameAs(swordA));
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        public void NonPositiveDefinitionIdIsRejected(int id)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ItemDefinition(id, "Ore"));
        }

        [TestCase(1)]
        [TestCase(int.MaxValue)]
        public void PositiveDefinitionKeyIsIndependentOfEquipmentCapability(int id)
        {
            var material = new ItemDefinition(id, "Ore");
            var tool = new ItemDefinition(id, "Tool", new EquipmentConfig());
            Assert.That(material.Id, Is.EqualTo(id));
            Assert.That(tool.Id, Is.EqualTo(id));
            Assert.That(material.IsEquippable, Is.False);
            Assert.That(tool.IsEquippable, Is.True);
        }

        [Test]
        public void InvalidDefinitionDataIsRejected()
        {
            Assert.Throws<ArgumentException>(() => new ItemDefinition(ore.Definition.Id, ""));
            Assert.Throws<ArgumentNullException>(() => ItemInstance.Create(null));
        }

        [Test]
        public void OwnershipViewIsReadOnlyAndBagSnapshotDoesNotChange()
        {
            var owned = items.Owned;
            var previousBag = items.GetPossessedItems();
            Assert.Throws<NotSupportedException>(() => ((IList<ItemInstance>)owned).RemoveAt(0));
            items.Equip(swordA.Id);
            items.Remove(ore.Id);
            Assert.That(previousBag, Is.EqualTo(new[] { swordA, ore, swordB }));
            Assert.That(owned, Is.EqualTo(new[] { swordA, swordB }));
            Assert.That(items.GetPossessedItems(), Is.EqualTo(new[] { swordB }));
            Assert.That(items.IsPossessed(swordA.Id), Is.False);
            Assert.That(items.IsPossessed(ore.Id), Is.False);
            Assert.That(items.IsPossessed(swordB.Id), Is.True);
        }

        [Test]
        public void AcquireAppendsAndMissingOrRepeatedRemovalsHaveDefinedResults()
        {
            var extra = ItemInstance.Create(ore.Definition);
            Assert.That(settlement.Add(extra).Status, Is.EqualTo(ItemStatus.Changed));
            Assert.That(changes.Single().OldIndex, Is.Null);
            Assert.That(changes.Single().NewIndex, Is.EqualTo(3));
            Assert.That(settlement.Add(extra).Status, Is.EqualTo(ItemStatus.AlreadyOwned));
            Assert.That(items.Remove(extra.Id).Status, Is.EqualTo(ItemStatus.Changed));
            Assert.That(settlement.Remove(extra.Id).Status, Is.EqualTo(ItemStatus.NotOwned));
            Assert.That(items.TryGetOwned(extra.Id, out var missing), Is.False);
            Assert.That(missing, Is.Null);
            Assert.That(changes.Count, Is.EqualTo(2));
        }

        [Test]
        public void ReplaceAndUnequipPreserveOwnershipOrder()
        {
            Assert.That(ore.Definition.IsEquippable, Is.False);
            Assert.That(items.CanEquip(swordA.Id), Is.True);
            items.Equip(swordA.Id);
            Assert.That(items.IsEquipped(swordA.Id), Is.True);
            Assert.That(items.Equip(swordB.Id).Status, Is.EqualTo(ItemStatus.Changed));
            var replace = changes.Last();
            Assert.That(replace.Kind, Is.EqualTo(ItemChangeKind.EquipmentChanged));
            Assert.That(replace.PreviousEquipment, Is.EqualTo(swordA.Id));
            Assert.That(replace.CurrentEquipment, Is.EqualTo(swordB.Id));
            Assert.That(items.GetPossessedItems(), Is.EqualTo(new[] { swordA, ore }));
            items.Unequip();
            Assert.That(items.EquippedId, Is.Null);
            Assert.That(items.GetPossessedItems(), Is.EqualTo(new[] { swordA, ore, swordB }));
            Assert.That(changes.Count, Is.EqualTo(3));
        }

        [Test]
        public void InvalidCommandsLeaveAllStateAndEventsUnchanged()
        {
            items.Equip(swordA.Id);
            changes.Clear();
            var unknown = Guid.NewGuid();
            Assert.That(settlement.Add(null).Status, Is.EqualTo(ItemStatus.InvalidItem));
            Assert.That(items.Equip(Guid.Empty).Status, Is.EqualTo(ItemStatus.InvalidId));
            Assert.That(items.Remove(Guid.Empty).Status, Is.EqualTo(ItemStatus.InvalidId));
            Assert.That(settlement.Remove(Guid.Empty).Status, Is.EqualTo(ItemStatus.InvalidId));
            Assert.That(items.Equip(unknown).Status, Is.EqualTo(ItemStatus.NotOwned));
            Assert.That(items.CanEquip(ore.Id), Is.False);
            Assert.That(items.Equip(ore.Id).Status, Is.EqualTo(ItemStatus.NotEquippable));
            Assert.That(items.MoveBefore(default, null).Status, Is.EqualTo(ItemStatus.InvalidId));
            Assert.That(items.MoveBefore(ore.Id, Guid.Empty).Status, Is.EqualTo(ItemStatus.InvalidId));
            Assert.That(items.MoveBefore(ore.Id, unknown).Status, Is.EqualTo(ItemStatus.AnchorNotOwned));
            Assert.That(items.MoveBefore(unknown, null).Status, Is.EqualTo(ItemStatus.NotOwned));
            Assert.That(items.EquippedId, Is.EqualTo(swordA.Id));
            Assert.That(items.Owned, Is.EqualTo(new[] { swordA, ore, swordB }));
            Assert.That(changes, Is.Empty);
        }

        [Test]
        public void RepeatedEquipmentAndNoOpMovesSucceedSilently()
        {
            Assert.That(items.Unequip().Status, Is.EqualTo(ItemStatus.Unchanged));
            items.Equip(swordA.Id);
            changes.Clear();
            policy.Check = _ => false;
            Assert.That(items.Equip(swordA.Id).Status, Is.EqualTo(ItemStatus.Unchanged));
            Assert.That(items.MoveBefore(ore.Id, ore.Id).Status, Is.EqualTo(ItemStatus.Unchanged));
            Assert.That(items.MoveBefore(swordA.Id, ore.Id).Status, Is.EqualTo(ItemStatus.Unchanged));
            Assert.That(items.MoveBefore(swordB.Id, null).Status, Is.EqualTo(ItemStatus.Unchanged));
            Assert.That(changes, Is.Empty);
        }

        [Test]
        public void SortUsesOwnedAnchorsAcrossHiddenEquipmentAndSupportsBothDirectionsAndAppend()
        {
            items.Equip(swordA.Id);
            items.MoveBefore(swordB.Id, ore.Id);
            Assert.That(items.GetPossessedItems(), Is.EqualTo(new[] { swordB, ore }));
            Assert.That(changes.Last().OldIndex, Is.EqualTo(2));
            Assert.That(changes.Last().NewIndex, Is.EqualTo(1));
            items.MoveBefore(swordA.Id, ore.Id);
            Assert.That(items.Owned, Is.EqualTo(new[] { swordB, swordA, ore }));
            items.MoveBefore(swordB.Id, null);
            Assert.That(items.Owned, Is.EqualTo(new[] { swordA, ore, swordB }));
            Assert.That(items.EquippedId, Is.EqualTo(swordA.Id));
            Assert.That(changes.Count, Is.EqualTo(4));
        }

        [Test]
        public void LockedEquipmentRejectsPlayerReleaseButAllowsTargetedSettlement()
        {
            items.Equip(swordA.Id);
            policy.Check = id => id != swordA.Id;
            changes.Clear();
            Assert.That(items.CanEquip(swordB.Id), Is.False);
            Assert.That(items.Equip(swordB.Id).Status, Is.EqualTo(ItemStatus.EquipmentLocked));
            Assert.That(items.Unequip().Status, Is.EqualTo(ItemStatus.EquipmentLocked));
            Assert.That(items.Remove(swordA.Id).Status, Is.EqualTo(ItemStatus.EquipmentLocked));
            Assert.That(changes, Is.Empty);
            Assert.That(items.Owned.Count, Is.EqualTo(3));
            Assert.That(items.Remove(ore.Id).Succeeded, Is.True);
            Assert.That(items.EquippedId, Is.EqualTo(swordA.Id));
            Assert.That(settlement.Remove(swordA.Id).Status, Is.EqualTo(ItemStatus.Changed));
            Assert.That(items.EquippedId, Is.Null);
            Assert.That(items.Owned, Is.EqualTo(new[] { swordB }));
            items.Equip(swordB.Id);
            Assert.That(settlement.Remove(swordA.Id).Status, Is.EqualTo(ItemStatus.NotOwned));
            Assert.That(items.IsEquipped(swordB.Id), Is.True);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RemovingEquipmentDeliversOneCommittedChange(bool byPlayer)
        {
            items.Equip(swordB.Id);
            changes.Clear();
            bool? ownedDuringDelivery = null;
            Guid? handDuringDelivery = swordB.Id;
            bus.Subscribe(items.Changes, change =>
            {
                handDuringDelivery = items.EquippedId;
                ownedDuringDelivery = items.TryGetOwned(swordB.Id, out _);
            });
            var result = byPlayer ? items.Remove(swordB.Id) : settlement.Remove(swordB.Id);
            Assert.That(result.Status, Is.EqualTo(ItemStatus.Changed));
            Assert.That(handDuringDelivery, Is.Null);
            Assert.That(ownedDuringDelivery, Is.False);
            var removal = changes.Single();
            Assert.That(removal.Kind, Is.EqualTo(ItemChangeKind.Removed));
            Assert.That(removal.ItemId, Is.EqualTo(swordB.Id));
            Assert.That(removal.PreviousEquipment, Is.EqualTo(swordB.Id));
            Assert.That(removal.CurrentEquipment, Is.Null);
            Assert.That(removal.OldIndex, Is.EqualTo(2));
            Assert.That(removal.NewIndex, Is.Null);
        }

        [Test]
        public void ObserversCanQueryButCannotModifyTheStateBeingPublished()
        {
            var statuses = new List<ItemStatus>();
            bool? canEquip = null;
            bus.Subscribe(items.Changes, change =>
            {
                canEquip = items.CanEquip(swordB.Id);
                statuses.Add(items.Equip(swordB.Id).Status);
                statuses.Add(items.Unequip().Status);
                statuses.Add(items.Remove(ore.Id).Status);
                statuses.Add(items.MoveBefore(swordB.Id, null).Status);
                statuses.Add(settlement.Remove(swordA.Id).Status);
                statuses.Add(settlement.Add(ItemInstance.Create(ore.Definition)).Status);
            });
            var observed = new List<Guid?>();
            bus.Subscribe(items.Changes, change => observed.Add(items.EquippedId));
            var result = items.Equip(swordA.Id);
            Assert.That(result.Status, Is.EqualTo(ItemStatus.Changed));
            Assert.That(canEquip, Is.True);
            Assert.That(statuses.Count, Is.EqualTo(6));
            Assert.That(statuses, Is.All.EqualTo(ItemStatus.ReentrantOperation));
            Assert.That(observed, Is.EqualTo(new Guid?[] { swordA.Id }));
            Assert.That(changes.Count, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ListenerExceptionDoesNotRollBackCommitOrSkipOtherSubscribers(bool diagnosticSinkThrows)
        {
            var problem = new InvalidOperationException("Listener failure");
            Action<ItemChange> faulty = _ => throw problem;
            failDiagnostics = diagnosticSinkThrows;
            int deliveries = 0;
            var subscription = bus.Subscribe(items.Changes, faulty);
            bus.Subscribe(items.Changes, _ => deliveries++);
            var result = items.Equip(swordA.Id);
            Assert.That(result.Status, Is.EqualTo(ItemStatus.Changed));
            Assert.That(reports.Single(), Is.SameAs(problem));
            reports.Clear();
            Assert.That(items.EquippedId, Is.EqualTo(swordA.Id));
            subscription.Dispose();
            Assert.That(items.Unequip().Status, Is.EqualTo(ItemStatus.Changed));
            Assert.That(deliveries, Is.EqualTo(2));
        }

        [Test]
        public void SharedBusIsolatesPlayersEvenWithIdenticalItemIds()
        {
            var other = new PlayerItems(bus, out var otherSettlement);
            var otherChanges = new List<ItemChange>();
            bus.Subscribe(other.Changes, otherChanges.Add);
            otherSettlement.Add(ItemInstance.Restore(swordA.Id, swordA.Definition));
            other.Equip(swordA.Id);
            Assert.That(changes, Is.Empty);
            items.Equip(swordA.Id);
            Assert.That(changes.Single().Kind, Is.EqualTo(ItemChangeKind.EquipmentChanged));
            Assert.That(otherChanges.Select(change => change.Kind),
                Is.EqualTo(new[] { ItemChangeKind.Added, ItemChangeKind.EquipmentChanged }));
        }

        [Test]
        public void NestedWriteToOtherPlayerSucceedsWhileWriteBackToPublishingPlayerIsRejected()
        {
            var other = new PlayerItems(bus, out var otherSettlement);
            otherSettlement.Add(swordB);
            var order = new List<string>();
            ItemStatus? otherStatus = null;
            ItemStatus? writeBack = null;
            bus.Subscribe(items.Changes, change =>
            {
                order.Add("A starts");
                otherStatus = other.Equip(swordB.Id).Status;
                order.Add("A resumes");
            });
            bus.Subscribe(other.Changes, change =>
            {
                order.Add("B");
                writeBack = settlement.Remove(swordA.Id).Status;
            });
            bus.Subscribe(items.Changes, change => order.Add("A finishes"));

            Assert.That(items.Equip(swordA.Id).Status, Is.EqualTo(ItemStatus.Changed));
            Assert.That(otherStatus, Is.EqualTo(ItemStatus.Changed));
            Assert.That(writeBack, Is.EqualTo(ItemStatus.ReentrantOperation));
            Assert.That(items.EquippedId, Is.EqualTo(swordA.Id));
            Assert.That(other.EquippedId, Is.EqualTo(swordB.Id));
            Assert.That(changes.Count, Is.EqualTo(1));
            Assert.That(order, Is.EqualTo(new[] { "A starts", "B", "A resumes", "A finishes" }));
        }

        [Test]
        public void ReleasePolicyCannotMutateDuringValidationAndAnExceptionLeavesPriorStateIntact()
        {
            items.Equip(swordA.Id);
            ItemStatus nested = default;
            policy.Check = id =>
            {
                nested = settlement.Remove(id).Status;
                throw new InvalidOperationException("Policy failure");
            };
            Assert.Throws<InvalidOperationException>(() => items.Equip(swordB.Id));
            Assert.That(nested, Is.EqualTo(ItemStatus.ReentrantOperation));
            Assert.That(items.EquippedId, Is.EqualTo(swordA.Id));
            Assert.That(items.Owned.Count, Is.EqualTo(3));
            Assert.That(changes.Count, Is.EqualTo(1));
            policy.Check = _ => true;
            Assert.That(items.Equip(swordB.Id).Succeeded, Is.True);
        }
    }
}
