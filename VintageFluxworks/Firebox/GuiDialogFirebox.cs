using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using VintageFluxworks.LargeFirebox;

namespace VintageFluxworks.Firebox;

/// <summary>
/// Firebox dialog (docs/firebox-gui-mockup.png). In large mode it shows a 2×2 fuel grid, a 0–1600 °C
/// gauge, the structure line and the Unformed status. Only the dynamic parts redraw on <see cref="Update"/>.
/// </summary>
public class GuiDialogFirebox : GuiDialogBlockEntity
{
    private static readonly double[] ColLabel = Hex("#a09280");
    private static readonly double[] ColValue = Hex("#e8dcc8");
    private static readonly double[] ColHot = Hex("#e8902c");
    private static readonly double[] ColPillBurning = Hex("#c4561c");
    private static readonly double[] ColPillUnlit = Hex("#45433a");
    private static readonly double[] ColPillCooling = Hex("#6e4a30");
    private static readonly double[] ColPillUnformed = Hex("#4c301f");
    // RUST (#6e4a30) lifted so it stays readable as text on the dark dialog background.
    private static readonly double[] ColRustText = Hex("#b8805a");

    private const double GaugeW = 18, GaugeH = 108;

    private readonly BlockEntityFireboxBase be;
    private readonly bool large;
    private readonly float gaugeMax;

    private ImageSurface flameFull, flameEmpty, gaugeFrame, gaugeFill;
    private CairoFont tempFont;
    private CairoFont structureFont;

    public GuiDialogFirebox(string title, InventoryBase inventory, BlockPos pos, ICoreClientAPI capi,
        BlockEntityFireboxBase be, bool large) : base(title, inventory, pos, capi)
    {
        if (IsDuplicate) return;
        this.be = be;
        this.large = large;
        gaugeMax = large ? 1600f : 1500f;
        LoadImages();
        Compose();
    }

    protected override double FloatyDialogPosition => 0.6;
    protected override double FloatyDialogAlign => 0.8;

    #region Compose

