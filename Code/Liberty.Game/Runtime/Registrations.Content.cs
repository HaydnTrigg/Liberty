
namespace Liberty.Game.Runtime;

public static partial class Registrations
{
    public static void RunContent()
    {
        MakeMsgEncounterStart();
        MakeMsgEncounterStarted();
        MakeMsgEncounterDone();
        MakeMsgEncounterTimer();
        MakeMsgShipDestroyed();
        MakeMsgShipGroupDestroyed();
        MakeMsgShipLastDestroyed();
        MakeMsgSolarDestroyed();
        MakeMsgLootCreated();
        MakeMsgLootDestroyed();
        MakeMsgLootTractored();
        MakeMsgLootAllGone();
        MakeMsgLootDocked();
        MakeMsgLootDropped();
        MakeMsgLootVanished();
        MakeMsgReturnTime();
        MakeMsgSpawnGroup();
        MakeMsgEncounterRule();
        MakeMsgEncounterEvent();
        MakeMsgDropLoot();
        MakeSHailTimer();
        MakeSNameTimer();
        MakeSLargeShipTimer();
        MakeSFormationTimer();
        RegisterGcsManager();
        MakeMusicTimer();
        MakeSmmTrigger();
        RegisterVignetteTree();
    }

    private static void MakeMsgEncounterStart()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_START = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgEncounterStarted()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_STARTED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgEncounterDone()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_DONE = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgEncounterTimer()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_TIMER = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgShipDestroyed()
    {
        Liberty.Game.Content.Globals.MSG_SHIP_DESTROYED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgShipGroupDestroyed()
    {
        Liberty.Game.Content.Globals.MSG_SHIP_GROUP_DESTROYED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgShipLastDestroyed()
    {
        Liberty.Game.Content.Globals.MSG_SHIP_LAST_DESTROYED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgSolarDestroyed()
    {
        Liberty.Game.Content.Globals.MSG_SOLAR_DESTROYED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgLootCreated()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_CREATED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgLootDestroyed()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_DESTROYED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgLootTractored()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_TRACTORED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgLootAllGone()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_ALL_GONE = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgLootDocked()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_DOCKED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgLootDropped()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_DROPPED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgLootVanished()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_VANISHED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgReturnTime()
    {
        Liberty.Game.Content.Globals.MSG_RETURN_TIME = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgSpawnGroup()
    {
        Liberty.Game.Content.Globals.MSG_SPAWN_GROUP = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgEncounterRule()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_RULE = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgEncounterEvent()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_EVENT = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeMsgDropLoot()
    {
        Liberty.Game.Content.Globals.MSG_DROP_LOOT = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeSHailTimer()
    {
        Handlers_cpp.s_hail_timer = NextTimerId();
    }

    private static void MakeSNameTimer()
    {
        FactionNames_cpp.s_name_timer = NextTimerId();
    }

    private static void MakeSLargeShipTimer()
    {
        FactionNames_cpp.s_large_ship_timer = NextTimerId();
    }

    private static void MakeSFormationTimer()
    {
        FactionNames_cpp.s_formation_timer = NextTimerId();
    }

    private static void RegisterGcsManager()
    {
        GcsManager.instance = new();
    }

    private static void MakeMusicTimer()
    {
        SpaceSupport_cpp.music_timer = NextTimerId();
    }

    private static void MakeSmmTrigger()
    {
        Liberty.Game.Content.Globals.SMM_TRIGGER = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void RegisterVignetteTree()
    {
        _ = new Liberty.Game.Content.VignetteDecisionTree();
    }
}
