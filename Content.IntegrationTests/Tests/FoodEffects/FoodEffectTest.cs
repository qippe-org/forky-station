using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Qippe.FoodEffects;
using Content.Server.Body.Components;
using Content.Shared._Qippe.FoodEffects.Components;
using Content.Shared._Qippe.FoodEffects.Systems;
using Content.Shared._Qippe.QVars;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Temperature.Components;
using Content.Shared.Temperature.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.FoodEffects;

[TestFixture]
[TestOf(typeof(FoodEffectComponent))]
public sealed class FoodEffectTest : GameTest
{
    private const string TestEffectProto = "FoodEffectTestDamage";
    private const string TestAlwaysProto = "FoodEffectTestAlwaysFood";
    private const string TestNeverProto = "FoodEffectTestNeverFood";
    private const string TestEnergizedProto = "FoodEffectTestEnergizedFood";
    private const string TestEnergizedPlusProto = "FoodEffectTestEnergizedPlusFood";
    private const string TestRefreshedProto = "FoodEffectTestRefreshedFood";
    private const string TestRefreshedPlusProto = "FoodEffectTestRefreshedPlusFood";
    private const string TestWarmProto = "FoodEffectTestWarmFood";
    private const string TestColdProto = "FoodEffectTestColdFood";
    private const string TestHealingProto = "FoodEffectTestHealingFood";
    private const string TestDamageProto = "FoodEffectTestDamageOverTimeFood";
    private const string TestMaxHealthProto = "FoodEffectTestMaxHealthFood";
    private const string TestMaxHealthPlusProto = "FoodEffectTestMaxHealthPlusFood";
    private const string TestMaxHealthPlusPlusProto = "FoodEffectTestMaxHealthPlusPlusFood";
    private const string TestRadWickProto = "FoodEffectTestRadWickFood";

    /// <summary>
    /// Reagent placed in the simulated bite so the ingestion event carries a plausible solution.
    /// </summary>
    private static readonly ProtoId<ReagentPrototype> NutrimentReagentId = "Nutriment";

    /// <summary>
    /// Baseline values from the <c>Stamina</c> component defaults used by <c>MobHuman</c>.
    /// </summary>
    private const float BaseCritThreshold = 100f;
    private const float BaseDecay = 3f;

    /// <summary>
    /// Two test foods sharing one effect prototype: one that always applies and one that never does.
    /// The effect deals poison damage so we can observe it on the consumer.
    /// </summary>
    [TestPrototypes]
    private static readonly string TestPrototypes = $@"
- type: entityEffect
  id: {TestEffectProto}
  effects:
  - !type:HealthChange
    damage:
      types:
        Poison: 5

- type: entity
  parent: FoodBakedBase
  id: {TestAlwaysProto}
  name: test always food
  description: A test food that always applies its effects.
  components:
  - type: FoodEffect
    effects:
    - {TestEffectProto}

- type: entity
  parent: FoodBakedBase
  id: {TestNeverProto}
  name: test never food
  description: A test food that never applies its effects.
  components:
  - type: FoodEffect
    chance: 0
    effects:
    - {TestEffectProto}

- type: entity
  parent: FoodBakedBase
  id: {TestEnergizedProto}
  name: test energized food
  description: Grants a max stamina bonus.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectEnergized

- type: entity
  parent: FoodBakedBase
  id: {TestEnergizedPlusProto}
  name: test energized plus food
  description: Grants a larger max stamina bonus.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectEnergizedPlus

- type: entity
  parent: FoodBakedBase
  id: {TestRefreshedProto}
  name: test refreshed food
  description: Grants a stamina regeneration bonus.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectRefreshed

- type: entity
  parent: FoodBakedBase
  id: {TestRefreshedPlusProto}
  name: test refreshed plus food
  description: Grants a larger stamina regeneration bonus.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectRefreshedPlus

- type: entity
  parent: FoodBakedBase
  id: {TestWarmProto}
  name: test warm food
  description: Warms the consumer.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectWarm

- type: entity
  parent: FoodBakedBase
  id: {TestColdProto}
  name: test cold food
  description: Cools the consumer.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectCold

- type: entity
  parent: FoodBakedBase
  id: {TestHealingProto}
  name: test healing food
  description: Heals the consumer over time.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectHealing

- type: entity
  parent: FoodBakedBase
  id: {TestDamageProto}
  name: test damage food
  description: Damages the consumer over time.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectDamage

- type: entity
  parent: FoodBakedBase
  id: {TestMaxHealthProto}
  name: test max health food
  description: Raises maximum health by 10.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectMaxHealth

- type: entity
  parent: FoodBakedBase
  id: {TestMaxHealthPlusProto}
  name: test max health plus food
  description: Raises maximum health by 20.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectMaxHealthPlus

- type: entity
  parent: FoodBakedBase
  id: {TestMaxHealthPlusPlusProto}
  name: test max health plus plus food
  description: Raises maximum health by 40.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectMaxHealthPlusPlus

- type: entity
  parent: FoodBakedBase
  id: {TestRadWickProto}
  name: test rad wick food
  description: Grants radiation resistance.
  components:
  - type: FoodEffect
    effects:
    - FoodEffectRadWick
";

