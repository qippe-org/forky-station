using Content.IntegrationTests.Fixtures;
using Content.Shared._Qippe.QVars;
using Robust.Shared.Configuration;

namespace Content.IntegrationTests.Tests.UiBackdrop;

/// <summary>
/// Guards the CVar values the frosted-glass backdrop depends on.
/// </summary>
/// <remarks>
/// <para>
/// The overlay itself cannot be exercised here, because drawing needs a live client and a real GL
/// context. What is worth checking is the data the overlay reads, since a bad default is invisible
/// until someone opens a window in game.
/// </para>
/// <para>
/// The panel alpha in particular has a footgun: <c>WindowSheetlet</c> multiplies window backgrounds by
/// it, so a default of 1 silently disables the whole effect while everything still "works".
/// </para>
/// </remarks>
[TestFixture]
[TestOf(typeof(QVars))]
public sealed class UiBackdropCvarTest : GameTest
{
    private static readonly CVarDef[] BackdropCVars =
    [
        QVars.UiBackdropBlurEnabled,
        QVars.UiBackdropBlurStrength,
        QVars.UiBackdropTint,
        QVars.UiBackdropPanelTransparency,
        QVars.UiBackdropFadeIn,
        QVars.UiBackdropFadeOut,
    ];

    [Test]
    public void DefaultsProduceAVisibleEffect()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(QVars.UiBackdropBlurEnabled.DefaultValue, Is.True,
                "The backdrop blur ships enabled; otherwise the feature looks broken out of the box.");

            Assert.That(QVars.UiBackdropBlurStrength.DefaultValue, Is.GreaterThan(0f),
                "A strength of 0 makes the blur radius 0, which is indistinguishable from the feature being off.");

            Assert.That(QVars.UiBackdropTint.DefaultValue, Is.InRange(0f, 1f),
                "Tint is mixed straight into the shader, so it has to be a 0..1 ratio.");

            // The one that matters: at 0 transparency the panels are opaque and the blur behind them is
            // never seen, so the default has to leave some transparency. This assertion is the guard
            // against the original bug, where the CVar was an opacity and its default of 0.75 plus a
            // user dragging it to 100% silently disabled the whole effect.
            Assert.That(QVars.UiBackdropPanelTransparency.DefaultValue, Is.GreaterThan(0f),
                "Zero transparency means opaque panels, which hide the backdrop blur entirely.");

            Assert.That(QVars.UiBackdropPanelTransparency.DefaultValue, Is.LessThanOrEqualTo(1f),
                "Transparency is a 0..1 ratio.");

            // The fade durations have to be non-negative, or the ramp in FrameUpdate divides by a
            // negative number and the effect animates in the wrong direction.
            Assert.That(QVars.UiBackdropFadeIn.DefaultValue, Is.GreaterThanOrEqualTo(0f),
                "A negative fade-in makes the accumulation ramp run backwards.");

            Assert.That(QVars.UiBackdropFadeOut.DefaultValue, Is.GreaterThanOrEqualTo(0f),
                "A negative fade-out makes the deaccumulation ramp run backwards.");

            // Zero is legal (instant transition) but shipping with it defeats the point of the feature.
            Assert.That(QVars.UiBackdropFadeIn.DefaultValue, Is.GreaterThan(0f),
                "Shipping with a zero fade-in means the blur still pops on instead of accumulating.");
        }
    }

    /// <summary>
    /// Every backdrop CVar must be client-only. The effect is purely cosmetic, so syncing it from the
    /// server would be wasted bandwidth and would let a server force a client rendering setting.
    /// </summary>
    [Test]
    public void AllBackdropCVarsAreClientOnlyAndArchived()
    {
        foreach (var cvar in BackdropCVars)
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(cvar.Flags & CVar.CLIENTONLY, Is.Not.EqualTo(CVar.NONE),
                    $"{cvar.Name} must be CLIENTONLY.");

                Assert.That(cvar.Flags & CVar.ARCHIVE, Is.Not.EqualTo(CVar.NONE),
                    $"{cvar.Name} must be ARCHIVE, or players lose the setting every restart.");

                Assert.That(cvar.Flags & CVar.SERVERONLY, Is.EqualTo(CVar.NONE),
                    $"{cvar.Name} cannot be both client-only and server-only.");

                Assert.That(cvar.Name, Does.StartWith("ui."),
                    $"{cvar.Name} should live under the ui.* namespace, alongside the rest of the UI options.");
            }
        }
    }
}

