/*
 * Copyright (C), 2026 Hibiscus Software. Some rights reserved. This work is
 * licensed under the terms of the MIT license which can be found in the
 * root directory of this project.
 */

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace VintageFluxworks;

public class VintageFluxworksModSystem : ModSystem
{
    public override void Start(ICoreAPI api)
    {
        Mod.Logger.Notification("Vintage Fluxworks loaded on the {0} side", api.Side);
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
    }
}
