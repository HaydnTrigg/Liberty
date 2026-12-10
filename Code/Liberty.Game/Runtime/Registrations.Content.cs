
namespace Liberty.Game.Runtime;

public static partial class Registrations
{
    public static void RunContent()
    {
        Content_EncounterStateMachine_EncounterMessages_12();
        Content_EncounterStateMachine_EncounterMessages_13();
        Content_EncounterStateMachine_EncounterMessages_14();
        Content_EncounterStateMachine_EncounterMessages_15();
        Content_EncounterStateMachine_EncounterMessages_16();
        Content_EncounterStateMachine_EncounterMessages_17();
        Content_EncounterStateMachine_EncounterMessages_18();
        Content_EncounterStateMachine_EncounterMessages_19();
        Content_EncounterStateMachine_EncounterMessages_20();
        Content_EncounterStateMachine_EncounterMessages_21();
        Content_EncounterStateMachine_EncounterMessages_22();
        Content_EncounterStateMachine_EncounterMessages_23();
        Content_EncounterStateMachine_EncounterMessages_24();
        Content_EncounterStateMachine_EncounterMessages_25();
        Content_EncounterStateMachine_EncounterMessages_26();
        Content_EncounterStateMachine_EncounterMessages_27();
        Content_EncounterStateMachine_EncounterMessages_28();
        Content_EncounterStateMachine_EncounterMessages_29();
        Content_EncounterStateMachine_EncounterMessages_30();
        Content_EncounterStateMachine_EncounterMessages_31();
        Content_EncounterStateMachine_EncounterMessages_32();
        Content_GCS_Handlers_37();
        Content_RandomMissionText_FactionNames_29();
        Content_RandomMissionText_FactionNames_30();
        Content_RandomMissionText_FactionNames_31();
        Content_SpaceSupport_SpaceSupport_31();
        Content_SpaceSupport_SpaceSupport_55();
        Content_StateMachineHelpers_22();
        Content_Vignette_VignetteTree_43();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_12()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_START = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_13()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_STARTED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_14()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_DONE = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_15()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_TIMER = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_16()
    {
        Liberty.Game.Content.Globals.MSG_UNKNOWN_1128 = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_17()
    {
        Liberty.Game.Content.Globals.MSG_SHIP_DESTROYED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_18()
    {
        Liberty.Game.Content.Globals.MSG_SHIP_GROUP_DESTROYED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_19()
    {
        Liberty.Game.Content.Globals.MSG_SHIP_LAST_DESTROYED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_20()
    {
        Liberty.Game.Content.Globals.MSG_SOLAR_DESTROYED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_21()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_CREATED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_22()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_DESTROYED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_23()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_TRACTORED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_24()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_ALL_GONE = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_25()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_DOCKED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_26()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_DROPPED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_27()
    {
        Liberty.Game.Content.Globals.MSG_LOOT_VANISHED = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_28()
    {
        Liberty.Game.Content.Globals.MSG_RETURN_TIME = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_29()
    {
        Liberty.Game.Content.Globals.MSG_SPAWN_GROUP = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_30()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_RULE = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_31()
    {
        Liberty.Game.Content.Globals.MSG_ENCOUNTER_EVENT = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_EncounterStateMachine_EncounterMessages_32()
    {
        Liberty.Game.Content.Globals.MSG_DROP_LOOT = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_GCS_Handlers_37()
    {
        Handlers_cpp.s_hail_timer = NextTimerId();
    }

    private static void Content_RandomMissionText_FactionNames_29()
    {
        FactionNames_cpp.s_name_timer = NextTimerId();
    }

    private static void Content_RandomMissionText_FactionNames_30()
    {
        FactionNames_cpp.s_large_ship_timer = NextTimerId();
    }

    private static void Content_RandomMissionText_FactionNames_31()
    {
        FactionNames_cpp.s_formation_timer = NextTimerId();
    }

    private static void Content_SpaceSupport_SpaceSupport_31()
    {
        GcsManager.instance = new();
    }

    private static void Content_SpaceSupport_SpaceSupport_55()
    {
        SpaceSupport_cpp.music_timer = NextTimerId();
    }

    private static void Content_StateMachineHelpers_22()
    {
        Liberty.Game.Content.Globals.SMM_TRIGGER = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Content_Vignette_VignetteTree_43()
    {
        VignetteTree_cpp.s_vignette_tree = new();
    }
}
