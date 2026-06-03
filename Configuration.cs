using Dalamud.Configuration;
using Dalamud.Plugin;

namespace LeaderTargetSync;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public bool Enabled { get; set; }

    public string LeaderName { get; set; } = string.Empty;

    public int LeaderSlot { get; set; }

    public bool UsePartyLeaderWhenUnset { get; set; } = true;

    public bool ClearWhenLeaderHasNoTarget { get; set; } = true;

    public bool BattleTargetsOnly { get; set; } = true;

    public bool IgnoreDeadTargets { get; set; } = true;

    public int UpdateIntervalMs { get; set; } = 100;

    [NonSerialized]
    private IDalamudPluginInterface? pluginInterface;

    public void Initialize(IDalamudPluginInterface pi)
    {
        pluginInterface = pi;
    }

    public void Save()
    {
        pluginInterface?.SavePluginConfig(this);
    }
}
