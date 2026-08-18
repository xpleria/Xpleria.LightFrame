namespace Xpleria.Example.Module.SelfHost;

using Lamar;
using Microsoft.Extensions.Logging;
using Xpleria.Example.Module;
using Xpleria.Example.Module.SelfHost.Config;
using Xpleria.Example.Web;
using Xpleria.LightFrame.SeflHost;
using Xpleria.LightFrame.Web.Settings;
using Xpleria.LightFrame.Config;

public class ExampleSelfHostModule : SelfHostModule<IExamplePlugin>
{
    public ExampleSelfHostModule(IContainer applicationContainer, ILogger<ExampleSelfHostModule> logger)
        : base("Example Self Host Module", applicationContainer, logger)
    {
    }

    public override IComponentConfig ComponentConfig { get; protected set; } = new ComponentConfig<ExampleDevConfig, EmptyJsonConfig>();

    protected override void ConfigureSettings(IWebSettings webSettings)
    {
        base.ConfigureSettings(webSettings);

        webSettings.WebRootAssembly = WebRootInfo.WebRootAssembly;
        webSettings.WebRootNamespace = WebRootInfo.WebRootNamespace;
    }
}
