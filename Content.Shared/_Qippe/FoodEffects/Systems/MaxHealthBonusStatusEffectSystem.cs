using Content.Shared._Qippe.FoodEffects.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusEffectNew;

namespace Content.Shared._Qippe.FoodEffects.Systems;

/// <summary>
/// Shifts an entity's damage thresholds up while a
/// <see cref="MaxHealthBonusStatusEffectComponent"/> is active, effectively raising its maximum health.
/// </summary>
/// <remarks>
/// Thresholds are shifted additively and restored on removal, so several bonuses compose correctly
/// instead of the last one overwriting the others. Raising the thresholds also lets
/// <c>VerifyThresholds</c> pull an entity back out of critical condition.
/// </remarks>
public sealed partial class MaxHealthBonusStatusEffectSystem : EntitySystem
{
    [Dependency] private MobThresholdSystem _thresholds = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MaxHealthBonusStatusEffectComponent, StatusEffectAppliedEvent>(OnApplied);
        SubscribeLocalEvent<MaxHealthBonusStatusEffectComponent, StatusEffectRemovedEvent>(OnRemoved);
    }

    private void OnApplied(Entity<MaxHealthBonusStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        _thresholds.ShiftMobStateThresholds(args.Target, ent.Comp.Bonus);
    }

    private void OnRemoved(Entity<MaxHealthBonusStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        _thresholds.ShiftMobStateThresholds(args.Target, -ent.Comp.Bonus);
    }
}