    /// <summary>
    /// Concrete upstream food that inherits a base patched by a partial prototype in
    /// <c>/Prototypes/_Qippe/_Partials</c>, mapped to the single effect it should end up with.
    /// Abstract bases cannot be indexed, so this checks a real child of each patched base.
    /// </summary>
    private static readonly (string Food, string Effect)[] PartialFoodEffects =
    {
        ("FoodBurgerPlain", "FoodEffectEnergized"),
        ("FoodMealFries", "FoodEffectEnergizedPlus"),
        ("FoodBreakfastAmerican", "FoodEffectEnergized"),
        ("FoodBreadPlain", "FoodEffectEnergized"),
        ("FoodSoupPea", "FoodEffectWarm"),
        ("FoodNoodlesBoiled", "FoodEffectWarm"),
        ("FoodPieApple", "FoodEffectWarm"),
        ("FoodPizzaMargherita", "FoodEffectMaxHealth"),
        ("FoodCakePlain", "FoodEffectRefreshed"),
        ("FoodTacoBeef", "FoodEffectRefreshed"),
        ("FoodFrozenSandwich", "FoodEffectCold"),
    };

    /// <summary>
    /// Slices that do not inherit their whole-item base, so they must not pick up its effect.
    /// </summary>
    private static readonly string[] PartialFoodExcluded = { "FoodPizzaMargheritaSlice", "FoodPieAppleSlice" };

    [SidedDependency(Side.Server)] private readonly DamageableSystem _damageable = default!;
    [SidedDependency(Side.Server)] private readonly IConfigurationManager _cfg = default!;

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies the _Qippe partials give complex food a FoodEffectComponent, without touching the excluded items.")]
    public void PartialPrototypesApplyFoodEffects()
    {
        // RunOnSide already places this on the server thread, so no WaitAssertion is needed here.
        var compFactory = SEntMan.ComponentFactory;

        Assert.Multiple(() =>
        {
            foreach (var (food, effect) in PartialFoodEffects)
            {
                Assert.That(SProtoMan.TryIndex<EntityPrototype>(food, out var proto), Is.True,
                    $"Expected prototype '{food}' to exist.");

                Assert.That(proto.Components.TryGetComponent<FoodEffectComponent>(compFactory, out var comp),
                    Is.True,
                    $"Expected '{food}' to get a FoodEffectComponent from a partial prototype.");

                Assert.That(comp!.Effects.Select(p => p.Id), Is.EqualTo(new[] { effect }),
                    $"'{food}' should grant exactly '{effect}'.");

                Assert.That(comp.Chance, Is.EqualTo(1f),
                    $"'{food}' should always apply its effect once eaten.");
            }

            foreach (var food in PartialFoodExcluded)
            {
                Assert.That(SProtoMan.TryIndex<EntityPrototype>(food, out var proto), Is.True,
                    $"Expected prototype '{food}' to exist.");

                Assert.That(proto.Components.TryGetComponent<FoodEffectComponent>(compFactory, out _),
                    Is.False,
                    $"'{food}' should not inherit a food effect from a base prototype.");
            }
        });
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies that consuming food applies its FoodEffect effects to the consumer.")]
    public void AppliesEffectsToConsumer()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestAlwaysProto);

