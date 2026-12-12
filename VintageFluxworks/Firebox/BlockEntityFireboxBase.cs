using System;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace VintageFluxworks.Firebox;

/// <summary>
/// Fuel, burning, temperature, ignition, sound and GUI shared by the Firebox and the Large Firebox.
/// All numbers come from the blocktype's <c>attributes</c>.
/// </summary>
public abstract class BlockEntityFireboxBase : BlockEntityOpenableContainer, IIgnitable, IHeatSource
{
    public const float AmbientTemperature = 20f;
    private const int ServerTickMs = 500;

    protected readonly InventoryGeneric inventory;

    // Tunables (blocktype attributes)
    protected float fuelMinBurnTemperature = 1100f;
    protected float burnDurationMultiplier = 6f;
    protected float heatingRatePerSecond = 8f;
    protected float coolingRatePerSecond = 4f;
    protected float heatOutputPerDegree = 0.01f;
    protected float minWorkingTemperature = 200f;
    protected float insulationBonusTemp;
    protected bool requiresIgnition = true;
    protected float warmthBurning = 10f;
    protected float warmthPerDegree = 0.01f;
    protected float warmthMax = 5f;
    protected float soundVolume = 0.4f;
    protected float soundRange = 8f;

    // State (saved and synced)
    public float Temperature { get; protected set; } = AmbientTemperature;
    public float BurnTimeLeft { get; protected set; }
    public float BurnTimeTotal { get; protected set; }
    public float FuelBurnTemp { get; protected set; }
    public bool Lit { get; protected set; }
    /// <summary>The piece currently burning (stack size 1), for display only.</summary>
    public ItemStack BurningStack { get; protected set; }

    private float lastSyncedTemperature = AmbientTemperature;
    private long lastSyncMs;
    private ILoadedSound ambientSound;

    protected BlockEntityFireboxBase(int fuelSlots)
    {
        inventory = new InventoryGeneric(fuelSlots, null, null, (_, inv) => new ItemSlotFireboxFuel(inv, this));
    }

    public override InventoryBase Inventory => inventory;

    /// <summary>False when the firebox cannot burn at all (an unformed Large Firebox).</summary>
    public virtual bool CanBurn => true;

    public bool IsBurning => Lit && BurnTimeLeft > 0;

    public bool RequiresIgnition => requiresIgnition;

    public float TargetTemperature => FuelBurnTemp + insulationBonusTemp;

    /// <summary>Heat (HU/s) this firebox puts out at its heat face, 0 when cold or not working.</summary>
    public virtual float HeatOutput =>
        CanBurn && Temperature >= minWorkingTemperature ? (Temperature - minWorkingTemperature) * heatOutputPerDegree : 0f;

    public bool HasFuel
    {
        get
        {
            foreach (ItemSlot slot in inventory)
            {
                if (!slot.Empty && IsValidFuel(slot.Itemstack)) return true;
            }
            return false;
        }
    }

    public int FuelCount
    {
        get
        {
            int count = 0;
            foreach (ItemSlot slot in inventory) count += slot.StackSize;
            return count;
        }
    }

    public CombustibleProperties GetFuelProps(ItemStack stack)
    {
        return stack?.Collectible?.GetCombustibleProperties(Api?.World, stack, null);
    }

    /// <summary>Coal-grade fuel: has combustible props and burns at least <c>fuelMinBurnTemperature</c>.</summary>
    public bool IsValidFuel(ItemStack stack)
    {
        CombustibleProperties props = GetFuelProps(stack);
        return props != null && props.BurnDuration > 0 && props.BurnTemperature >= fuelMinBurnTemperature;
    }

    public override void Initialize(ICoreAPI api)
    {
        LoadTunables(Block.Attributes);
        base.Initialize(api);

        if (api.Side == EnumAppSide.Server)
        {
            RegisterGameTickListener(OnServerTick, ServerTickMs);
        }
        else
        {
            ToggleAmbientSound(Lit);
        }
    }

    protected virtual void LoadTunables(JsonObject attr)
    {
        if (attr == null) return;
        fuelMinBurnTemperature = attr["fuelMinBurnTemperature"].AsFloat(fuelMinBurnTemperature);
        burnDurationMultiplier = attr["burnDurationMultiplier"].AsFloat(burnDurationMultiplier);
        heatingRatePerSecond = attr["heatingRatePerSecond"].AsFloat(heatingRatePerSecond);
        coolingRatePerSecond = attr["coolingRatePerSecond"].AsFloat(coolingRatePerSecond);
        heatOutputPerDegree = attr["heatOutputPerDegree"].AsFloat(heatOutputPerDegree);
        minWorkingTemperature = attr["minWorkingTemperature"].AsFloat(minWorkingTemperature);
        insulationBonusTemp = attr["insulationBonusTemp"].AsFloat(insulationBonusTemp);
        requiresIgnition = attr["requiresIgnition"].AsBool(requiresIgnition);
        warmthBurning = attr["warmthBurning"].AsFloat(warmthBurning);
        warmthPerDegree = attr["warmthPerDegree"].AsFloat(warmthPerDegree);
        warmthMax = attr["warmthMax"].AsFloat(warmthMax);
        soundVolume = attr["soundVolume"].AsFloat(soundVolume);
        soundRange = attr["soundRange"].AsFloat(soundRange);
    }

