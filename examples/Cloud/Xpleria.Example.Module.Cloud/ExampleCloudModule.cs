namespace Xpleria.Example.Module.Cloud;

using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Web.Settings;
using Xpleria.LightFrame.Cloud;
using Xpleria.Example.Module;
using Xpleria.Example.Web;

public class ExampleCloudModule(IServiceProvider applicationServiceProvider, ILogger<ExampleCloudModule> logger) : CloudModule<IExamplePlugin>("Example Cloud Module", applicationServiceProvider, logger)
{
    /// <inheritdoc/>
    protected override void ConfigureSettings(IWebSettings webSettings)
    {
        base.ConfigureSettings(webSettings);

        webSettings.WebRootAssembly = WebRootInfo.WebRootAssembly;
        webSettings.WebRootNamespace = WebRootInfo.WebRootNamespace;
    }
}
