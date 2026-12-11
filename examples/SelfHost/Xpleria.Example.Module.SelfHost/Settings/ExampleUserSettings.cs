namespace Xpleria.Example.Module.SelfHost.Settings;

using Xpleria.LightFrame.Configuration;

// User-editable settings of the example module. The config is discovered by the assembly scan, and
// UserEditable = true puts it in the SettingsUpdated snapshot, keyed by the settings type's full name.
public sealed class ExampleUserSettings
{
    public string Greeting { get; set; } = "Hello from the example";

    public int RefreshSeconds { get; set; } = 30;
}

// The file is <config folder>/example/example-user-settings.json, with the values under the
// "ExampleUserSettings" section.
public sealed class ExampleUserSettingsConfig : ComponentConfig<ExampleUserSettings>
{
    public override string RelativePath => "example/example-user-settings";

    public override string SectionName => "ExampleUserSettings";

    public override bool ReloadOnChange => false;

    public override bool UserEditable => true;
}
