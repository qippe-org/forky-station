using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;

namespace Content.Client.Stylesheets;

public abstract partial class Sheetlet<T>
{
    [Dependency] protected IResourceCache ResCache = default!;

    [Dependency] protected IConfigurationManager Cfg = default!;

    protected Sheetlet()
    {
        IoCManager.InjectDependencies(this);
    }

    public abstract StyleRule[] GetRules(T sheet, object config);
}
