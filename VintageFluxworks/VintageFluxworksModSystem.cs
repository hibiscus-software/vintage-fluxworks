/*
 * Copyright (C), 2026 Hibiscus Software. Some rights reserved. This work is
 * licensed under the terms of the MIT license which can be found in the
 * root directory of this project.
 */

using Vintagestory.API.Common;
using VintageFluxworks.Debugging;
using VintageFluxworks.Firebox;
using VintageFluxworks.LargeFirebox;

namespace VintageFluxworks;

public class VintageFluxworksModSystem : ModSystem
{
    public const string Domain = "vintagefluxworks";

    public override void Start(ICoreAPI api)
    {
        api.RegisterBlockClass(Domain + ".BlockFirebox", typeof(BlockFirebox));
        api.RegisterBlockEntityClass(Domain + ".Firebox", typeof(BlockEntityFirebox));

        api.RegisterBlockClass(Domain + ".BlockLargeFireboxMouth", typeof(BlockLargeFireboxMouth));
        api.RegisterBlockEntityClass(Domain + ".LargeFirebox", typeof(BlockEntityLargeFirebox));
        api.RegisterBlockClass(Domain + ".BlockLargeFireboxPart", typeof(BlockLargeFireboxPart));
        api.RegisterBlockClass(Domain + ".BlockLargeFireboxOutlet", typeof(BlockLargeFireboxOutlet));
        api.RegisterBlockEntityClass(Domain + ".LargeFireboxOutlet", typeof(BlockEntityLargeFireboxOutlet));

        api.RegisterBlockClass(Domain + ".BlockHeatProbe", typeof(BlockHeatProbe));
    }
}
