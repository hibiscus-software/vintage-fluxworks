using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using VintageFluxworks.Firebox;

namespace VintageFluxworks.LargeFirebox;

/// <summary>
/// Controller of the 3×3×3 Large Firebox, living in the mouth block. Holds the fuel and all state,
/// checks the structure, and swaps the mouth, grate and outlet between lit and unlit.
/// Heat is offered by the outlet's block entity, which forwards to <see cref="HeatOutput"/>.
/// </summary>
public class BlockEntityLargeFirebox : BlockEntityFireboxBase
{
    public const int FuelSlots = 4;
    private const int HighlightSlotId = 4711;
    private const int HighlightDurationMs = 10000;

    private enum Part { Casing = 1, Grate = 2, Outlet = 3 }

    /// <summary>
    /// Structure offsets for a mouth whose front faces north: x right, y up, z = depth behind the mouth (+Z).
    /// </summary>
    private static readonly (int x, int y, int z, Part part)[] Layout = BuildLayout();

    private int structureCheckIntervalMs = 3000;
    private long lastStructureCheckMs;
    private bool structureDirty = true;

    private BlockPos[] partPositions;
    private BlockPos gratePos, outletPos;
    private long highlightCallbackId;
    private IPlayer highlightedFor;

    public bool Formed { get; private set; }
    public int MissingBlocks { get; private set; } = Layout.Length;
    public BlockPos OutletPos => outletPos;

    public BlockEntityLargeFirebox() : base(FuelSlots)
    {
    }

    public override string InventoryClassName => "vintagefluxworks-largefirebox";
    protected override string DialogTitleKey => "vintagefluxworks:largefirebox-title";
    protected override bool LargeDialog => true;

    public override bool CanBurn => Formed;

