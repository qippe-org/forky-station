using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Qippe.FoodEffects.Components;

/// <summary>
/// Applies entity effects to whoever consumes this food.
/// Effects are applied once, and only after the food has been fully eaten; partially
/// eaten food never triggers them.
/// </summary>
[RegisterComponent]
public sealed partial class FoodEffectComponent : Component
{
    /// <summary>
    /// Effect prototypes applied to the consumer, in order.
    /// </summary>
    [DataField]
    public ProtoId<EntityEffectPrototype>[] Effects = [];

    /// <summary>
    /// Probability that the effects apply once the food has been fully eaten.
    /// </summary>
    [DataField]
    public float Chance = 1f;

    /// <summary>
    /// If true, the amount consumed by the bite that finished the food is used as the effect scale.
    /// Off by default, since a single bite is often several units and would otherwise
    /// multiply most effects far beyond their authored values.
    /// </summary>
    [DataField]
    public bool ScaleByVolume;
}
