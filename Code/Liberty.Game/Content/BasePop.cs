using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content;

public class BasePop : ContentObject
{
    public const string Name = "BasePop";

    public uint Id;
    public Dictionary<uint, List<Character>> Characters = new();

    public BasePop(uint id)
    {
        this.Id = id;
        Controllers.SetHeartbeatInterval(this.Id, -1.0f);

        if (ContentModule.Current._basePop != null)
        {
            GameLog.Warning("BasePop: a second bar population");
        }
        ContentModule.Current._basePop = this;
    }

    public override void HandleMessage(int message, object? data)
    {
        ControllerArguments? arguments = data as ControllerArguments;

        switch (message)
        {
            case (int)ControllerMessage.LocationExit:
            {
                if (Characters.TryGetValue(arguments.Client, out List<Character>? released))
                {
                    ContentPlayer? player = ContentPlayer.Find(arguments.Client);
                    BaseInfo? @base = player.GetBase();
                    foreach (Character? character in released)
                    {
                        character.SetBehavior(unchecked((uint)-1));

                        Offer offer = new Offer();
                        character.SetOffer(offer);
                        offer.Delete();
                        @base.ReleaseCharacter(character, null);
                    }
                    Characters.Remove(arguments.Client);
                }
            }
            break;

            case (int)ControllerMessage.LocationEnter:
            {
                ContentPlayer? player = ContentPlayer.Find(arguments.Client);
                if (player == null)
                {
                    break;
                }
                BaseInfo? @base = player.GetBase();
                if (@base == null)
                {
                    break;
                }

                List<int> placements = new();
                BaseSupport.GetNpcPlacements(arguments.Id, placements);
                FreePlacements(placements, @base, player, arguments.Id);

                List<Character> characters = new();
                Populate(placements, player, @base, arguments.Id, characters);
                if (characters.Count != 0)
                {
                    Characters.TryAdd(arguments.Client, characters);
                }
            }
            break;
        }
    }

    public static bool HasCharacters(uint client)
    {
        return ContentModule.Current._basePop?.Characters.ContainsKey(client) == true;
    }

    private static Character? CreateCharacter(ContentPlayer? player, BaseInfo? @base, uint location, int placement, NpcRecord npc)
    {
        CharacterInfo info = new();
        info.IndividualName = npc.IndividualName;
        info.Affiliation = npc.Affiliation;
        info.Client = player.GetClient();
        info.Location = location;
        info.Placement = placement;
        info.Costume = npc.Costume;
        info.Voice = npc.Voice;
        info.Nickname = npc.Nickname;
        info.Fixture = npc.Nickname.GetString();

        Character? character = @base.AddCharacter(info);

        Offer offer = new();
        npc.MakeOffer(offer, player);
        character.SetOffer(offer);
        CharacterScripts.StartCharacterScript(character);

        offer.Delete();
        return character;
    }

    private static void Populate(List<int> placements, ContentPlayer? player, BaseInfo? @base, uint location, List<Character> characters)
    {
        int count = 0;
        RoomInfo? room = @base.FindRoom(location);
        if (room != null)
        {
            count = room.CountCharacters(player.GetClient());
        }

        int needed = @base.GetRoomDensity(location) - count;
        if (needed <= 0 || placements.Count == 0)
        {
            return;
        }

        characters.EnsureCapacity(needed);

        WeightedVector<BaseFaction> factions = [];
        foreach ((BaseFaction faction, float weight) in @base.Factions)
        {
            factions.Add((faction.Clone(), weight));
        }
        for (int index = 0; index < factions.Count;)
        {
            if (factions[index].weight <= 0.0f || factions[index].value.Npcs.Count == 0)
            {
                factions.RemoveAt(index);
                continue;
            }

            VectorSet<uint> npcs = factions[index].value.Npcs;
            npcs.RemoveAll(npc =>
            {
                return !(@base.Npcs.TryGetValue(npc, out NpcRecord? record) && (record.Rooms.Count == 0 ||
                    record.Rooms.Contains(location)));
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
            int factionIndex = factions.Pick();
            BaseFaction faction = factions[factionIndex].value;
            int npcIndex = GameRandom.IndexUpTo(faction.Npcs.Count - 1);
            NpcRecord record = @base.Npcs[faction.Npcs[npcIndex]];
            int placementIndex = GameRandom.ElementIndex(placements);

            characters.Add(CreateCharacter(player, @base, location, placements[placementIndex], record));
            placements.RemoveAt(placementIndex);
            needed--;

            faction.Npcs.RemoveAt(npcIndex);
            if (faction.Npcs.Count == 0)
            {
                factions.RemoveAt(factionIndex);
            }
        }

        MissionBoard.UnloadPendingSystems();
    }

    private static void FreePlacements(List<int> placements, BaseInfo? @base, ContentPlayer? player, uint location)
    {
        RoomInfo? room = @base.FindRoom(location);
        if (room == null)
        {
            return;
        }

        placements.RemoveAll(placement =>
            room.HasCharacter(player.GetClient(), placement) || room.HasUser(player.GetClient(), (uint)placement));
    }
}
