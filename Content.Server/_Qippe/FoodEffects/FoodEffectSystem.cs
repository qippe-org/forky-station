using Content.Shared._Qippe.FoodEffects.Components;
using Content.Shared._Qippe.QVars;
using Content.Shared.EntityEffects;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Robust.Shared.Configuration;
using Robust.Shared.Random;

namespace Content.Server._Qippe.FoodEffects;

/// <summary>
/// Applies <see cref="FoodEffectComponent"/> effect prototypes to the consumer once the food
/// has been fully eaten. Partially eaten food never triggers the effects.
/// </summary>
public sealed partial class FoodEffectSystem : EntitySystem
{
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private IngestionSystem _ingestion = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<FoodEffectComponent, IngestedEvent>(OnIngested, after: [typeof(IngestionSystem)]);
    }

    private void OnIngested(Entity<FoodEffectComponent> ent, ref IngestedEvent args)
    {
        if (!_cfg.GetCVar(QVars.FoodEffectsEnabled) || ent.Comp.Effects.Length == 0)
            return;

        // IngestedEvent is raised once per bite, but the effects belong to the whole item.
        // IngestionSystem has already split the solution off by the time this runs, so an empty
        // food means this bite finished it. Entities without an EdibleComponent have no volume to
        // measure, so they are treated as fully consumed.
        if (TryComp<EdibleComponent>(ent.Owner, out var edible) && !_ingestion.IsEmpty((ent.Owner, edible)))
            return;

        if (!_random.Prob(ent.Comp.Chance))
            return;

        // args.Target is the entity doing the eating. args.User is whoever performed the action,
        // which differs when force-feeding, so effects must go to the target or the feeder gets buffed.
        var scale = ent.Comp.ScaleByVolume ? args.Split.Volume.Float() : 1f;

        foreach (var proto in ent.Comp.Effects)
        {
            _effects.TryApplyEffect(args.Target, proto, scale, args.User);
        }
    }
}
