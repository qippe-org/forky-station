using Content.Shared._Qippe.FoodEffects.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Timing;

namespace Content.Shared._Qippe.FoodEffects.Systems;

/// <summary>
/// Applies <see cref="PeriodicHealthChangeStatusEffectComponent.Damage"/> to the affected entity
/// every <see cref="PeriodicHealthChangeStatusEffectComponent.Interval"/>.
/// </summary>
/// <remarks>
/// Status effects have no built-in periodic hook, so this mirrors the tick loop used by
/// <c>DrowsinessSystem</c>: enumerate effect entities, and act on
/// <see cref="StatusEffectComponent.AppliedTo"/> when the timer elapses.
/// </remarks>
public sealed partial class PeriodicHealthChangeStatusEffectSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private DamageableSystem _damageable = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PeriodicHealthChangeStatusEffectComponent, StatusEffectAppliedEvent>(OnApplied);
    }

    private void OnApplied(Entity<PeriodicHealthChangeStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        ent.Comp.NextTick = _timing.CurTime + ent.Comp.Interval;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<PeriodicHealthChangeStatusEffectComponent, StatusEffectComponent>();
        while (query.MoveNext(out var uid, out var periodic, out var status))
        {
            if (_timing.CurTime < periodic.NextTick)
                continue;

            if (status.AppliedTo is not { } target)
                continue;

            periodic.NextTick = _timing.CurTime + periodic.Interval;

            _damageable.TryChangeDamage(
                target,
                periodic.Damage,
                periodic.IgnoreResistances,
                interruptsDoAfters: false);
        }
    }
}
