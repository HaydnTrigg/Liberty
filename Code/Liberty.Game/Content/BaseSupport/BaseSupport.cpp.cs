
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using static Liberty.Game.Content.BaseSupport_cpp;

public static partial class Globals
{
    public static void GetNpcPlacements(uint location, List<int> placements)
    {
        int count = Pub.GF.GetNumCharacterPlacements(location);
        for (int i = 0; i < count; i++)
        {
            string name = Pub.GF.GetCharacterPlacementName(location, i)!;
            int level = 0;
            int found = global::System.MemoryExtensions.IndexOfAnyExcept(global::System.MemoryExtensions.AsSpan(name), '\\', '/');
            int start = found;
            while (start != -1)
            {
                found = global::System.MemoryExtensions.IndexOfAny(global::System.MemoryExtensions.AsSpan(name, start), '\\', '/');
                int end = found == -1 ? -1 : start + found;
                string part = name.Substring(start, end == -1 ? name.Length - start : end - start);
                start = end;

                switch (level)
                {
                    case 0:
                        if (string.Equals(part, "zg", StringComparison.OrdinalIgnoreCase))
                        {
                            level = 1;
                        }
                        break;

                    case 1:
                        if (string.Equals(part, "npc", StringComparison.OrdinalIgnoreCase))
                        {
                            level = 2;
                        }
                        break;

                    case 2:
                        if (part[0] is 'm' or 'M')
                        {
                            level = 3;
                        }
                        break;

                    case 3:
                        if (string.Equals(part, "a", StringComparison.OrdinalIgnoreCase))
                        {
                            level = 4;
                            placements.Add(i);
                        }
                        break;
                }

                if (start != -1)
                {
                    found = global::System.MemoryExtensions.IndexOfAnyExcept(global::System.MemoryExtensions.AsSpan(name, start), '\\', '/');
                    start = found == -1 ? -1 : start + found;
                }
            }
        }
    }
}

public partial class BaseSupport
{
    public BaseSupport()
    {

        LoadGenericScripts("scripts\\gcs\\genericScripts.ini");
    }

    protected override void Destruct()
    {
        ClearGenericScripts();
        base.Destruct();
    }

