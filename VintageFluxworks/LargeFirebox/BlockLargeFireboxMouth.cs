using Vintagestory.API.Common;
using VintageFluxworks.Firebox;

namespace VintageFluxworks.LargeFirebox;

/// <summary>
/// The Large Firebox mouth (controller). Behaves like the Firebox block, plus: sneak + right-click with an
/// empty hand on an unformed structure highlights the missing blocks.
/// </summary>
public class BlockLargeFireboxMouth : BlockFirebox
{
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (blockSel != null
            && byPlayer.Entity.Controls.ShiftKey
            && byPlayer.InventoryManager.ActiveHotbarSlot?.Empty != false
            && world.BlockAccessor.GetBlockEntity(blockSel.Position) is BlockEntityLargeFirebox { Formed: false } be)
        {
            be.ToggleHighlightMissing(byPlayer);
            return true;
        }

        return base.OnBlockInteractStart(world, byPlayer, blockSel);
    }
}
