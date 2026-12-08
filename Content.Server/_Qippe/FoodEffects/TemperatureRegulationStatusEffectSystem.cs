using Content.Server.Body.Components;
using Content.Server.Temperature.Systems;
using Content.Shared._Qippe.FoodEffects.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Temperature.Components;
using Robust.Shared.Timing;

namespace Content.Server._Qippe.FoodEffects;

/// <summary>
/// Nudges an entity's body temperature towards its normal body temperature while a
/// <see cref="TemperatureRegulationStatusEffectComponent"/> is active.
/// </summary>
/// <remarks>
/// This lives on the server because the normal body temperature is authored on
/// <see cref="ThermalRegulatorComponent"/>, which is server-side. Warming only applies while the
/// entity is below its normal temperature and cooling only while it is above, so the effect can
/// never push a healthy entity past its baseline.
/// </remarks>
public sealed partial class TemperatureRegulationStatusEffectSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private TemperatureSystem _temperature = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TemperatureRegulationStatusEffectComponent, StatusEffectAppliedEvent>(OnApplied);
    }

    private void OnApplied(Entity<TemperatureRegulationStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        ent.Comp.NextTick = _timing.CurTime + ent.Comp.Interval;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<TemperatureRegulationStatusEffectComponent, StatusEffectComponent>();
        while (query.MoveNext(out var uid, out var regulation, out var status))
        {
            if (_timing.CurTime < regulation.NextTick)
                continue;

            if (status.AppliedTo is not { } target)
                continue;

            regulation.NextTick = _timing.CurTime + regulation.Interval;

            ApplyTemperatureChange((uid, regulation), target);
        }
    }

    private void ApplyTemperatureChange(Entity<TemperatureRegulationStatusEffectComponent> ent, EntityUid target)
    {
        if (ent.Comp.DegreesPerTick == 0f)
            return;

        if (!TryComp<TemperatureComponent>(target, out var temperature))
            return;

        // Without a regulator we have no baseline to move towards, so leave the entity alone.
        if (!TryComp<ThermalRegulatorComponent>(target, out var regulator))
            return;

        var baseline = regulator.NormalBodyTemperature;
        var current = temperature.Temperature;

        float targetTemp;
        if (ent.Comp.DegreesPerTick > 0f)
        {
            // Only warm entities that are actually below their baseline.
            if (current >= baseline)
                return;

            targetTemp = Math.Min(current + ent.Comp.DegreesPerTick, baseline);
        }
        else
        {
            // Only cool entities that are actually above their baseline.
            if (current <= baseline)
                return;

            targetTemp = Math.Max(current + ent.Comp.DegreesPerTick, baseline);
        }

        // ChangeHeat works in joules, so convert the desired temperature delta via the heat capacity.
        var energy = (targetTemp - current) * temperature.HeatCapacity;

        _temperature.ChangeHeat((target, temperature), energy, ignoreHeatResistance: true);
    }
}
