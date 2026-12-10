
namespace Liberty.Client;
using static Liberty.Client.GameflowHandlers_cpp;

public partial class IClientImpl
{
    public override void Send_FLPACKET_SERVER_SETSHIPARCH(uint client, uint arch_id)
    {
        Player_SetShipArch(arch_id);
    }

    public override void Send_FLPACKET_SERVER_SETHULLSTATUS(uint client, float status)
    {
        Player_SetHullStatus(status);
    }

    public override void Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(uint client, StdList<CollisionGroupDesc> groups)
    {
        Player_SetCollisionGroups(groups);
    }

    public override void Send_FLPACKET_SERVER_SETEQUIPMENT(uint client, EquipDescVector equipment)
    {
        EquipDescList list = new(equipment);
        Player_SetEquipment(list);
    }

    public override void Send_FLPACKET_SERVER_SETADDITEM(uint client, uint combined, EquipDesc item)
    {
        Player_AddItem(combined, item);
    }

    public override void Send_FLPACKET_SERVER_SETREMOVEITEM(uint client, uint result, ushort id, uint count)
    {
        Player_RemoveItem(result, id, (int)count);
    }

    public override void Send_FLPACKET_SERVER_SETSTARTROOM(uint client, uint @base, uint room)
    {
        locationController.set_start_room(@base, room);
    }

    public override void Send_FLPACKET_SERVER_GFUPDATECHAR(uint client, CharacterProperties character)
    {
        locationController.update_character(character);
    }

    public override void Send_FLPACKET_SERVER_GFDESTROYCHARACTER(uint client, uint room, uint id)
    {
        locationController.destroy_character(room, id);
    }

    public override void Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(uint client, uint room)
    {
        locationController.complete_character_list(room);
    }

    public override void Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(uint client, ScriptBehavior behavior)
    {
        ScriptBehavior patched = behavior.Clone();
        patched.skippable = true;
        locationController.update_script_behavior(patched);
    }

    public override void Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(uint client, uint room, uint id)
    {
        locationController.destroy_script_behavior(room, id);
    }

    public override void Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(uint client, uint room)
    {
        locationController.complete_script_behavior_list(room);
    }

    public override void Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(uint client, AmbientScriptProperties script)
    {
        locationController.update_ambient_script(script);
    }

    public override void Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(uint client, uint room, uint id)
    {
        locationController.destroy_ambient_script(room, id);
    }

    public override void Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(uint client, uint room)
    {
        locationController.complete_ambient_script_list(room);
    }

    public override void Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(uint client, uint @base, uint id)
    {
        locationController.destroy_mission_computer(@base, id);
    }

    public override void Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(uint client, MissionVendorProperties mission)
    {
        locationController.update_mission_computer(mission);
    }

    public override void Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(uint client, uint @base)
    {
        locationController.complete_mission_computer_list(@base);
    }

    public override void Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(uint client, MissionVendorAcceptance acceptance)
    {
        MissionVendor_Acceptance(acceptance);
    }

    public override void Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(uint client, uint reason)
    {
        missionVendorWhyEmpty = reason;
    }

    public override void Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(uint client, uint @base, uint id)
    {
        locationController.destroy_news_broadcast(@base, id);
    }

    public override void Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(uint client, NewsBroadcastProperties news)
    {
        locationController.update_news_broadcast(news);
    }

    public override void Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(uint client, uint @base)
    {
        locationController.complete_news_broadcast_list(@base);
    }

    public override void Send_FLPACKET_SERVER_MISSIONSAVEA(uint client, uint strid)
    {
        Globals.g_pServer!.MissionSaveB(client, strid);
    }
}

internal static partial class GameflowHandlers_cpp
{
}
