using BepInEx.Configuration;
using BepInEx.Logging;

namespace GorillaFlux;

internal static class PluginLoader
{
    internal static PluginRuntime Load(ConfigFile config, ManualLogSource log)
    {
        var runtime = new PluginRuntime(config, log);
        try
        {
            runtime.Initialize();
            return runtime;
        }
        catch
        {
            runtime.Dispose();
            throw;
        }
    }
}