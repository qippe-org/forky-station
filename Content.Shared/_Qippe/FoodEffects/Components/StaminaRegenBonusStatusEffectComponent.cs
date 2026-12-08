using Content.Shared.Damage.Components;
using Robust.Shared.GameStates;

namespace Content.Shared._Qippe.FoodEffects.Components;

/// <summary>
/// Adds a flat bonus to the entity's stamina regeneration
/// (<see cref="StaminaComponent.Decay"/>) while this status effect is active.
/// Multiple of these stack additively.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StaminaRegenBonusStatusEffectComponent : Component
{
    /// <summary>
    /// Flat amount added to the entity's stamina regeneration per second.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Bonus = 2.2f;
}