    private void Compose()
    {
        // Unscaled layout (B §12.2). Large mode widens the left column for the 2×2 grid.
        double slotGridW = large ? 99 : 48;
        double dx = slotGridW - 48;
        double contentW = 360 + dx;
        double x0 = 160 + dx;
        double colW = contentW - x0;

        ElementBounds flameBounds = ElementBounds.Fixed(20 + slotGridW / 2 - 20, 12, 40, 40);
        ElementBounds slotBounds = ElementStdBounds.SlotGrid(EnumDialogArea.None, 20, 62, large ? 2 : 1, large ? 2 : 1);
        double slotBottom = 62 + slotGridW;
        ElementBounds fuelLabelBounds = ElementBounds.Fixed(20, slotBottom + 6, slotGridW, 16);
        ElementBounds gaugeBounds = ElementBounds.Fixed(88 + dx, 4, 64, 140);

        double textBottom = large ? 170 : 146;
        double contentH = Math.Max(textBottom, slotBottom + 26);
        ElementBounds content = ElementBounds.Fixed(0, 0, contentW, contentH);

        ElementBounds bg = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
        bg.BothSizing = ElementSizing.FitToChildren;
        bg.WithChildren(content);

        ElementBounds dialog = ElementStdBounds.AutosizedMainDialog
            .WithAlignment(EnumDialogArea.RightMiddle)
            .WithFixedAlignmentOffset(-GuiStyle.DialogToScreenPadding, 0);

        CairoFont label = Font(13, ColLabel, false);
        CairoFont labelCentered = Font(13, ColLabel, false).WithOrientation(EnumTextOrientation.Center);
        CairoFont valueBig = tempFont = Font(22, ColValue, true);
        CairoFont valueMid = Font(17, ColValue, true);
        CairoFont valueSmall = Font(13, ColValue, true);
        structureFont = Font(12, ColLabel, false);

        GuiComposer composer = capi.Gui.CreateCompo("vintagefluxworks-firebox-" + BlockEntityPosition, dialog)
            .AddShadedDialogBG(bg)
            .AddDialogTitleBar(DialogTitle, OnTitleBarClose)
            .BeginChildElements(bg)
                .AddDynamicCustomDraw(flameBounds, OnDrawFlame, "flame")
                .AddItemSlotGrid(Inventory, SendInvPacket, large ? 2 : 1, large ? new[] { 0, 1, 2, 3 } : new[] { 0 }, slotBounds, "fuelslot")
                .AddStaticText(Lang.Get("vintagefluxworks:firebox-fuel"), labelCentered, fuelLabelBounds)
                .AddDynamicCustomDraw(gaugeBounds, OnDrawGauge, "gauge")
                .AddStaticText(Lang.Get("vintagefluxworks:firebox-temperature-label"), label, ElementBounds.Fixed(x0, 8, colW, 18))
                .AddDynamicText("", valueBig, ElementBounds.Fixed(x0, 24, colW, 28), "temp")
                .AddDynamicText("", label, ElementBounds.Fixed(x0, 52, colW, 18), "fuelinfo")
                .AddStaticText(Lang.Get("vintagefluxworks:firebox-heat-label"), label, ElementBounds.Fixed(x0, 72, colW, 18))
                .AddDynamicText("", valueMid, ElementBounds.Fixed(x0, 88, colW, 22), "heat")
                .AddStaticText(Lang.Get("vintagefluxworks:firebox-burntime-label"), label, ElementBounds.Fixed(x0, 108, 90, 18))
                .AddDynamicText("", valueSmall, ElementBounds.Fixed(x0 + 90, 108, colW - 90, 18), "burntime")
                .AddDynamicCustomDraw(ElementBounds.Fixed(x0, 126, colW, 20), OnDrawStatus, "status");

        if (large)
        {
            composer.AddDynamicText("", structureFont, ElementBounds.Fixed(x0, 150, colW, 18), "structure");
        }

        SingleComposer = composer.EndChildElements().Compose();
        Update();
    }

    private static CairoFont Font(double size, double[] color, bool bold)
    {
        var font = new CairoFont(size, GuiStyle.StandardFontName, (double[])color.Clone());
        if (bold) font.WithWeight(FontWeight.Bold);
        return font;
    }

    private void SendInvPacket(object packet)
    {
        capi.Network.SendBlockEntityPacket(BlockEntityPosition.X, BlockEntityPosition.Y, BlockEntityPosition.Z, packet);
    }

    private void OnTitleBarClose() => TryClose();

    #endregion

    #region Update

    /// <summary>Refreshes texts and redraws the custom-drawn parts. Called whenever the block entity syncs.</summary>
    public void Update()
    {
        if (SingleComposer == null || be == null) return;

        bool burning = be.IsBurning;

        tempFont.Color = (double[])(burning ? ColHot : ColValue).Clone();
        SingleComposer.GetDynamicText("temp")
            .SetNewText(BlockEntityFireboxBase.FormatTemperature(be.Temperature) + " °C", false, true);

        string fuelInfo = burning && be.BurningStack != null
            ? Lang.Get("vintagefluxworks:firebox-fuelinfo", be.BurningStack.GetName(), BlockEntityFireboxBase.FormatTemperature(be.TargetTemperature))
            : Lang.Get("vintagefluxworks:firebox-nofuel");
        SingleComposer.GetDynamicText("fuelinfo").SetNewText(fuelInfo);

        float heat = be.HeatOutput;
        SingleComposer.GetDynamicText("heat").SetNewText(
            (heat > 0 ? heat.ToString("0.0", GlobalConstants.DefaultCultureInfo) : "0") + " HU/s");

        SingleComposer.GetDynamicText("burntime").SetNewText(burning
            ? Lang.Get("vintagefluxworks:firebox-timeleft", BlockEntityFireboxBase.FormatTime(be.BurnTimeLeft))
            : "-");

        if (large && be is BlockEntityLargeFirebox lf)
        {
            bool ok = lf.Formed;
            structureFont.Color = (double[])(ok ? ColLabel : ColRustText).Clone();
            SingleComposer.GetDynamicText("structure").SetNewText(ok
                ? Lang.Get("vintagefluxworks:largefirebox-structure-ok")
                : Lang.Get("vintagefluxworks:largefirebox-structure-missing", lf.MissingBlocks), false, true);
        }

        SingleComposer.GetCustomDraw("flame").Redraw();
        SingleComposer.GetCustomDraw("gauge").Redraw();
        SingleComposer.GetCustomDraw("status").Redraw();
    }

