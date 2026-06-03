using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace LeaderTargetSync;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/ltsync";

    private readonly Configuration config;
    private DateTime nextUpdate = DateTime.MinValue;
    private ulong lastAssistedTargetId;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<PluginServices>();

        config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        config.Initialize(pluginInterface);

        PluginServices.CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Repeatedly assists the party leader. Try /ltsync help.",
            ShowInHelp = true,
        });

        PluginServices.Framework.Update += OnFrameworkUpdate;
        Print("loaded. Use /ltsync on.");
    }

    public void Dispose()
    {
        PluginServices.Framework.Update -= OnFrameworkUpdate;
        PluginServices.CommandManager.RemoveHandler(CommandName);
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        if (!config.Enabled || DateTime.UtcNow < nextUpdate)
        {
            return;
        }

        nextUpdate = DateTime.UtcNow.AddMilliseconds(Math.Clamp(config.UpdateIntervalMs, 16, 1000));

        try
        {
            AssistPartyLeader();
        }
        catch (Exception ex)
        {
            PluginServices.Log.Error(ex, "Leader assist failed.");
        }
    }

    private void AssistPartyLeader()
    {
        var localPlayer = PluginServices.ObjectTable.LocalPlayer;
        if (localPlayer is null || PluginServices.PartyList.Length == 0)
        {
            return;
        }

        var leaderIndex = (int)PluginServices.PartyList.PartyLeaderIndex;
        if (leaderIndex < 0 || leaderIndex >= PluginServices.PartyList.Length)
        {
            return;
        }

        var leaderObject = PluginServices.PartyList[leaderIndex]?.GameObject;
        if (leaderObject is null || !leaderObject.IsValid() || leaderObject.GameObjectId == localPlayer.GameObjectId)
        {
            return;
        }

        var leaderTarget = leaderObject.TargetObject;
        if (leaderTarget is null || !leaderTarget.IsValid() || !leaderTarget.IsTargetable || leaderTarget.GameObjectId == localPlayer.GameObjectId)
        {
            return;
        }

        PluginServices.TargetManager.Target = leaderTarget;
        lastAssistedTargetId = leaderTarget.GameObjectId;
    }

    private void OnCommand(string command, string arguments)
    {
        var args = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (args.Length == 0)
        {
            PrintStatus();
            return;
        }

        switch (args[0].ToLowerInvariant())
        {
            case "on":
            case "enable":
                config.Enabled = true;
                config.Save();
                Print("enabled.");
                break;
            case "off":
            case "disable":
                config.Enabled = false;
                config.Save();
                Print("disabled.");
                break;
            case "toggle":
                config.Enabled = !config.Enabled;
                config.Save();
                Print(config.Enabled ? "enabled." : "disabled.");
                break;
            case "interval":
                SetInterval(args);
                break;
            case "status":
                PrintStatus();
                break;
            case "help":
            default:
                PrintHelp();
                break;
        }
    }

    private void SetInterval(IReadOnlyList<string> args)
    {
        if (args.Count < 2 || !int.TryParse(args[1], out var interval) || interval is < 16 or > 1000)
        {
            Print("interval must be between 16 and 1000 ms.");
            return;
        }

        config.UpdateIntervalMs = interval;
        config.Save();
        Print($"interval set to {interval} ms.");
    }

    private void PrintStatus()
    {
        Print($"enabled={config.Enabled}, leader=party leader, interval={config.UpdateIntervalMs}ms, lastAssist={lastAssistedTargetId:X}.");
    }

    private static void PrintHelp()
    {
        Print("commands: on, off, toggle, status, interval <16-1000>");
        Print("When enabled, this repeatedly sets your target to the party leader's current target.");
    }

    private static void Print(string message)
    {
        PluginServices.ChatGui.Print($"[LeaderTargetSync] {message}");
    }
}
