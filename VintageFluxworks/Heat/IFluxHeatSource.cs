using Vintagestory.API.MathTools;

namespace VintageFluxworks.Heat;

/// <summary>
/// A block entity that offers heat to machines. Heat moves upward only: a consumer reads the
/// source from the block below it and asks for <see cref="GetHeatOutput"/> with <see cref="BlockFacing.UP"/>.
/// </summary>
public interface IFluxHeatSource
{
    /// <summary>Current temperature in °C.</summary>
    float Temperature { get; }

    /// <summary>Heat units per second offered to a consumer on the given face. 0 when cold.</summary>
    float GetHeatOutput(BlockFacing toFace);
}
