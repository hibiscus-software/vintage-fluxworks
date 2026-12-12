using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using VintageFluxworks.Firebox;

namespace VintageFluxworks.LargeFirebox;

/// <summary>The heat outlet on top of the Large Firebox. While lit, smoke rises from it if the block above is air.</summary>
public class BlockLargeFireboxOutlet : BlockLargeFireboxPart
{
    private bool IsLit => Variant?["state"] == "lit";

    public override bool ShouldReceiveClientParticleTicks(IWorldAccessor world, IPlayer player, BlockPos pos, out bool isWindAffected)
    {
        isWindAffected = true;
        return IsLit && ParticleProperties != null;
    }

    public override void OnAsyncClientParticleTick(IAsyncParticleManager manager, BlockPos pos, float windAffectednessAtPos, float secondsTicking)
    {
        if (IsLit && BlockFirebox.IsClearAbove(manager.BlockAccess, pos))
        {
            base.OnAsyncClientParticleTick(manager, pos, windAffectednessAtPos, secondsTicking);
        }
    }
}
