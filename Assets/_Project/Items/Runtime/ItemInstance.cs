using System;

namespace Study.Items
{
    public sealed class ItemInstance
    {
        public Guid Id { get; }
        public ItemDefinition Definition { get; }

        private ItemInstance(Guid id, ItemDefinition definition)
        {
            if (id == Guid.Empty)
                throw new ArgumentException("An instance ID is required.", nameof(id));
            Id = id;
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        }

        public static ItemInstance Create(ItemDefinition definition) =>
            new ItemInstance(Guid.NewGuid(), definition);

        public static ItemInstance Restore(Guid id, ItemDefinition definition) =>
            new ItemInstance(id, definition);
    }
}