    #endregion

    #region Drawing

    private void LoadImages()
    {
        flameFull = Load("flame-full");
        flameEmpty = Load("flame-empty");
        gaugeFrame = Load("gauge-frame");
        gaugeFill = Load("gauge-fill");
    }

    private ImageSurface Load(string name)
    {
        try
        {
            return GuiElement.getImageSurfaceFromAsset(capi, new AssetLocation(VintageFluxworksModSystem.Domain, "textures/gui/firebox/" + name + ".png"));
        }
        catch (Exception e)
        {
            capi.Logger.Warning("[vintagefluxworks] Could not load GUI image {0}: {1}", name, e.Message);
            return null;
        }
    }

    /// <summary>Draws <paramref name="img"/> scaled to the given box with nearest-neighbour filtering.</summary>
    private static void DrawImage(Context ctx, ImageSurface img, double x, double y, double w, double h)
    {
        if (img == null) return;
        ctx.Save();
        ctx.Translate(x, y);
        ctx.Scale(w / img.Width, h / img.Height);
        using (var pattern = new SurfacePattern(img))
        {
            pattern.Filter = Filter.Nearest;
            ctx.SetSource(pattern);
            ctx.Rectangle(0, 0, img.Width, img.Height);
            ctx.Fill();
        }
        ctx.Restore();
    }

    /// <summary>Scales the context so the drawing code below can use unscaled GUI units.</summary>
    private static void UseUnscaledUnits(Context ctx)
    {
        double s = GuiElement.scaled(1);
        ctx.Scale(s, s);
    }

    private void OnDrawFlame(Context ctx, ImageSurface surface, ElementBounds bounds)
    {
        UseUnscaledUnits(ctx);
        DrawImage(ctx, flameEmpty, 0, 0, 40, 40);

        if (be == null || !be.IsBurning || be.BurnTimeTotal <= 0) return;

        double frac = GameMath.Clamp(be.BurnTimeLeft / be.BurnTimeTotal, 0, 1);
        ctx.Save();
        ctx.Rectangle(0, 40 * (1 - frac), 40, 40 * frac);
        ctx.Clip();
        DrawImage(ctx, flameFull, 0, 0, 40, 40);
        ctx.Restore();
    }

    private void OnDrawGauge(Context ctx, ImageSurface surface, ElementBounds bounds)
    {
        if (be == null) return;
        UseUnscaledUnits(ctx);

        // Gauge textures are 12×64 px; the inner channel is x 3..8, y 3..60.
        const double gx = 8, gy = 6;
        double sy = GaugeH / 64.0;
        double channelTop = gy + 3 * sy, channelBottom = gy + 61 * sy;
        double channelH = channelBottom - channelTop;

        DrawImage(ctx, gaugeFrame, gx, gy, GaugeW, GaugeH);

        double frac = GameMath.Clamp(be.Temperature / gaugeMax, 0, 1);
        if (frac > 0)
        {
            ctx.Save();
            ctx.Rectangle(gx, channelBottom - channelH * frac, GaugeW, channelH * frac);
            ctx.Clip();
            DrawImage(ctx, gaugeFill, gx, gy, GaugeW, GaugeH);
            ctx.Restore();
        }

        if (be.IsBurning)
        {
            double my = channelBottom - channelH * GameMath.Clamp(be.TargetTemperature / gaugeMax, 0, 1);
            ctx.SetSourceRGBA(ColHot[0], ColHot[1], ColHot[2], 1);
            ctx.MoveTo(1, my - 4);
            ctx.LineTo(7, my);
            ctx.LineTo(1, my + 4);
            ctx.ClosePath();
            ctx.Fill();
        }

        int[] labels = large ? new[] { 0, 800, 1600 } : new[] { 0, 500, 1000, 1500 };
        foreach (int v in labels)
        {
            double ly = channelBottom - channelH * (v / gaugeMax);
            DrawText(ctx, v.ToString(GlobalConstants.DefaultCultureInfo), gx + GaugeW + 5, ly + 4, 11, false, ColLabel);
        }
        DrawText(ctx, "°C", gx + 1, gy + GaugeH + 16, 11, false, ColLabel);
    }

