
namespace Liberty.Game.Content;
using static Liberty.Game.Content.BaseSupport_cpp;

public static partial class Globals
{
    public static void GetNpcPlacements(uint location, StdVector<int> placements)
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
                        if (CRuntime.StrICmp(part, "zg") == 0)
                        {
                            level = 1;
                        }
                        break;

                    case 1:
                        if (CRuntime.StrICmp(part, "npc") == 0)
                        {
                            level = 2;
                        }
                        break;

                    case 2:
                        if (CRuntime.tolower((int)(byte)part[0]) == 'm')
                        {
                            level = 3;
                        }
                        break;

                    case 3:
                        if (CRuntime.StrICmp(part, "a") == 0)
                        {
                            level = 4;
                            placements.push_back(i);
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
    public BaseSupport(uint id)
    {
        this.id = id;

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
                players.insert(new StdPair<uint, BaseVisit>(args.client, visit));
            }
                break;

            case (int)CONTROLLER_MSG_BASE_EXIT:
            {
                BaseInfo? @base = FindBaseInfo(args!.id);
                StdMap<uint, BaseVisit>.Iterator it = players.find(args.client);
                if (it != players.end())
                {
                    foreach (ref uint news in it.Value.second.news)
                    {
                        Pub.GF.NewsBroadcastDestroy(ref news);
                    }
                    it.Value.second.news.clear();
                    ClearVendorOffers(it.Value.second);
                    players.erase(it);
                }
                else
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s",
                        "Content/BaseSupport/BaseSupport.cpp", 196, "BaseSupport: a player leaves a base he did not enter");
                }

                if (@base != null)
                {
                    if (BasePop.has_characters(args.client))
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s",
                            "Content/BaseSupport/BaseSupport.cpp", 203,
                            "BaseSupport: a player leaves a base with his bar characters still there");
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
                StdList<Character>.Iterator character = default;
                RoomInfo? room = null;
                if (@base == null || !@base.find_character(ref character, ref room, args.id))
                {
                    break;
                }

                player.meet(@base.@base, character.Value.nickname);
                character.Value.add_talk();
                if (character.Value.offer.type == Offer.RUMOR)
                {
                    player.learn(character.Value.offer.get_rumor_text());

                    RumorHeardMessage heard = new();
                    heard.client = args.client;
                    heard.fixture = character.Value.fixture;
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
                    StdMap<uint, BaseVisit>.Iterator visit = players.find(client);
                    if (visit == players.end())
                    {
                        break;
                    }
                    StdList<MissionVendorOffer> offers = visit.Value.second.offers;
                    for (StdList<MissionVendorOffer>.Iterator offer = offers.begin(); offer != offers.end(); ++offer)
                    {
                        if (offer.Value.id != response.id)
                        {
                            continue;
                        }

                        FmtStr text = new();
                        bool accepted = false;
                        if (player.get_group_mission() == 0)
                        {
                            int reason = 0;
                            accepted = offer.Value.info.mission!.accept(offer.Value.info.parms, text, ref reason);
                            if (accepted)
                            {
                                uint controller = Pub.Controller.Create("content.dll", offer.Value.info.name,
                                    offer.Value.info.parms, (Pub.Controller.PRIORITY)1);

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
                            text.end_mad_lib();
                        }

                        Pub.GF.MissionVendorAcceptance(offer.Value.handle, accepted, text, client);
                        if (accepted)
                        {
                            Pub.GF.MissionVendorOfferDestroy(ref offer.Value.handle);
                            ((IRefCounted)offer.Value.info.mission!).Release();
                            offers.erase(offer);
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
                    for (StdList<Character>.Iterator it = room.characters.begin(); it != room.characters.end(); ++it)
                    {
                        if (it.Value.handle == response.id && it.Value.offer.accept(player, it.Value))
                        {
                            it.Value.set_behavior(unchecked((uint)-1));
                            it.Value.set_offer(new Offer());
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
        StdMap<uint, BaseVisit>.Iterator it = BaseSupport.players.find(player!.get_client());
        if (it != BaseSupport.players.end())
        {
            ClearVendorOffers(it.Value.second);
            LoadVendorOffers(player.get_base(), it.Value.second, player);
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

        for (StdList<Character>.Iterator it = room.characters.begin(); it != room.characters.end(); ++it)
        {
            StartCharacterScript(it);
        }
    }

    internal static void ShareRumor(MPlayer? player, StdList<Character>.Iterator character)
    {
        RoomInfo? room = player!.get_base()!.find_room(player.get_location());
        if (room == null)
        {
            return;
        }

        uint text = character.Value.offer.get_rumor_text();
        for (StdList<Character>.Iterator it = room.characters.begin(); it != room.characters.end(); ++it)
        {
            if (it.Value.offer.type == Offer.RUMOR && it.Value.offer.get_rumor_text() == text)
            {
                if (it != character)
                {
                    it.Value.set_offer(new Offer());
                }
                StartCharacterScript(it);
            }
        }
    }
}
