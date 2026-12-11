namespace Xpleria.Example.GenericHost.Greeting;

using Xpleria.LightFrame.Configuration;

// The strongly typed settings. The framework binds them from the "Greeting" section of the file.
public sealed class GreetingSettings
{
    public string Message { get; set; } = "Hello from LightFrame";

    public int Repeat { get; set; } = 1;
}

// The self-description of the settings file. The framework creates the file with defaults when it
// is missing, repairs only a section that cannot be bound, and binds the section to
// IOptions<GreetingSettings>. The file is <config folder>/greeting/greeting-settings.json.
public sealed class GreetingSettingsConfig : ComponentConfig<GreetingSettings>
{
    public override string RelativePath => "greeting/greeting-settings";

    public override string SectionName => "Greeting";

    // false is the default. Set it to true to watch the file and get IOptionsMonitor changes.
    public override bool ReloadOnChange => false;

    // false is the default. Only a component that opts in can be written by the settings hub.
    public override bool UserEditable => false;

    // Optional. The embedded schema is served to the settings UI (see the csproj).
    public override string? SchemaResourceName => "GreetingSettings.schema.json";
}
