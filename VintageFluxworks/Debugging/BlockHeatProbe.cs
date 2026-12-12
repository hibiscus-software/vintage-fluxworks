using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using VintageFluxworks.Heat;

namespace VintageFluxworks.Debugging;

/// <summary>
/// Creative-only test consumer: reads <see cref="IFluxHeatSource"/> from the block below, the same way a
/// future machine will. Shows the reading in the look-at tooltip and prints it to chat on right-click.
/// </summary>
public class BlockHeatProbe : Block
{
    public static string Describe(IWorldAccessor world, BlockPos pos)
    {
        if (world.BlockAccessor.GetBlockEntity(pos.DownCopy()) is not IFluxHeatSource source)
        {
            return Lang.Get("vintagefluxworks:heatprobe-nosource");
        }
        return Lang.Get("vintagefluxworks:heatprobe-reading",
            source.GetHeatOutput(BlockFacing.UP).ToString("0.00", GlobalConstants.DefaultCultureInfo),
            source.Temperature.ToString("0", GlobalConstants.DefaultCultureInfo));
    }

    public override string GetPlacedBlockInfo(IWorldAccessor world, BlockPos pos, IPlayer forPlayer)
    {
        var sb = new StringBuilder(base.GetPlacedBlockInfo(world, pos, forPlayer));
        sb.AppendLine(Describe(world, pos));
        return sb.ToString();
    }

    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (world.Api is ICoreClientAPI capi)
        {
            capi.ShowChatMessage(Describe(world, blockSel.Position));
        }
        return true;
    }
}
