using BepInEx;
using BepInEx.Unity.IL2CPP;

namespace SpellBrigadeMinimap
{
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency(MoreEventsBridge.PluginGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(TrinketsBridge.PluginGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "SpellBrigadeMinimap";
        public const string Name = "Minimap";
        public const string Version = "1.3.7";

        public override void Load()
        {
            Mod.Log = Log;
            Mod.Settings = new MinimapConfig(Config);
            Spawned.Install();
            AddComponent<MinimapBehaviour>();
            Log.LogInfo($"{Name} {Version} loaded");
        }
    }
}
