using Content.Shared.Damage.Components;

namespace Content.Shared.Damage.Events;

/// <summary>
/// Raised whenever the <see cref="StaminaComponent.Decay"/> needs to be refreshed.
/// </summary>
/// <remarks>
/// Additive counterpart to <see cref="RefreshStaminaCritThresholdEvent"/>. Status effects
/// sum <see cref="FlatBonus"/> so multiple regeneration bonuses stack.
/// </remarks>
[ByRefEvent]
public record struct RefreshStaminaDecayEvent
{
    public float FlatBonus;

    public RefreshStaminaDecayEvent()
    {
    }
}
