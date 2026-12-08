using Robust.Shared.Configuration;

namespace Content.Shared._Qippe.QVars;

public sealed partial class QVars
{
    /// <summary>
    /// When false, food no longer applies entity effects on consumption.
    /// </summary>
    public static readonly CVarDef<bool> FoodEffectsEnabled =
        CVarDef.Create("food_effects.enabled", true, CVar.SERVERONLY | CVar.ARCHIVE);
}
