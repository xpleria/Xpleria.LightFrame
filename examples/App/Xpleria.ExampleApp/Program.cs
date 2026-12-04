using Xpleria.LightFrame;
using Xpleria.LightFrame.DependencyInjection;

// The Example Self Host Module keeps its settings in the legacy JsonConfig model, so this console
// host registers the legacy store serializer (Xpleria.LightFrame.NewtonsoftJson). The SelfHost
// entry points register it themselves; a plain console host has to.
ServiceFactory.RunConsoleApplication(configureServices: services => services.AddLightFrameNewtonsoftJson());
