
namespace Liberty.Game.Content;
using static Liberty.Game.Content.BasePop_cpp;

public partial class BasePop
{
    public BasePop(uint id)
    {
        this.id = id;
        Pub.Controller.SetHeartbeatInterval(this.id, -1.0f);

        if (instance != null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Content/BasePop.cpp", 162,
                "BasePop: a second bar population");
        }
        instance = this;
    }

    public override void handle_message(int message, object? data)
    {
        ControllerArgs? args = data as ControllerArgs;

        switch (message)
        {
            case (int)CONTROLLER_MSG_LOCATION_EXIT:
            {
                StdMap<uint, StdVector<StdList<Character>.Iterator>>.Iterator it = characters.find(args.client);
                if (it != characters.end())
                {
                    MPlayer? player = FindPlayer(args.client);
                    BaseInfo? @base = player.get_base();
                    foreach (StdList<Character>.Iterator character in it.Value.second)
                    {
                        character.Value.set_behavior(unchecked((uint)-1));
                        Offer offer = new Offer();
                        character.Value.set_offer(offer);
                        offer.Delete();
                        @base.release_character(-1, character, null);
                    }
                    characters.erase(it);
                }
            }
            break;

            case (int)CONTROLLER_MSG_LOCATION_ENTER:
            {
                MPlayer? player = FindPlayer(args.client);
                if (player == null)
                {
                    break;
                }
                BaseInfo? @base = player.get_base();
                if (@base == null)
                {
                    break;
                }

                StdVector<int> placements = new();
                GetNpcPlacements(args.id, placements);
                FreePlacements(placements, @base, player, args.id);

                StdVector<StdList<Character>.Iterator> list = new();
                Populate(placements, player, @base, args.id, list);
                if (!list.empty())
                {
                    characters.insert(new StdPair<uint, StdVector<StdList<Character>.Iterator>>(args.client, list));
                }
            }
            break;
        }
    }

    public static bool has_characters(uint client)
    {
        return instance != null && instance.characters.find(client) != instance.characters.end();
    }
}

internal static partial class BasePop_cpp
{
    internal static StdList<Character>.Iterator CreateCharacter(MPlayer? player, BaseInfo? @base, uint location, int placement, NpcRecord npc)
    {
        CharacterInfo info = new();
        info.individual_name = npc.individual_name;
        info.affiliation = npc.affiliation;
        info.client = player.get_client();
        info.location = location;
        info.placement = placement;
        info.costume = npc.costume;
        info.voice = npc.voice;
        info.nickname = npc.nickname;
        info.fixture = npc.nickname.get_string();

        StdList<Character>.Iterator character = @base.add_character(info);

        Offer offer = new();
        npc.make_offer(offer, player);
        character.Value.set_offer(offer);
        StartCharacterScript(character);
        offer.Delete();
        return character;
    }

    internal static void Populate(StdVector<int> placements, MPlayer? player, BaseInfo? @base, uint location, StdVector<StdList<Character>.Iterator> characters)
    {
        int count = 0;
        RoomInfo? room = @base.find_room(location);
        if (room != null)
        {
            count = room.count_characters(player.get_client());
        }

        int needed = @base.get_room_density(location) - count;
        if (needed <= 0 || placements.empty())
        {
            return;
        }

        characters.reserve(needed);

        weighted_vector<BaseFaction> factions = new();
        foreach (StdPair<BaseFaction, float> pair in @base.factions)
        {
            factions.push_back(new StdPair<BaseFaction, float>(pair.first.Clone(), pair.second));
        }
        for (StdVector<StdPair<BaseFaction, float>>.Iterator faction = factions.begin(); faction != factions.end();)
        {
            if (faction.Value.second <= 0.0f || faction.Value.first.npcs.empty())
            {
                faction = factions.erase(faction);
                continue;
            }

            VectorSet<uint> npcs = faction.Value.first.npcs;
            for (VectorSet<uint>.Iterator npc = npcs.begin(); npc != npcs.end();)
            {
                StdMap<uint, NpcRecord>.Iterator record = @base.npcs.find(npc.Value);
                if (record != @base.npcs.end() && (record.Value.second.rooms.empty() ||
                    Std.find(record.Value.second.rooms.begin(), record.Value.second.rooms.end(), location) != record.Value.second.rooms.end()))
                {
                    ++npc;
                }
                else
                {
                    npc = npcs.erase(npc);
                }
            }

            if (npcs.empty())
            {
                faction = factions.erase(faction);
            }
            else
            {
                ++faction;
            }
        }

        while (!factions.empty() && needed > 0 && !placements.empty())
        {
            StdVector<StdPair<BaseFaction, float>>.Iterator faction = factions.Pick();
            VectorSet<uint>.Iterator npc = RandomElement(ref faction.Value.first.npcs);
            StdMap<uint, NpcRecord>.Iterator record = @base.npcs.find(npc.Value);
            StdVector<int>.Iterator placement = RandomElement(ref placements);

            characters.push_back(CreateCharacter(player, @base, location, placement.Value, record.Value.second));
            placements.erase(placement);
            needed--;

            faction.Value.first.npcs.erase(npc);
            if (faction.Value.first.npcs.empty())
            {
                factions.erase(faction);
            }
        }

        UnloadPendingSystems();
    }

    internal static void FreePlacements(StdVector<int> placements, BaseInfo? @base, MPlayer? player, uint location)
    {
        RoomInfo? room = @base.find_room(location);
        if (room == null)
        {
            return;
        }

        for (StdVector<int>.Iterator it = placements.begin(); it != placements.end();)
        {
            if (room.has_character(player.get_client(), it.Value) || room.has_user(player.get_client(), (uint)it.Value))
            {
                it = placements.erase(it);
            }
            else
            {
                ++it;
            }
        }
    }
}