    private void OnDrawStatus(Context ctx, ImageSurface surface, ElementBounds bounds)
    {
        if (be == null) return;
        UseUnscaledUnits(ctx);

        double w = bounds.fixedWidth, h = bounds.fixedHeight;
        (string text, double[] color) = GetStatus();

        GuiElement.RoundRectangle(ctx, 0, 0, w, h, 4);
        ctx.SetSourceRGBA(color[0], color[1], color[2], 1);
        ctx.Fill();
        DrawText(ctx, text, 8, h / 2 + 4.5, 12, true, ColValue);
    }

    private (string, double[]) GetStatus()
    {
        if (be is BlockEntityLargeFirebox { Formed: false })
        {
            return (Lang.Get("vintagefluxworks:firebox-status-unformed"), ColPillUnformed);
        }
        if (be.Lit) return (Lang.Get("vintagefluxworks:firebox-status-burning"), ColPillBurning);
        if (be.Temperature > 100) return (Lang.Get("vintagefluxworks:firebox-status-cooling"), ColPillCooling);

        bool hasFuel = be.HasFuel || be.BurnTimeLeft > 0;
        string key = hasFuel && be.RequiresIgnition ? "firebox-status-unlit-ignite" : "firebox-status-unlit-empty";
        return (Lang.Get("vintagefluxworks:" + key), ColPillUnlit);
    }

    private static void DrawText(Context ctx, string text, double x, double baselineY, double size, bool bold, double[] color)
    {
        ctx.SelectFontFace(GuiStyle.StandardFontName, FontSlant.Normal, bold ? FontWeight.Bold : FontWeight.Normal);
        ctx.SetFontSize(size);
        ctx.SetSourceRGBA(color[0], color[1], color[2], 1);
        ctx.MoveTo(x, baselineY);
        ctx.ShowText(text);
    }

    private static double[] Hex(string hex)
    {
        int rgb = Convert.ToInt32(hex.TrimStart('#'), 16);
        return new[] { ((rgb >> 16) & 0xff) / 255.0, ((rgb >> 8) & 0xff) / 255.0, (rgb & 0xff) / 255.0, 1.0 };
    }

    #endregion

    #region Invalid fuel hint

    public override void OnMouseDown(MouseEvent args)
    {
        ItemSlot mouseSlot = capi.World.Player.InventoryManager.MouseItemSlot;
        if (be != null && mouseSlot?.Itemstack != null && !be.IsValidFuel(mouseSlot.Itemstack)
            && SingleComposer?.GetSlotGrid("fuelslot")?.Bounds.PointInside(args.X, args.Y) == true)
        {
            capi.TriggerIngameError(this, "invalidfuel", Lang.Get("vintagefluxworks:firebox-invalidfuel"));
        }
        base.OnMouseDown(args);
    }

    #endregion

    public override void Dispose()
    {
        base.Dispose();
        flameFull?.Dispose();
        flameEmpty?.Dispose();
        gaugeFrame?.Dispose();
        gaugeFill?.Dispose();
    }
}
