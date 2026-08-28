namespace Xpleria.Example.Module.SelfHost;

using Microsoft.Extensions.Logging;
using Xpleria.Example.Module;
using Xpleria.Example.Module.SelfHost.Config;
using Xpleria.Example.Web;
using Xpleria.LightFrame.SelfHost;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Web.Settings;
using Xpleria.LightFrame.Config;

public class ExampleSelfHostModule(IServiceProvider applicationServiceProvider, ILogger<ExampleSelfHostModule> logger) : SelfHostModule<IComponent, IExamplePlugin>("Example Self Host Module", applicationServiceProvider, logger)
{
    public override IElementConfig ElementConfig { get; protected set; } = new ComponentConfig<ExampleDevConfig, EmptyJsonConfig>();

    protected override void ConfigureSettings(IWebSettings webSettings)
    {
        base.ConfigureSettings(webSettings);

        webSettings.WebRootAssembly = WebRootInfo.WebRootAssembly;
        webSettings.WebRootNamespace = WebRootInfo.WebRootNamespace;
    }
}
