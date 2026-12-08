using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Qippe.FoodEffects.Components;

/// <summary>
/// Slowly drives the affected entity's body temperature towards its normal body temperature
/// while this status effect is active.
/// </summary>
/// <remarks>
/// Positive <see cref="DegreesPerTick"/> warms, and only applies while the entity is below its
/// normal body temperature. Negative <see cref="DegreesPerTick"/> cools, and only applies while
/// the entity is above it. The change never overshoots the normal temperature.
/// </remarks>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class TemperatureRegulationStatusEffectComponent : Component
{
    /// <summary>
    /// Degrees Celsius applied per tick. Positive warms, negative cools.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float DegreesPerTick;

    /// <summary>
    /// How often the temperature change is applied.
    /// </summary>
    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// When the next temperature change is applied.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField, AutoNetworkedField]
    public TimeSpan NextTick;
}
