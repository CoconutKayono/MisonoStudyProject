using System;

namespace Study.Items
{
    /// <summary>Presence grants the single hand-equipment capability.</summary>
    public sealed class EquipmentConfig { }

    public sealed class ItemDefinition
    {
        /// <summary>Stable, positive configuration key, independent of list order and capabilities.</summary>
        public int Id { get; }
        public string DisplayName { get; }
        public EquipmentConfig Equipment { get; }
        public bool IsEquippable => Equipment != null;

        public ItemDefinition(int id, string displayName, EquipmentConfig equipment = null)
        {
            if (id <= 0)
                throw new ArgumentOutOfRangeException(nameof(id), id, "Definition IDs must be positive.");
            if (string.IsNullOrWhiteSpace(displayName))
                throw new ArgumentException("A display name is required.", nameof(displayName));

            Id = id;
            DisplayName = displayName;
            Equipment = equipment;
        }
    }
}
