namespace Xpleria.Example.Module.SelfHost.Config;

using Xpleria.App.Config;

public class ExampleDevConfig : JsonConfig
{
    public string AnotherParameter { get; set; } = "another value";

    public string ConfigParameter { get; } = "some-value";
}
