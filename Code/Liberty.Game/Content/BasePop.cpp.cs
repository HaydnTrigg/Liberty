
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.BasePop_cpp;

public partial class BasePop
{
    public BasePop(uint id)
    {
        this.id = id;
        Pub.Controller.SetHeartbeatInterval(this.id, -1.0f);

        if (ContentModule.Current.base_pop != null)
        {
            GameLog.Warning("Content/BasePop.cpp(162) : WARNING:General:BasePop: a second bar population");
        }
        ContentModule.Current.base_pop = this;
    }

    public override void handle_message(int message, object? data)
    {
        ControllerArgs? args = data as ControllerArgs;

        switch (message)
        {
            case (int)CONTROLLER_MSG_LOCATION_EXIT:
            {
                if (characters.TryGetValue(args.client, out List<Character>? released))
                {
                    MPlayer? player = FindPlayer(args.client);
                    BaseInfo? @base = player.get_base();
                    foreach (Character? character in released)
                    {
                        character.set_behavior(unchecked((uint)-1));
                        Offer offer = new Offer();
                        character.set_offer(offer);
                        offer.Delete();
                        @base.release_character(character, null);
                    }
                    characters.Remove(args.client);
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

                List<int> placements = new();
                GetNpcPlacements(args.id, placements);
                FreePlacements(placements, @base, player, args.id);

                List<Character> list = new();
                Populate(placements, player, @base, args.id, list);
                if (list.Count != 0)
                {
                    characters.TryAdd(args.client, list);
                }
            }
            break;
        }
    }

    public static bool has_characters(uint client)
    {
        return ContentModule.Current.base_pop?.characters.ContainsKey(client) == true;
    }
}

internal static partial class BasePop_cpp
{
    internal static Character? CreateCharacter(MPlayer? player, BaseInfo? @base, uint location, int placement, NpcRecord npc)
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

        Character? character = @base.add_character(info);

        Offer offer = new();
        npc.make_offer(offer, player);
        character.set_offer(offer);
        StartCharacterScript(character);
        offer.Delete();
        return character;
    }

    internal static void Populate(List<int> placements, MPlayer? player, BaseInfo? @base, uint location, List<Character> characters)
    {
        int count = 0;
        RoomInfo? room = @base.find_room(location);
        if (room != null)
        {
            count = room.count_characters(player.get_client());
        }

        int needed = @base.get_room_density(location) - count;
        if (needed <= 0 || placements.Count == 0)
        {
            return;
        }

        characters.EnsureCapacity(needed);

        weighted_vector<BaseFaction> factions = [];
        foreach ((BaseFaction faction, float weight) in @base.factions)
        {
            factions.Add((faction.Clone(), weight));
        }
        for (int index = 0; index < factions.Count;)
        {
            if (factions[index].weight <= 0.0f || factions[index].value.npcs.Count == 0)
            {
                factions.RemoveAt(index);
                continue;
            }

            VectorSet<uint> npcs = factions[index].value.npcs;
            npcs.RemoveAll(npc =>
            {
                return !(@base.npcs.TryGetValue(npc, out NpcRecord? record) && (record.rooms.Count == 0 ||
                    record.rooms.Contains(location)));
            });

            if (npcs.Count == 0)
            {
                factions.RemoveAt(index);
            }
            else
            {
                ++index;
            }
        }

        while (factions.Count != 0 && needed > 0 && placements.Count != 0)
        {
            int picked = factions.Pick();
            BaseFaction faction = factions[picked].value;
            int npc = RandomIndexUpTo(faction.npcs.Count - 1);
            NpcRecord record = @base.npcs[faction.npcs[npc]];
            int placement = RandomElementIndex(placements);

            characters.Add(CreateCharacter(player, @base, location, placements[placement], record));
            placements.RemoveAt(placement);
            needed--;

            faction.npcs.RemoveAt(npc);
            if (faction.npcs.Count == 0)
            {
                factions.RemoveAt(picked);
            }
        }

        UnloadPendingSystems();
    }

    internal static void FreePlacements(List<int> placements, BaseInfo? @base, MPlayer? player, uint location)
    {
        RoomInfo? room = @base.find_room(location);
        if (room == null)
        {
            return;
        }

        placements.RemoveAll(placement =>
            room.has_character(player.get_client(), placement) || room.has_user(player.get_client(), (uint)placement));
    }
}
