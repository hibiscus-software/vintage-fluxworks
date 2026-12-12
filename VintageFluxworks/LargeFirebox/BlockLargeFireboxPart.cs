using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace VintageFluxworks.LargeFirebox;

/// <summary>
/// A Large Firebox part (casing, grate, outlet). Tells any nearby controller to re-check its structure
/// when the part is placed or removed, so forming and breaking happen within one tick instead of waiting
/// for the periodic check.
/// </summary>
public class BlockLargeFireboxPart : Block
{
    public override void OnBlockPlaced(IWorldAccessor world, BlockPos blockPos, ItemStack byItemStack = null)
    {
        base.OnBlockPlaced(world, blockPos, byItemStack);
        NotifyControllers(world, blockPos);
    }

    public override void OnBlockRemoved(IWorldAccessor world, BlockPos pos)
    {
        base.OnBlockRemoved(world, pos);
        NotifyControllers(world, pos);
    }

    /// <summary>
    /// Any part is within 2 blocks horizontally and 1 vertically of its mouth, whatever the facing.
    /// </summary>
    public static void NotifyControllers(IWorldAccessor world, BlockPos pos)
    {
        if (world.Side != EnumAppSide.Server) return;

        var p = new BlockPos(pos.dimension);
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -2; dx <= 2; dx++)
        for (int dz = -2; dz <= 2; dz++)
        {
            p.Set(pos.X + dx, pos.Y + dy, pos.Z + dz);
            if (world.BlockAccessor.GetBlockEntity(p) is BlockEntityLargeFirebox controller)
            {
                controller.MarkStructureDirty();
            }
        }
    }
}
