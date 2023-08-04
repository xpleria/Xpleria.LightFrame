namespace Xpleria.Example.Module.SelfHost;

using Lamar;
using Microsoft.Extensions.Logging;
using Xpleria.App.AspNetCore;
using Xpleria.App.AspNetCore.Settings;
using Xpleria.App.Config;
using Xpleria.Example.Module.Abstractions;
using Xpleria.Example.Module.SelfHost.Config;
using Xpleria.Example.Web;

public class ExampleSelfHostModule : SelfHostModule<IExamplePlugin>
{
    public ExampleSelfHostModule(IContainer applicationContainer, ILogger<ExampleSelfHostModule> logger)
        : base("Example Self Host Module", applicationContainer, logger)
    {
    }

    public override IComponentConfig ComponentConfig { get; protected set; } = new ComponentConfig<ExampleDevConfig, EmptyJsonConfig>();

    protected override void ConfigureSettings(IAspNetCoreSettings aspNetCoreSettings)
    {
        base.ConfigureSettings(aspNetCoreSettings);

        aspNetCoreSettings.WebRootAssembly = WebRootInfo.WebRootAssembly;
        aspNetCoreSettings.WebRootNamespace = WebRootInfo.WebRootNamespace;
    }
}
