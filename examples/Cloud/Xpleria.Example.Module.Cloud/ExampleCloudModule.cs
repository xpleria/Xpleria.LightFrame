namespace Xpleria.Example.Module.Cloud;

using Lamar;
using Microsoft.Extensions.Logging;
using Xpleria.App.AspNetCore.Settings;
using Xpleria.App.Cloud;
using Xpleria.Example.Module.Abstractions;
using Xpleria.Example.Web;

public class ExampleCloudModule : CloudModule<IExamplePlugin>
{
    public ExampleCloudModule(IContainer applicationContainer, ILogger<ExampleCloudModule> logger)
        : base("Example Cloud Module", applicationContainer, logger)
    {
    }


    /// <inheritdoc/>
    protected override void ConfigureSettings(IAspNetCoreSettings aspNetCoreSettings)
    {
        base.ConfigureSettings(aspNetCoreSettings);

        aspNetCoreSettings.WebRootAssembly = WebRootInfo.WebRootAssembly;
        aspNetCoreSettings.WebRootNamespace = WebRootInfo.WebRootNamespace;
    }
}
