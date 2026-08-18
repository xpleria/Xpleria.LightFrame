namespace Xpleria.Example.Module.Cloud;

using Lamar;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Web.Settings;
using Xpleria.LightFrame.Cloud;
using Xpleria.Example.Module;
using Xpleria.Example.Web;

public class ExampleCloudModule : CloudModule<IExamplePlugin>
{
    public ExampleCloudModule(IContainer applicationContainer, ILogger<ExampleCloudModule> logger)
        : base("Example Cloud Module", applicationContainer, logger)
    {
    }


    /// <inheritdoc/>
    protected override void ConfigureSettings(IWebSettings webSettings)
    {
        base.ConfigureSettings(webSettings);

        webSettings.WebRootAssembly = WebRootInfo.WebRootAssembly;
        webSettings.WebRootNamespace = WebRootInfo.WebRootNamespace;
    }
}
