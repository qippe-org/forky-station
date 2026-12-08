using Content.Shared.Damage;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Qippe.FoodEffects.Components;

/// <summary>
/// Applies a <see cref="Damage"/> specifier to the affected entity on a fixed interval
/// while this status effect is active.
/// </summary>
/// <remarks>
/// Follows the same sign convention as <see cref="Content.Shared.EntityEffects.Effects.Damage.HealthChange"/>:
/// negative amounts heal and positive amounts deal damage.
/// </remarks>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class PeriodicHealthChangeStatusEffectComponent : Component
{
    /// <summary>
    /// The damage to apply each tick. Negative values heal.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public DamageSpecifier Damage = new();

    /// <summary>
    /// How often the change is applied.
    /// </summary>
    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Whether the change ignores the entity's damage resistances.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool IgnoreResistances = true;

    /// <summary>
    /// When the next change is applied.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField, AutoNetworkedField]
    public TimeSpan NextTick;
}
