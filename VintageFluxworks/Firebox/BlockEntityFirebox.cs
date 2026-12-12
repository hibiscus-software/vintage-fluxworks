using Vintagestory.API.MathTools;
using VintageFluxworks.Heat;

namespace VintageFluxworks.Firebox;

/// <summary>The single-block Firebox. One fuel slot; offers heat to the block above it.</summary>
public class BlockEntityFirebox : BlockEntityFireboxBase, IFluxHeatSource
{
    public override string InventoryClassName => "vintagefluxworks-firebox";

    protected override string DialogTitleKey => "vintagefluxworks:firebox-title";

    public BlockEntityFirebox() : base(1)
    {
    }

    public float GetHeatOutput(BlockFacing toFace)
    {
        return toFace == BlockFacing.UP ? HeatOutput : 0f;
    }

    protected override void UpdateBlockVariants()
    {
        SetStateVariant(Pos, Api.World.BlockAccessor.GetBlock(Pos), Lit);
    }
}