    private static (int, int, int, Part)[] BuildLayout()
    {
        var list = new List<(int, int, int, Part)>();
        for (int y = -1; y <= 1; y++)
        for (int z = 0; z <= 2; z++)
        for (int x = -1; x <= 1; x++)
        {
            if (x == 0 && y == 0 && z == 0) continue;               // the mouth itself
            Part part = (x, y, z) switch
            {
                (0, 0, 1) => Part.Grate,
                (0, 1, 1) => Part.Outlet,
                _ => Part.Casing
            };
            list.Add((x, y, z, part));
        }
        return list.ToArray();
    }

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        ComputePartPositions();
    }

    protected override void LoadTunables(JsonObject attr)
    {
        base.LoadTunables(attr);
        if (attr == null) return;
        structureCheckIntervalMs = attr["structureCheckIntervalMs"].AsInt(structureCheckIntervalMs);
    }

    #region Structure

    /// <summary>Rotates the layout by the mouth's facing. The structure extends behind the front.</summary>
    private void ComputePartPositions()
    {
        BlockFacing front = BlockFirebox.FrontFacing(Block);
        Vec3i back = front.Opposite.Normali;
        // Layout +x is to the right of a north-facing front (east). Rotate it with the facing.
        var right = new Vec3i(-front.Normali.Z, 0, front.Normali.X);

        partPositions = new BlockPos[Layout.Length];
        for (int i = 0; i < Layout.Length; i++)
        {
            var (x, y, z, part) = Layout[i];
            var p = Pos.AddCopy(x * right.X + z * back.X, y, x * right.Z + z * back.Z);
            partPositions[i] = p;
            if (part == Part.Grate) gratePos = p;
            if (part == Part.Outlet) outletPos = p;
        }
    }

    /// <summary>Requests a structure check on the next server tick (called when a part is placed or removed).</summary>
    public void MarkStructureDirty() => structureDirty = true;

    private static bool Matches(Block block, Part part)
    {
        if (block?.Code == null || block.Code.Domain != VintageFluxworksModSystem.Domain) return false;
        string path = block.Code.Path;
        return part switch
        {
            Part.Casing => path == "largefirebox-casing",
            Part.Grate => path.StartsWith("largefirebox-grate-"),
            Part.Outlet => path.StartsWith("largefirebox-outlet-"),
            _ => false
        };
    }

    private List<BlockPos> FindMissing()
    {
        var missing = new List<BlockPos>();
        IBlockAccessor ba = Api.World.BlockAccessor;
        for (int i = 0; i < Layout.Length; i++)
        {
            if (!Matches(ba.GetBlock(partPositions[i]), Layout[i].part)) missing.Add(partPositions[i]);
        }
        return missing;
    }

    private void CheckStructure()
    {
        structureDirty = false;
        lastStructureCheckMs = Api.World.ElapsedMilliseconds;

        int missing = FindMissing().Count;
        bool formed = missing == 0;
        bool changed = formed != Formed || missing != MissingBlocks;

        MissingBlocks = missing;
        if (formed != Formed)
        {
            Formed = formed;
            if (formed)
            {
                OutletEntity()?.SetController(Pos);
                ClearHighlight();
            }
            else
            {
                Lit = false;
                OutletEntity()?.ClearController();
            }
            UpdateBlockVariants();
        }

        if (changed) MarkDirty();
    }

    private BlockEntityLargeFireboxOutlet OutletEntity()
    {
        return outletPos == null ? null : Api.World.BlockAccessor.GetBlockEntity(outletPos) as BlockEntityLargeFireboxOutlet;
    }

    /// <summary>Highlights the positions that are missing or wrong for 10 s. Calling again clears the highlight.</summary>
    public void ToggleHighlightMissing(IPlayer player)
    {
        if (Api.Side != EnumAppSide.Server) return;

        if (highlightedFor != null)
        {
            ClearHighlight();
            return;
        }

        List<BlockPos> missing = FindMissing();
        if (missing.Count == 0) return;

        var colors = new List<int>();
        foreach (BlockPos _ in missing) colors.Add(ColorUtil.ColorFromRgba(215, 94, 94, 64));
        Api.World.HighlightBlocks(player, HighlightSlotId, missing, colors);
        highlightedFor = player;
        highlightCallbackId = RegisterDelayedCallback(_ => ClearHighlight(), HighlightDurationMs);
    }

    private void ClearHighlight()
    {
        if (highlightedFor == null) return;
        Api.World.HighlightBlocks(highlightedFor, HighlightSlotId, new List<BlockPos>(), new List<int>());
        highlightedFor = null;
        UnregisterDelayedCallback(highlightCallbackId);
    }

    #endregion

    protected override void OnServerTick(float dt)
    {
        if (structureDirty || Api.World.ElapsedMilliseconds - lastStructureCheckMs >= structureCheckIntervalMs)
        {
            CheckStructure();
        }
        base.OnServerTick(dt);
    }

    protected override void UpdateBlockVariants()
    {
        IBlockAccessor ba = Api.World.BlockAccessor;
        SetStateVariant(Pos, ba.GetBlock(Pos), Lit);

        // Only touch the grate and outlet if they are really ours (they may have been replaced).
        Block grate = ba.GetBlock(gratePos);
        if (Matches(grate, Part.Grate)) SetStateVariant(gratePos, grate, Lit);
        Block outlet = ba.GetBlock(outletPos);
        if (Matches(outlet, Part.Outlet)) SetStateVariant(outletPos, outlet, Lit);
    }

    public override void OnBlockRemoved()
    {
        if (Api?.Side == EnumAppSide.Server && partPositions != null)
        {
            Lit = false;
            OutletEntity()?.ClearController();
            ClearHighlight();
            IBlockAccessor ba = Api.World.BlockAccessor;
            Block grate = ba.GetBlock(gratePos);
            if (Matches(grate, Part.Grate)) SetStateVariant(gratePos, grate, false);
            Block outlet = ba.GetBlock(outletPos);
            if (Matches(outlet, Part.Outlet)) SetStateVariant(outletPos, outlet, false);
        }
        base.OnBlockRemoved();
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetBool("formed", Formed);
        tree.SetInt("missing", MissingBlocks);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
    {
        Formed = tree.GetBool("formed");
        MissingBlocks = tree.GetInt("missing", Layout.Length);
        base.FromTreeAttributes(tree, worldForResolving);
    }

    public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
    {
        base.GetBlockInfo(forPlayer, dsc);
        dsc.AppendLine(Formed
            ? Lang.Get("vintagefluxworks:largefirebox-structure-ok")
            : Lang.Get("vintagefluxworks:largefirebox-structure-missing", MissingBlocks));
    }
}
