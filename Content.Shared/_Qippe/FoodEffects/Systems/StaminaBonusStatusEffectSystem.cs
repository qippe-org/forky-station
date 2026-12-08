using Content.Shared._Qippe.FoodEffects.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Events;
using Content.Shared.Damage.Systems;
using Content.Shared.StatusEffectNew;

namespace Content.Shared._Qippe.FoodEffects.Systems;

/// <summary>
/// Handles the flat stamina bonuses granted by food status effects.
/// </summary>
/// <remarks>
/// Upstream only exposes a multiplicative max-stamina modifier and has no regeneration hook at all,
/// so these bonuses are applied here. Both are additive and stack across active status effects.
/// </remarks>
public sealed partial class StaminaBonusStatusEffectSystem : EntitySystem
{
    [Dependency] private SharedStaminaSystem _stamina = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StaminaThresholdBonusStatusEffectComponent, StatusEffectAppliedEvent>(OnApplied);
        SubscribeLocalEvent<StaminaThresholdBonusStatusEffectComponent, StatusEffectRemovedEvent>(OnRemoved);
        SubscribeLocalEvent<StaminaThresholdBonusStatusEffectComponent, StatusEffectRelayedEvent<RefreshStaminaCritThresholdEvent>>(OnRefreshCritThreshold);

        SubscribeLocalEvent<StaminaRegenBonusStatusEffectComponent, StatusEffectAppliedEvent>(OnApplied);
        SubscribeLocalEvent<StaminaRegenBonusStatusEffectComponent, StatusEffectRemovedEvent>(OnRemoved);
        SubscribeLocalEvent<StaminaRegenBonusStatusEffectComponent, StatusEffectRelayedEvent<RefreshStaminaDecayEvent>>(OnRefreshDecay);
    }

    private void OnApplied<T>(Entity<T> ent, ref StatusEffectAppliedEvent args) where T : Component
    {
        RefreshAll(args.Target);
    }

    private void OnRemoved<T>(Entity<T> ent, ref StatusEffectRemovedEvent args) where T : Component
    {
        RefreshAll(args.Target);
    }

    private void OnRefreshCritThreshold(Entity<StaminaThresholdBonusStatusEffectComponent> ent,
        ref StatusEffectRelayedEvent<RefreshStaminaCritThresholdEvent> args)
    {
        var ev = args.Args;
        ev.ThresholdValue += ent.Comp.Bonus;
        args.Args = ev;
    }

    private void OnRefreshDecay(Entity<StaminaRegenBonusStatusEffectComponent> ent,
        ref StatusEffectRelayedEvent<RefreshStaminaDecayEvent> args)
    {
        var ev = args.Args;
        ev.FlatBonus += ent.Comp.Bonus;
        args.Args = ev;
    }

    private void RefreshAll(EntityUid target)
    {
        if (!HasComp<StaminaComponent>(target))
            return;

        _stamina.RefreshStaminaCritThreshold(target);
        RefreshStaminaDecay(target);
    }

    /// <summary>
    /// Recomputes the entity's stamina regeneration from <see cref="StaminaComponent.BaseDecay"/>
    /// plus any active regeneration bonuses.
    /// </summary>
    public void RefreshStaminaDecay(Entity<StaminaComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp))
            return;

        var ev = new RefreshStaminaDecayEvent();
        RaiseLocalEvent(entity, ref ev);

        // Always recompute from the authored value, so bonuses never compound across refreshes.
        entity.Comp.Decay = entity.Comp.BaseDecay + ev.FlatBonus;
        Dirty(entity.Owner, entity.Comp);
    }
}