    public override void handle_message(int message, object? data)
    {
        ControllerArgs? args = data as ControllerArgs;

        switch (message)
        {
            case (int)CONTROLLER_MSG_LOCATION_ENTER:
            case CONTENT_MSG_MISSION_STARTED:
                RestartRoomScripts(FindPlayer(args!.client));
                break;

            case (int)CONTROLLER_MSG_BASE_ENTER:
            {
                MPlayer? player = FindPlayer(args!.client);
                BaseInfo? @base = FindBaseInfo(args.id);
                uint ship = 0;
                Pub.Player.GetShipID(args.client, ref ship);

                BaseVisit visit = new();
                if (ship != 0)
                {
                    LoadVendorOffers(@base, visit, player);
                }
                AddBaseNews(visit, @base!.@base, player);
                ContentModule.Current.base_visits.TryAdd(args.client, visit);
            }
                break;

            case (int)CONTROLLER_MSG_BASE_EXIT:
            {
                BaseInfo? @base = FindBaseInfo(args!.id);
                if (ContentModule.Current.base_visits.TryGetValue(args.client, out BaseVisit? visit))
                {
                    foreach (uint news in visit.news)
                    {
                        uint handle = news;
                        Pub.GF.NewsBroadcastDestroy(ref handle);
                    }
                    visit.news.Clear();
                    ClearVendorOffers(visit);
                    ContentModule.Current.base_visits.Remove(args.client);
                }
                else
                {
                    GameLog.Warning("Content/BaseSupport/BaseSupport.cpp(196) : WARNING:General:BaseSupport: a player leaves a base he did not enter");
                }

                if (@base != null)
                {
                    if (BasePop.has_characters(args.client))
                    {
                        GameLog.Warning("Content/BaseSupport/BaseSupport.cpp(203) : WARNING:General:BaseSupport: a player leaves a base with his bar characters still there");
                    }
                    @base.unload();
                }
            }
                break;

            case (int)CONTROLLER_MSG_GF_OBJ_SELECTED:
            {
                MPlayer? player = FindPlayer(args!.client);
                if (player == null)
                {
                    break;
                }
                BaseInfo? @base = player.get_base();
                Character? character = default;
                if (@base == null || !@base.find_character(ref character, args.id))
                {
                    break;
                }

                player.meet(@base.@base, character.nickname);
                character.add_talk();
                if (character.offer.type == Offer.RUMOR)
                {
                    player.learn(character.offer.get_rumor_text());

                    RumorHeardMessage heard = new();
                    heard.client = args.client;
                    heard.fixture = character.fixture;
                    SendContentMessage(ALL_OBJECTS, CONTENT_MSG_RUMOR_HEARD, heard);
                    ShareRumor(player, character);
                }
                else
                {
                    RestartRoomScripts(player);
                }
            }
                break;

            case (int)CONTROLLER_MSG_MISSION_RESPONSE:
            {
                MissionResponseMessage? response = (MissionResponseMessage?)data;
                if (!response!.accepted)
                {
                    break;
                }

                uint client = response.client;
                MPlayer? player = FindPlayer(client);
                if (player == null)
                {
                    break;
                }

                if (response.type == RESPONSE_VENDOR)
                {
                    if (!ContentModule.Current.base_visits.TryGetValue(client, out BaseVisit? visit))
                    {
                        break;
                    }
                    List<MissionVendorOffer> offers = visit.offers;
                    foreach (MissionVendorOffer offer in offers)
                    {
                        if (offer.id != response.id)
                        {
                            continue;
                        }

                        FmtStr text = new();
                        bool accepted = false;
                        if (player.get_group_mission() == 0)
                        {
                            int reason = 0;
                            accepted = offer.info.mission!.accept(text, ref reason);
                            if (accepted)
                            {
                                uint controller = Pub.Controller.Create("content.dll", offer.info.name,
                                    offer.info.parms, (Pub.Controller.PRIORITY)1);

                                ID_String no_npc = new();
                                player.start_mission(controller, 0, in no_npc, false, 0);

                                MissionResponseMessage start = new();
                                start.id = response.id;
                                start.type = response.type;
                                start.accepted = response.accepted;
                                start.client = client;
                                Pub.Controller._SendMessage(controller, (int)CONTROLLER_MSG_MISSION_RESPONSE, start);
                            }
                        }
                        else
                        {
                            text.begin_mad_lib(MISSION_ALREADY_TAKEN_TEXT);
                        }

                        Pub.GF.MissionVendorAcceptance(offer.handle, accepted, text, client);
                        if (accepted)
                        {
                            Pub.GF.MissionVendorOfferDestroy(ref offer.handle);
                            ((RefCounted)offer.info.mission!).Release();
                            offers.Remove(offer);
                        }
                        break;
                    }
                }
                else if (response.type == RESPONSE_CHARACTER)
                {
                    BaseInfo? @base = player.get_base();
                    RoomInfo? room = @base != null ? @base.find_room(player.get_location()) : null;
                    if (room == null)
                    {
                        break;
                    }
                    foreach (Character it in room.characters)
                    {
                        if (it.handle == response.id && it.offer.accept(player, it))
                        {
                            it.set_behavior(unchecked((uint)-1));
                            it.set_offer(new Offer());
                        }
                    }
                }

                RestartRoomScripts(player);
            }
                break;
        }
    }
}

public static partial class Globals
{
    public static void NotifyBribe(MPlayer? player)
    {
        if (ContentModule.Current.base_visits.TryGetValue(player!.get_client(), out BaseVisit? visit))
        {
            ClearVendorOffers(visit);
            LoadVendorOffers(player.get_base(), visit, player);
        }
    }
}

internal static partial class BaseSupport_cpp
{
    internal const uint MISSION_ALREADY_TAKEN_TEXT = 1840;
    internal const int RESPONSE_CHARACTER = 1;
    internal const int RESPONSE_VENDOR = 2;

    internal static void RestartRoomScripts(MPlayer? player)
    {
        if (player == null)
        {
            return;
        }
        BaseInfo? @base = player.get_base();
        if (@base == null)
        {
            return;
        }
        RoomInfo? room = @base.find_room(player.get_location());
        if (room == null)
        {
            return;
        }

        foreach (Character it in room.characters)
        {
            StartCharacterScript(it);
        }
    }

    internal static void ShareRumor(MPlayer? player, Character? character)
    {
        RoomInfo? room = player!.get_base()!.find_room(player.get_location());
        if (room == null)
        {
            return;
        }

        uint text = character.offer.get_rumor_text();
        foreach (Character it in room.characters)
        {
            if (it.offer.type == Offer.RUMOR && it.offer.get_rumor_text() == text)
            {
                if (it != character)
                {
                    it.set_offer(new Offer());
                }
                StartCharacterScript(it);
            }
        }
    }
}
