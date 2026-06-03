using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Party;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace LeaderTargetSync;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/ltsync";

    private readonly Configuration config;
    private DateTime nextUpdate = DateTime.MinValue;
    private ulong lastMirroredTargetId;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<PluginServices>();

        config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        config.Initialize(pluginInterface);

        PluginServices.CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Leader Target Sync. Try /ltsync help.",
            ShowInHelp = true,
        });

        PluginServices.Framework.Update += OnFrameworkUpdate;
        Print("loaded. Use /ltsync help.");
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
            SyncTarget();
        }
        catch (Exception ex)
        {
            PluginServices.Log.Error(ex, "Target sync failed.");
        }
    }

    private void SyncTarget()
    {
        var localPlayer = PluginServices.ObjectTable.LocalPlayer;
        if (localPlayer is null)
        {
            return;
        }

        var leader = FindLeader();
        var leaderObject = leader?.GameObject;
        if (leaderObject is null || !leaderObject.IsValid() || leaderObject.GameObjectId == localPlayer.GameObjectId)
        {
            ClearTargetIfNeeded();
            lastMirroredTargetId = 0;
            return;
        }

        var leaderTarget = leaderObject.TargetObject;
        if (!IsValidMirrorTarget(leaderTarget, localPlayer))
        {
            ClearTargetIfNeeded();
            lastMirroredTargetId = 0;
            return;
        }

        var currentTarget = PluginServices.TargetManager.Target;
        if (currentTarget?.GameObjectId == leaderTarget!.GameObjectId)
        {
            lastMirroredTargetId = leaderTarget.GameObjectId;
            return;
        }

        PluginServices.TargetManager.Target = leaderTarget;
        lastMirroredTargetId = leaderTarget.GameObjectId;
    }

    private bool IsValidMirrorTarget(IGameObject? target, IGameObject localPlayer)
    {
        if (target is null || !target.IsValid() || !target.IsTargetable)
        {
            return false;
        }

        if (target.GameObjectId == localPlayer.GameObjectId)
        {
            return false;
        }

        if (config.IgnoreDeadTargets && target.IsDead)
        {
            return false;
        }

        if (config.BattleTargetsOnly && target is not IBattleChara)
        {
            return false;
        }

        if (target.ObjectKind is ObjectKind.Pc or ObjectKind.EventObj or ObjectKind.Aetheryte)
        {
            return false;
        }

        return true;
    }

    private void ClearTargetIfNeeded()
    {
        if (!config.ClearWhenLeaderHasNoTarget)
        {
            return;
        }

        var currentTarget = PluginServices.TargetManager.Target;
        if (currentTarget is not null)
        {
            PluginServices.TargetManager.Target = null;
        }
    }

    private IPartyMember? FindLeader()
    {
        if (config.LeaderSlot is >= 1 and <= 8)
        {
            return PluginServices.PartyList[config.LeaderSlot - 1];
        }

        if (!string.IsNullOrWhiteSpace(config.LeaderName))
        {
            foreach (var member in PluginServices.PartyList)
            {
                if (string.Equals(member.Name.TextValue, config.LeaderName.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return member;
                }
            }
        }

        if (config.UsePartyLeaderWhenUnset && PluginServices.PartyList.Length > 0)
        {
            var index = (int)PluginServices.PartyList.PartyLeaderIndex;
            if (index >= 0 && index < PluginServices.PartyList.Length)
            {
                return PluginServices.PartyList[index];
            }
        }

        return null;
    }

    private void OnCommand(string command, string arguments)
    {
        var args = SplitArguments(arguments);
        if (args.Count == 0)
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
            case "leader":
                SetLeaderName(args);
                break;
            case "slot":
                SetLeaderSlot(args);
                break;
            case "clear":
                SetBoolean(args, value => config.ClearWhenLeaderHasNoTarget = value, "clear when leader has no target");
                break;
            case "battleonly":
                SetBoolean(args, value => config.BattleTargetsOnly = value, "battle targets only");
                break;
            case "dead":
                SetBoolean(args, value => config.IgnoreDeadTargets = value, "ignore dead targets");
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

    private void SetLeaderName(IReadOnlyList<string> args)
    {
        if (args.Count < 2)
        {
            config.LeaderName = string.Empty;
            config.LeaderSlot = 0;
            config.Save();
            Print("leader cleared. Party leader fallback is active.");
            return;
        }

        config.LeaderName = string.Join(' ', args.Skip(1)).Trim();
        config.LeaderSlot = 0;
        config.Save();
        Print($"leader set to '{config.LeaderName}'.");
    }

    private void SetLeaderSlot(IReadOnlyList<string> args)
    {
        if (args.Count < 2 || !int.TryParse(args[1], out var slot) || slot is < 0 or > 8)
        {
            Print("slot must be 0-8. Use 0 to disable slot mode.");
            return;
        }

        config.LeaderSlot = slot;
        if (slot != 0)
        {
            config.LeaderName = string.Empty;
        }

        config.Save();
        Print(slot == 0 ? "leader slot cleared." : $"leader slot set to {slot}.");
    }

    private void SetBoolean(IReadOnlyList<string> args, Action<bool> setter, string label)
    {
        if (args.Count < 2 || !TryParseBool(args[1], out var value))
        {
            Print($"usage: {CommandName} {args[0]} on/off");
            return;
        }

        setter(value);
        config.Save();
        Print($"{label}: {(value ? "on" : "off")}.");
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

    private static bool TryParseBool(string text, out bool value)
    {
        switch (text.ToLowerInvariant())
        {
            case "on":
            case "true":
            case "1":
            case "yes":
                value = true;
                return true;
            case "off":
            case "false":
            case "0":
            case "no":
                value = false;
                return true;
            default:
                value = false;
                return false;
        }
    }

    private void PrintStatus()
    {
        var leader = config.LeaderSlot != 0
            ? $"slot {config.LeaderSlot}"
            : !string.IsNullOrWhiteSpace(config.LeaderName)
                ? config.LeaderName
                : "party leader fallback";

        Print($"enabled={config.Enabled}, leader={leader}, clear={config.ClearWhenLeaderHasNoTarget}, battleOnly={config.BattleTargetsOnly}, ignoreDead={config.IgnoreDeadTargets}, interval={config.UpdateIntervalMs}ms, lastTarget={lastMirroredTargetId:X}.");
    }

    private static void PrintHelp()
    {
        Print("commands: on, off, toggle, status");
        Print("leader <full name> | leader   (clears name and uses party leader fallback)");
        Print("slot <1-8> | slot 0   (slot mode overrides name)");
        Print("clear on/off, battleonly on/off, dead on/off, interval <16-1000>");
    }

    private static List<string> SplitArguments(string arguments)
    {
        return arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }

    private static void Print(string message)
    {
        PluginServices.ChatGui.Print($"[LeaderTargetSync] {message}");
    }
}
