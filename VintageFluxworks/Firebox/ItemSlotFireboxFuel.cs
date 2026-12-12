using Vintagestory.API.Common;

namespace VintageFluxworks.Firebox;

/// <summary>A slot that only accepts fuel the owning firebox can burn.</summary>
public class ItemSlotFireboxFuel : ItemSlot
{
    private readonly BlockEntityFireboxBase owner;

    public ItemSlotFireboxFuel(InventoryBase inventory, BlockEntityFireboxBase owner) : base(inventory)
    {
        this.owner = owner;
    }

    public override bool CanHold(ItemSlot sourceSlot)
    {
        return owner.IsValidFuel(sourceSlot?.Itemstack) && base.CanHold(sourceSlot);
    }

    public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge)
    {
        return owner.IsValidFuel(sourceSlot?.Itemstack) && base.CanTakeFrom(sourceSlot, priority);
    }
}