    #region Server tick

    protected virtual void OnServerTick(float dt)
    {
        bool wasLit = Lit;
        bool consumed = false;

        if (!CanBurn) Lit = false;
        if (!Lit && !requiresIgnition && CanBurn && (BurnTimeLeft > 0 || HasFuel)) Lit = true;
        if (Lit && BurnTimeLeft <= 0)
        {
            consumed = TryConsumeFuel();
            if (!consumed) Lit = false;
        }

        if (IsBurning)
        {
            float target = TargetTemperature;
            Temperature = Temperature < target
                ? Math.Min(target, Temperature + heatingRatePerSecond * dt)
                : Math.Max(target, Temperature - coolingRatePerSecond * dt);

            BurnTimeLeft = Math.Max(0, BurnTimeLeft - dt);
            if (BurnTimeLeft <= 0)
            {
                // Feed the next piece straight away so the fire doesn't flicker out between pieces.
                consumed |= TryConsumeFuel();
                if (BurnTimeLeft <= 0) Lit = false;
            }
        }
        else
        {
            Temperature = Math.Max(AmbientTemperature, Temperature - coolingRatePerSecond * dt);
        }

        if (Lit != wasLit) OnLitChanged();

        long now = Api.World.ElapsedMilliseconds;
        bool settledAtAmbient = Temperature <= AmbientTemperature && lastSyncedTemperature > AmbientTemperature;
        if (Lit != wasLit || consumed || settledAtAmbient
            || Math.Abs(Temperature - lastSyncedTemperature) >= 1f
            || (IsBurning && now - lastSyncMs >= 1000))
        {
            lastSyncedTemperature = Temperature;
            lastSyncMs = now;
            MarkDirty();
        }
    }

    /// <summary>Takes one valid piece of fuel from the first non-empty slot and starts burning it.</summary>
    protected bool TryConsumeFuel()
    {
        foreach (ItemSlot slot in inventory)
        {
            if (slot.Empty || !IsValidFuel(slot.Itemstack)) continue;

            CombustibleProperties props = GetFuelProps(slot.Itemstack);
            ItemStack piece = slot.TakeOut(1);
            slot.MarkDirty();

            BurningStack = piece;
            BurnTimeTotal = BurnTimeLeft = props.BurnDuration * burnDurationMultiplier;
            FuelBurnTemp = props.BurnTemperature;
            return true;
        }
        return false;
    }

    /// <summary>Called on the server when <see cref="Lit"/> flips. Swaps the block variants.</summary>
    protected virtual void OnLitChanged()
    {
        UpdateBlockVariants();
    }

    protected abstract void UpdateBlockVariants();

    /// <summary>Exchanges the block at <paramref name="pos"/> to its <c>state</c> variant, keeping its block entity.</summary>
    protected void SetStateVariant(BlockPos pos, Block current, bool lit)
    {
        if (current?.Variant == null || !current.Variant.ContainsKey("state")) return;
        string want = lit ? "lit" : "unlit";
        if (current.Variant["state"] == want) return;

        Block next = Api.World.GetBlock(current.CodeWithVariant("state", want));
        if (next != null) Api.World.BlockAccessor.ExchangeBlock(next.BlockId, pos);
    }

    #endregion

    #region Ignition (IIgnitable)

    public EnumIgniteState GetIgnitableState(float secondsIgniting)
    {
        if (!requiresIgnition) return EnumIgniteState.NotIgnitable;
        if (Lit || !CanBurn || !(BurnTimeLeft > 0 || HasFuel)) return EnumIgniteState.NotIgnitablePreventDefault;
        return secondsIgniting > 3f ? EnumIgniteState.IgniteNow : EnumIgniteState.Ignitable;
    }

    public EnumIgniteState OnTryIgniteBlock(EntityAgent byEntity, BlockPos pos, float secondsIgniting)
    {
        return GetIgnitableState(secondsIgniting);
    }

    public void OnTryIgniteBlockOver(EntityAgent byEntity, BlockPos pos, float secondsIgniting, ref EnumHandling handling)
    {
        handling = EnumHandling.PreventDefault;
        if (Api.Side == EnumAppSide.Server) Ignite();
    }

    /// <summary>Lets players light a torch (or similar) from a burning firebox.</summary>
    public EnumIgniteState OnTryIgniteStack(EntityAgent byEntity, BlockPos pos, ItemSlot slot, float secondsIgniting)
    {
        if (!IsBurning) return EnumIgniteState.NotIgnitable;
        return secondsIgniting > 2f ? EnumIgniteState.IgniteNow : EnumIgniteState.Ignitable;
    }

