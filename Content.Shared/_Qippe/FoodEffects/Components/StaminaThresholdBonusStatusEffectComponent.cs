using Content.Shared.Damage.Components;
using Robust.Shared.GameStates;

namespace Content.Shared._Qippe.FoodEffects.Components;

/// <summary>
/// Adds a flat bonus to the entity's maximum stamina (<see cref="StaminaComponent.CritThreshold"/>)
/// while this status effect is active. Multiple of these stack additively.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StaminaThresholdBonusStatusEffectComponent : Component
{
    /// <summary>
    /// Flat amount added to the entity's maximum stamina.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Bonus = 18f;
}