        Assert.That(SEntMan.HasComponent<FoodEffectComponent>(food), Is.True);

        var before = TotalDamage(mob);

        SEatFully(mob, food);

        Assert.That(TotalDamage(mob), Is.GreaterThan(before),
            "Consuming the food should have damaged the consumer.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies that effects land on the eater, not the actor performing the action.")]
    public void AppliesEffectsToTargetNotUser()
    {
        // Simulates force-feeding: the actor is a different entity from the consumer.
        var actor = SSpawn("MobHuman");
        var consumer = SSpawn("MobHuman");
        var food = SSpawn(TestAlwaysProto);

        var actorBefore = TotalDamage(actor);
        var consumerBefore = TotalDamage(consumer);

        SEatFully(consumer, food, user: actor);

        Assert.That(TotalDamage(consumer), Is.GreaterThan(consumerBefore),
            "The consumer should have been affected.");
        Assert.That(TotalDamage(actor), Is.EqualTo(actorBefore),
            "The actor performing the action should not have been affected.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies that chance: 0 prevents effects from applying.")]
    public void ChanceZeroNeverApplies()
    {
        var mob = SSpawn("MobHuman");

        var before = TotalDamage(mob);

        for (var i = 0; i < 20; i++)
        {
            var food = SSpawn(TestNeverProto);
            SEatFully(mob, food);
        }

        Assert.That(TotalDamage(mob), Is.EqualTo(before),
            "chance: 0 should prevent the effects from ever applying.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies that effects apply once the food is finished, and not before.")]
    public void EffectsApplyOnlyWhenFullyEaten()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestAlwaysProto);

        var before = TotalDamage(mob);

        // FoodBakedBase holds 10u and is eaten 5u at a time, so the first bite leaves half behind.
        SBite(mob, food, volume: 5f);
        Assert.That(TotalDamage(mob), Is.EqualTo(before),
            "A partial bite should not apply the food's effects.");

        SEatFully(mob, food);

        Assert.That(TotalDamage(mob), Is.GreaterThan(before),
            "Finishing the food should apply its effects.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies a two-bite food applies its effects once, exactly like a one-bite food does.")]
    public void EffectsDoNotRepeatPerBite()
    {
        var twoBites = SSpawn("MobHuman");
        var oneBite = SSpawn("MobHuman");

        // Same 10u of food, but the first mob needs two bites to get through it.
        var nibbled = SSpawn(TestAlwaysProto);
        SBite(twoBites, nibbled, volume: 5f);
        SEatFully(twoBites, nibbled);

        // The second mob swallows the whole thing in one go.
        var swallowed = SSpawn(TestAlwaysProto);
        SEatFully(oneBite, swallowed);

        Assert.That(TotalDamage(twoBites).Float(), Is.EqualTo(TotalDamage(oneBite).Float()).Within(0.01f),
            "Effects should be applied once per item, regardless of how many bites it took.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies the food_effects.enabled CVar disables the feature for downstreams.")]
    public void DisabledByCVar()
    {
        _cfg.SetCVar(QVars.FoodEffectsEnabled, false);
        try
        {
            var mob = SSpawn("MobHuman");
            var food = SSpawn(TestAlwaysProto);

            var before = TotalDamage(mob);

            SEatFully(mob, food);

            Assert.That(TotalDamage(mob), Is.EqualTo(before),
                "With the feature disabled the effects should not apply.");
        }
        finally
        {
            _cfg.SetCVar(QVars.FoodEffectsEnabled, true);
        }
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies FoodEffectEnergized raises max stamina by 18 and restores it on removal.")]
    public void EnergizedRaisesMaxStamina()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestEnergizedProto);

        Assert.That(SCritThreshold(mob), Is.EqualTo(BaseCritThreshold).Within(0.01f));

        SEatFully(mob, food);

        Assert.That(SCritThreshold(mob), Is.EqualTo(BaseCritThreshold + 18f).Within(0.01f),
            "Energized should raise max stamina by 18.");

        SRemoveStatus(mob, "StatusEffectFoodEnergized");

        Assert.That(SCritThreshold(mob), Is.EqualTo(BaseCritThreshold).Within(0.01f),
            "Max stamina should return to baseline once the effect ends.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies FoodEffectEnergizedPlus raises max stamina by 22.")]
    public void EnergizedPlusRaisesMaxStamina()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestEnergizedPlusProto);

        SEatFully(mob, food);

        Assert.That(SCritThreshold(mob), Is.EqualTo(BaseCritThreshold + 22f).Within(0.01f),
            "Energized+ should raise max stamina by 22.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies FoodEffectRefreshed raises stamina regeneration by 2.2 and restores it on removal.")]
    public void RefreshedRaisesStaminaRegen()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestRefreshedProto);

        Assert.That(SDecay(mob), Is.EqualTo(BaseDecay).Within(0.01f));

        SEatFully(mob, food);

        Assert.That(SDecay(mob), Is.EqualTo(BaseDecay + 2.2f).Within(0.01f),
            "Refreshed should raise stamina regeneration by 2.2.");

        SRemoveStatus(mob, "StatusEffectFoodRefreshed");

        Assert.That(SDecay(mob), Is.EqualTo(BaseDecay).Within(0.01f),
            "Stamina regeneration should return to baseline once the effect ends.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies FoodEffectRefreshedPlus raises stamina regeneration by 5.")]
    public void RefreshedPlusRaisesStaminaRegen()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestRefreshedPlusProto);

        SEatFully(mob, food);

        Assert.That(SDecay(mob), Is.EqualTo(BaseDecay + 5f).Within(0.01f),
            "Refreshed+ should raise stamina regeneration by 5.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies repeated bites do not stack the same stamina bonus, since the effect is refreshed not added.")]
    public void StaminaBonusesDoNotStackPerBite()
    {
        var mob = SSpawn("MobHuman");

        for (var i = 0; i < 3; i++)
        {
            var food = SSpawn(TestEnergizedProto);
            SEatFully(mob, food);
        }

        Assert.That(SCritThreshold(mob), Is.EqualTo(BaseCritThreshold + 18f).Within(0.01f),
            "Re-applying an already active status effect should refresh it, not stack the bonus.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies FoodEffectMaxHealth raises max health by 10 and restores it on removal.")]
    public void MaxHealthRaisesThresholds()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestMaxHealthProto);

        var baseThresholds = SThresholds(mob);

        SEatFully(mob, food);

        Assert.Multiple(() =>
        {
            Assert.That(SThreshold(mob, "SoftCritical"), Is.EqualTo(baseThresholds.SoftCritical + 10f).Within(0.01f),
                "Max health +10 should raise the soft crit threshold by 10.");
            Assert.That(SThreshold(mob, "HardCritical"), Is.EqualTo(baseThresholds.HardCritical + 10f).Within(0.01f),
                "Max health +10 should raise the hard crit threshold by 10.");
            Assert.That(SThreshold(mob, "Dead"), Is.EqualTo(baseThresholds.Dead + 10f).Within(0.01f),
                "Max health +10 should raise the death threshold by 10.");
        });

        SRemoveStatus(mob, "StatusEffectFoodMaxHealth");

        Assert.Multiple(() =>
        {
            Assert.That(SThreshold(mob, "SoftCritical"), Is.EqualTo(baseThresholds.SoftCritical).Within(0.01f),
                "Thresholds should return to baseline once the effect ends.");
            Assert.That(SThreshold(mob, "Dead"), Is.EqualTo(baseThresholds.Dead).Within(0.01f),
                "The death threshold should return to baseline once the effect ends.");
        });
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies the three max health tiers grant +10, +20 and +40 respectively.")]
    public void MaxHealthTiersStack()
    {
        var mob = SSpawn("MobHuman");
        var baseDead = SThreshold(mob, "Dead");

        var small = SSpawn(TestMaxHealthProto);
        SEatFully(mob, small);
        Assert.That(SThreshold(mob, "Dead"), Is.EqualTo(baseDead + 10f).Within(0.01f),
            "The smallest tier should add 10 max health.");

        var medium = SSpawn(TestMaxHealthPlusProto);
        SEatFully(mob, medium);
        Assert.That(SThreshold(mob, "Dead"), Is.EqualTo(baseDead + 30f).Within(0.01f),
            "A different tier should add on top of the existing bonus.");

        var large = SSpawn(TestMaxHealthPlusPlusProto);
        SEatFully(mob, large);
        Assert.That(SThreshold(mob, "Dead"), Is.EqualTo(baseDead + 70f).Within(0.01f),
            "All three tiers together should add 70 max health.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies a max health bonus can pull an entity back out of critical condition.")]
    public void MaxHealthPullsOutOfCritical()
    {
        var mob = SSpawn("MobHuman");
        var mobState = SEntMan.System<MobStateSystem>();
        var damageable = SEntMan.System<DamageableSystem>();

        // Push the mob just past the soft crit threshold so it is critical but still revivable.
        var softCrit = SThreshold(mob, "SoftCritical");
        damageable.TryChangeDamage(mob, MakeDamage("Blunt", softCrit + 5f), ignoreResistances: true);

        Assert.That(mobState.IsCritical(mob), Is.True,
            "The mob should be critical after taking damage past its soft crit threshold.");

        // A +40 bonus raises the threshold above the damage the mob has taken.
        var food = SSpawn(TestMaxHealthPlusPlusProto);
        SEatFully(mob, food);

        Assert.That(mobState.IsAlive(mob), Is.True,
            "Raising max health above the accumulated damage should return the mob to alive.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies FoodEffectHealing heals damage over time.")]
    public void HealingOverTimeHeals()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestHealingProto);

        var damageable = SEntMan.System<DamageableSystem>();
        damageable.TryChangeDamage(mob, MakeDamage("Blunt", 20f), ignoreResistances: true);
        var before = TotalDamage(mob);

        SEatFully(mob, food);
        STickPeriodicStatus("PeriodicHealthChangeStatusEffect");

        Assert.That(TotalDamage(mob), Is.LessThan(before),
            "Healing over time should reduce the consumer's total damage.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies FoodEffectDamage deals damage over time.")]
    public void DamageOverTimeDamages()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestDamageProto);

        var before = TotalDamage(mob);

        SEatFully(mob, food);
        STickPeriodicStatus("PeriodicHealthChangeStatusEffect");

        Assert.That(TotalDamage(mob), Is.GreaterThan(before),
            "Damage over time should increase the consumer's total damage.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies FoodEffectWarm raises body temperature only while below normal body temperature.")]
    public void WarmRaisesTemperatureTowardsNormal()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestWarmProto);

        var baseline = SNormalBodyTemperature(mob);

        // Chill the mob well below its baseline, then let the effect warm it.
        SSetTemperature(mob, baseline - 20f);
        var before = STemperature(mob);

        SEatFully(mob, food);
        STickPeriodicStatus("TemperatureRegulationStatusEffect");

        var after = STemperature(mob);

        Assert.That(after, Is.GreaterThan(before),
            "Warm should raise the body temperature of an entity below its baseline.");
        Assert.That(after, Is.LessThanOrEqualTo(baseline),
            "Warm should never push an entity above its normal body temperature.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies FoodEffectCold lowers body temperature only while above normal body temperature.")]
    public void ColdLowersTemperatureTowardsNormal()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestColdProto);

        var baseline = SNormalBodyTemperature(mob);

        SSetTemperature(mob, baseline + 20f);
        var before = STemperature(mob);

        SEatFully(mob, food);
        STickPeriodicStatus("TemperatureRegulationStatusEffect");

        var after = STemperature(mob);

        Assert.That(after, Is.LessThan(before),
            "Cold should lower the body temperature of an entity above its baseline.");
        Assert.That(after, Is.GreaterThanOrEqualTo(baseline),
            "Cold should never push an entity below its normal body temperature.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies Warm does nothing for an entity that is already at or above its normal body temperature.")]
    public void WarmIgnoresWarmEntity()
    {
        var mob = SSpawn("MobHuman");
        var food = SSpawn(TestWarmProto);

        var baseline = SNormalBodyTemperature(mob);
        SSetTemperature(mob, baseline + 5f);
        var before = STemperature(mob);

        SEatFully(mob, food);
        STickPeriodicStatus("TemperatureRegulationStatusEffect");

        Assert.That(STemperature(mob), Is.EqualTo(before).Within(0.01f),
            "Warm should not affect an entity that is already above its normal body temperature.");
    }

    [Test, RunOnSide(Side.Server)]
    [Description("Verifies FoodEffectRadWick reduces incoming radiation damage.")]
    public void RadWickReducesRadiationDamage()
    {
        var withFood = SSpawn("MobHuman");
        var without = SSpawn("MobHuman");
        var food = SSpawn(TestRadWickProto);

        SEatFully(withFood, food);

        var damageable = SEntMan.System<DamageableSystem>();
        var radiation = new DamageSpecifier();
        radiation.DamageDict["Radiation"] = FixedPoint2.New(100);

        damageable.TryChangeDamage(withFood, radiation);
        damageable.TryChangeDamage(without, radiation);

        var mitigated = TotalDamage(withFood);
        var unmitigated = TotalDamage(without);

        Assert.That(mitigated, Is.LessThan(unmitigated),
            "Rad wick should reduce the radiation damage taken.");
        Assert.That(mitigated.Float(), Is.EqualTo(unmitigated.Float() * 0.3f).Within(0.5f),
            "Rad wick should scale radiation damage to 30%.");
    }

    /// <summary>
    /// Consumes everything the food has left, which is what makes its food effects apply.
    /// </summary>
    private void SEatFully(EntityUid consumer, EntityUid food, EntityUid? user = null)
    {
        SConsume(consumer, food, null, user);
    }

    /// <summary>
    /// Consumes a single bite of <paramref name="volume"/> units, leaving the rest for later bites.
    /// </summary>
    private void SBite(EntityUid consumer, EntityUid food, float volume, EntityUid? user = null)
    {
        SConsume(consumer, food, volume, user);
    }

    /// <summary>
    /// Mirrors <c>IngestionSystem</c>: the consumed volume is split off the food's solution <em>before</em>
    /// the ingestion event is raised, so the volume left behind is accurate when <c>FoodEffectSystem</c>
    /// inspects it.
    /// </summary>
    /// <param name="volume">Volume to consume, or null to consume everything that is left.</param>
    private void SConsume(EntityUid consumer, EntityUid food, float? volume, EntityUid? user)
    {
        var containers = SEntMan.System<SharedSolutionContainerSystem>();
        var split = new Solution();
        var requested = volume ?? 5f;

        var solutionName = SComp<EdibleComponent>(food).Solution;

        if (containers.TryGetSolution(food, solutionName, out var solutionEnt, out var solution))
        {
            var amount = volume == null
                ? solution.Volume
                : FixedPoint2.Min(FixedPoint2.New(requested), solution.Volume);

            if (amount > FixedPoint2.Zero)
                split = containers.SplitSolution(solutionEnt.Value, amount);
        }

        // Keep the simulated bite plausible when the food has no measurable solution left.
        if (split.Volume == FixedPoint2.Zero)
            split.AddReagent(NutrimentReagentId, FixedPoint2.New(requested));

        var ev = new IngestedEvent(user ?? consumer, consumer, split, false, false);
        SEntMan.EventBus.RaiseLocalEvent(food, ref ev);
    }

    private FixedPoint2 TotalDamage(EntityUid uid)
    {
        return _damageable.GetTotalDamage(uid);
    }

    private float SCritThreshold(EntityUid uid)
    {
        return SComp<StaminaComponent>(uid).CritThreshold;
    }

    private float SDecay(EntityUid uid)
    {
        return SComp<StaminaComponent>(uid).Decay;
    }

    /// <summary>
    /// Reads the four damage thresholds used to represent maximum health on a mob.
    /// </summary>
    private (float SoftCritical, float HardCritical, float Dead) SThresholds(EntityUid uid)
    {
        return (SThreshold(uid, "SoftCritical"), SThreshold(uid, "HardCritical"), SThreshold(uid, "Dead"));
    }

    /// <summary>
    /// Reads a single mob state threshold by name.
    /// </summary>
    private float SThreshold(EntityUid uid, string state)
    {
        var thresholds = SEntMan.System<MobThresholdSystem>();
        var mobState = Enum.Parse<MobState>(state);
        Assert.That(thresholds.TryGetThresholdForState(uid, mobState, out var value), Is.True,
            $"Expected a '{state}' threshold on the mob.");

        return value!.Value.Float();
    }

    private float SNormalBodyTemperature(EntityUid uid)
    {
        return SComp<ThermalRegulatorComponent>(uid).NormalBodyTemperature;
    }

    /// <summary>
    /// Builds a single-type damage specifier for test use.
    /// </summary>
    private static DamageSpecifier MakeDamage(string type, float amount)
    {
        var spec = new DamageSpecifier();
        spec.DamageDict[type] = FixedPoint2.New(amount);
        return spec;
    }

    private float STemperature(EntityUid uid)
    {
        return SEntMan.GetComponent<TemperatureComponent>(uid).Temperature;
    }

    private void SSetTemperature(EntityUid uid, float kelvin)
    {
        var temperature = SEntMan.System<SharedTemperatureSystem>();
        var comp = SEntMan.GetComponent<TemperatureComponent>(uid);
        var delta = (kelvin - comp.Temperature) * comp.HeatCapacity;
        temperature.ChangeHeat((uid, comp), delta, ignoreHeatResistance: true);
    }

    /// <summary>
    /// Forces the periodic effect system to run now, so we do not have to wait for a real interval.
    /// </summary>
    private void STickPeriodicStatus(string componentName)
    {
        switch (componentName)
        {
            case "PeriodicHealthChangeStatusEffect":
            {
                var sys = SEntMan.System<PeriodicHealthChangeStatusEffectSystem>();
                FastForward<PeriodicHealthChangeStatusEffectComponent>(sys);
                sys.Update(0f);
                break;
            }
            case "TemperatureRegulationStatusEffect":
            {
                var sys = SEntMan.System<TemperatureRegulationStatusEffectSystem>();
                FastForward<TemperatureRegulationStatusEffectComponent>(sys);
                sys.Update(0f);
                break;
            }
            default:
                Assert.Fail($"Unknown periodic status component '{componentName}'.");
                break;
        }
    }

    /// <summary>
    /// Moves each effect's next-tick time into the past so the next <c>Update</c> call fires it.
    /// </summary>
    private void FastForward<T>(EntitySystem system) where T : Component
    {
        var query = SEntMan.EntityQueryEnumerator<T>();
        while (query.MoveNext(out var uid, out var comp))
        {
            switch (comp)
            {
                case PeriodicHealthChangeStatusEffectComponent periodic:
                    periodic.NextTick = TimeSpan.Zero;
                    break;
                case TemperatureRegulationStatusEffectComponent regulation:
                    regulation.NextTick = TimeSpan.Zero;
                    break;
            }

            SEntMan.Dirty(uid, comp);
        }
    }

    /// <summary>
    /// Removes a status effect the same way a natural expiry would, so we can observe cleanup.
    /// </summary>
    /// <remarks>
    /// <c>TryRemoveStatusEffect</c> only queues the deletion, which would not process until the next
    /// tick, so the effect entity is deleted immediately. That makes the container raise
    /// <c>EntRemovedFromContainerMessage</c> right away, which in turn raises
    /// <c>StatusEffectRemovedEvent</c> after the effect has left the container — matching real expiry.
    /// </remarks>
    private void SRemoveStatus(EntityUid target, string proto)
    {
        var status = SEntMan.System<StatusEffectsSystem>();
        Assert.That(status.TryGetStatusEffect(target, proto, out var effect), Is.True,
            $"Expected status effect '{proto}' to be present.");

        SDeleteNow(effect.Value);
    }
}
