using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace VintageFluxworks.Firebox;

/// <summary>
/// Block class for the Firebox (and base of the Large Firebox mouth): opens the GUI, steps aside for
/// igniters, and spawns fire particles.
/// <para>
/// Particles: the blocktype's own <c>particleProperties</c> spawn at the top middle (smoke over the grate)
/// and only while the block above is air. <c>attributes.mouthParticles</c> spawn at
/// <c>attributes.mouthParticlePos</c>, given in shape units of the north-facing shape and rotated with the block.
/// </para>
/// </summary>
public class BlockFirebox : Block
{
    private AdvancedParticleProperties[] mouthParticles;
    private Vec3f mouthOffset;

    public bool IsLit => Variant?["state"] == "lit";

    public override void OnLoaded(ICoreAPI api)
    {
        base.OnLoaded(api);

        mouthParticles = Attributes?["mouthParticles"].AsObject<AdvancedParticleProperties[]>(null, Code.Domain);
        if (mouthParticles != null)
        {
            foreach (AdvancedParticleProperties p in mouthParticles) p.Init(api);
        }
        mouthOffset = ComputeMouthOffset(Attributes?["mouthParticlePos"].AsArray<float>(null));
    }

    /// <summary>
    /// The block's front points opposite its <c>side</c> variant (a player looking north places a
    /// <c>-north</c> block whose front faces them, i.e. south). Shapes are modelled front-north.
    /// </summary>
    public static BlockFacing FrontFacing(Block block)
    {
        string side = block.Variant?["side"];
        return side == null ? BlockFacing.NORTH : BlockFacing.FromCode(side).Opposite;
    }

    private Vec3f ComputeMouthOffset(float[] shapePos)
    {
        if (shapePos == null || shapePos.Length != 3) return null;

        // Shape units (front-north model) -> block units relative to the block centre
        float right = shapePos[0] / 16f - 0.5f;     // +x in the model
        float up = shapePos[1] / 16f;
        float out_ = 0.5f - shapePos[2] / 16f;      // distance in front of the block centre
        BlockFacing front = FrontFacing(this);
        // Model +x maps to the world axis 90° clockwise of the front (front north -> +x east).
        Vec3i f = front.Normali;
        float rx = -f.Z, rz = f.X;
        return new Vec3f(0.5f + f.X * out_ + rx * right, up, 0.5f + f.Z * out_ + rz * right);
    }

    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (blockSel == null || !world.Claims.TryAccess(byPlayer, blockSel.Position, EnumBlockAccessFlags.Use))
        {
            return false;
        }

        if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is not BlockEntityFireboxBase be)
        {
            return base.OnBlockInteractStart(world, byPlayer, blockSel);
        }

        // Holding a torch or firestarter at an ignitable firebox: let the item do the lighting.
        if (IsIgniter(byPlayer.InventoryManager.ActiveHotbarSlot?.Itemstack)
            && be.GetIgnitableState(0) == EnumIgniteState.Ignitable)
        {
            return false;
        }

        return be.OnPlayerRightClick(byPlayer, blockSel);
    }

    public static bool IsIgniter(ItemStack stack)
    {
        if (stack == null) return false;
        if (stack.Collectible is ItemFirestarter) return true;
        return stack.Block != null && stack.Block.HasBehavior<BlockBehaviorCanIgnite>();
    }

    public override bool ShouldReceiveClientParticleTicks(IWorldAccessor world, IPlayer player, BlockPos pos, out bool isWindAffected)
    {
        isWindAffected = true;
        return IsLit;
    }

    public override void OnAsyncClientParticleTick(IAsyncParticleManager manager, BlockPos pos, float windAffectednessAtPos, float secondsTicking)
    {
        if (!IsLit) return;

        if (ParticleProperties != null && IsClearAbove(manager.BlockAccess, pos))
        {
            base.OnAsyncClientParticleTick(manager, pos, windAffectednessAtPos, secondsTicking);
        }

        if (mouthParticles != null && mouthOffset != null)
        {
            foreach (AdvancedParticleProperties p in mouthParticles)
            {
                p.WindAffectednesAtPos = windAffectednessAtPos;
                p.basePos.X = pos.X + mouthOffset.X;
                p.basePos.Y = pos.InternalY + mouthOffset.Y;
                p.basePos.Z = pos.Z + mouthOffset.Z;
                manager.Spawn(p);
            }
        }
    }

    public static bool IsClearAbove(IBlockAccessor blockAccess, BlockPos pos)
    {
        Block above = blockAccess.GetBlock(pos.UpCopy());
        return above == null || above.Id == 0;
    }
}