    public void Ignite()
    {
        if (Lit || !CanBurn) return;
        if (BurnTimeLeft <= 0 && !TryConsumeFuel()) return;

        Lit = true;
        OnLitChanged();
        lastSyncedTemperature = Temperature;
        lastSyncMs = Api.World.ElapsedMilliseconds;
        MarkDirty();
    }

    #endregion

    #region Vanilla warmth (IHeatSource)

    public virtual float GetHeatStrength(IWorldAccessor world, BlockPos heatSourcePos, BlockPos heatReceiverPos)
    {
        if (IsBurning) return warmthBurning;
        return GameMath.Clamp((Temperature - AmbientTemperature) * warmthPerDegree, 0f, warmthMax);
    }

    #endregion

    #region GUI

    protected abstract string DialogTitleKey { get; }
    protected virtual bool LargeDialog => false;

    public override bool OnPlayerRightClick(IPlayer byPlayer, BlockSelection blockSel)
    {
        if (Api.Side == EnumAppSide.Client)
        {
            toggleInventoryDialogClient(byPlayer, () =>
                new GuiDialogFirebox(Lang.Get(DialogTitleKey), Inventory, Pos, (ICoreClientAPI)Api, this, LargeDialog));
        }
        return true;
    }

    #endregion

    #region Client effects

    protected void ToggleAmbientSound(bool on)
    {
        if (Api is not ICoreClientAPI capi) return;

        if (on)
        {
            if (ambientSound != null && ambientSound.IsPlaying) return;
            ambientSound = capi.World.LoadSound(new SoundParams
            {
                Location = new AssetLocation("game:sounds/environment/fireplace.ogg"),
                ShouldLoop = true,
                Position = Pos.ToVec3f().Add(0.5f, 0.4f, 0.5f),
                DisposeOnFinish = false,
                Volume = soundVolume,
                Range = soundRange
            });
            if (ambientSound != null)
            {
                ambientSound.Start();
                ambientSound.PlaybackPosition = ambientSound.SoundLengthSeconds * (float)capi.World.Rand.NextDouble();
            }
        }
        else
        {
            ambientSound?.Stop();
            ambientSound?.Dispose();
            ambientSound = null;
        }
    }

    protected override void Dispose()
    {
        base.Dispose();
        ToggleAmbientSound(false);
    }

    #endregion

    #region Save / sync

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetFloat("temperature", Temperature);
        tree.SetFloat("burnTimeLeft", BurnTimeLeft);
        tree.SetFloat("burnTimeTotal", BurnTimeTotal);
        tree.SetFloat("fuelBurnTemp", FuelBurnTemp);
        tree.SetBool("lit", Lit);
        if (BurningStack != null) tree.SetItemstack("burningStack", BurningStack);
        else tree.RemoveAttribute("burningStack");
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
    {
        base.FromTreeAttributes(tree, worldForResolving);
        bool wasLit = Lit;

        Temperature = tree.GetFloat("temperature", AmbientTemperature);
        BurnTimeLeft = tree.GetFloat("burnTimeLeft");
        BurnTimeTotal = tree.GetFloat("burnTimeTotal");
        FuelBurnTemp = tree.GetFloat("fuelBurnTemp");
        Lit = tree.GetBool("lit");
        BurningStack = tree.GetItemstack("burningStack");
        BurningStack?.ResolveBlockOrItem(worldForResolving);
        lastSyncedTemperature = Temperature;

        if (Api?.Side == EnumAppSide.Client)
        {
            if (wasLit != Lit) ToggleAmbientSound(Lit);
            (invDialog as GuiDialogFirebox)?.Update();
        }
    }

    #endregion

    #region Block info

    public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
    {
        // Deliberately not calling base: BlockEntityContainer adds a food perish-rate line that means nothing here.
        dsc.AppendLine(Lang.Get("vintagefluxworks:firebox-temperature", FormatTemperature(Temperature)));

        if (IsBurning)
        {
            dsc.AppendLine(Lang.Get("vintagefluxworks:firebox-burntime", FormatTime(BurnTimeLeft)));
        }
        else if (requiresIgnition && CanBurn && HasFuel)
        {
            dsc.AppendLine(Lang.Get("vintagefluxworks:firebox-needsignition"));
        }

        int fuel = FuelCount;
        dsc.AppendLine(fuel > 0
            ? Lang.Get("vintagefluxworks:firebox-fuelcount", fuel)
            : Lang.Get("vintagefluxworks:firebox-nofuel-info"));
    }

    public static string FormatTemperature(float celsius) => Math.Round(celsius).ToString("N0", GlobalConstants.DefaultCultureInfo);

    public static string FormatTime(float seconds)
    {
        int s = Math.Max(0, (int)Math.Ceiling(seconds));
        return $"{s / 60}:{s % 60:00}";
    }

    #endregion
}
