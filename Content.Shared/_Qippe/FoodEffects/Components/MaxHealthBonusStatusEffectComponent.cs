using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;

namespace Content.Shared._Qippe.FoodEffects.Components;

/// <summary>
/// Raises the affected entity's maximum health while this status effect is active.
/// </summary>
/// <remarks>
/// Maximum health is represented by the damage thresholds in
/// <see cref="Content.Shared.Mobs.Components.MobThresholdsComponent"/>, so this shifts the
/// crit and death thresholds up by <see cref="Bonus"/> and lowers them again on removal.
/// </remarks>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MaxHealthBonusStatusEffectComponent : Component
{
    /// <summary>
    /// Flat amount added to the entity's maximum health.
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 Bonus = FixedPoint2.New(10);
}
