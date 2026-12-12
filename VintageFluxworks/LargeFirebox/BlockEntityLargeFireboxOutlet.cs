using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using VintageFluxworks.Firebox;
using VintageFluxworks.Heat;

namespace VintageFluxworks.LargeFirebox;

/// <summary>
/// Offers the Large Firebox's heat on its top face by forwarding to the controller it is linked to.
/// The controller sets and clears the link as the structure forms and breaks.
/// </summary>
public class BlockEntityLargeFireboxOutlet : BlockEntity, IFluxHeatSource
{
    private BlockPos controllerPos;

    public BlockEntityLargeFirebox Controller
    {
        get
        {
            if (controllerPos == null || Api == null) return null;
            var controller = Api.World.BlockAccessor.GetBlockEntity(controllerPos) as BlockEntityLargeFirebox;
            // Only trust a controller that is formed and really uses this block as its outlet.
            return controller != null && controller.Formed && Pos.Equals(controller.OutletPos) ? controller : null;
        }
    }

    public float Temperature => Controller?.Temperature ?? BlockEntityFireboxBase.AmbientTemperature;

    public float GetHeatOutput(BlockFacing toFace)
    {
        return toFace == BlockFacing.UP ? Controller?.HeatOutput ?? 0f : 0f;
    }

    public void SetController(BlockPos pos)
    {
        controllerPos = pos.Copy();
        MarkDirty();
    }

    public void ClearController()
    {
        if (controllerPos == null) return;
        controllerPos = null;
        MarkDirty();
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        if (controllerPos != null)
        {
            tree.SetInt("controllerX", controllerPos.X);
            tree.SetInt("controllerY", controllerPos.Y);
            tree.SetInt("controllerZ", controllerPos.Z);
        }
        else
        {
            tree.RemoveAttribute("controllerX");
            tree.RemoveAttribute("controllerY");
            tree.RemoveAttribute("controllerZ");
        }
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
    {
        base.FromTreeAttributes(tree, worldAccessForResolve);
        controllerPos = tree.HasAttribute("controllerX")
            ? new BlockPos(tree.GetInt("controllerX"), tree.GetInt("controllerY"), tree.GetInt("controllerZ"), Pos?.dimension ?? 0)
            : null;
    }

    public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
    {
        base.GetBlockInfo(forPlayer, dsc);
        BlockEntityLargeFirebox controller = Controller;
        if (controller == null)
        {
            dsc.AppendLine(Lang.Get("vintagefluxworks:largefirebox-outlet-unlinked"));
            return;
        }
        dsc.AppendLine(Lang.Get("vintagefluxworks:firebox-temperature", BlockEntityFireboxBase.FormatTemperature(controller.Temperature)));
        dsc.AppendLine(Lang.Get("vintagefluxworks:firebox-heatoutput", controller.HeatOutput.ToString("0.0", GlobalConstants.DefaultCultureInfo)));
    }
}
