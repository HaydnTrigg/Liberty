
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Characters_cpp;

public partial class CharacterInfo
{
    public CharacterInfo()
    {
        client = 0;
        placement = -1;
    }
}

public partial class Character
{
    protected virtual void Destruct()
    {
        --count;
        offer.Delete();
    }

    public void Delete() => Destruct();

    public void set_behavior(uint new_behavior)
    {
        if (behavior != unchecked((uint)-1))
        {
            Pub.GF.CharacterBehaviorDestroy(ref behavior);
        }
        Pub.GF.CharacterSetBehavior(handle, new_behavior);
        behavior = new_behavior;
    }

    public void create(CharacterInfo info)
    {
        CharacterDescription description = new();
        description.location = info.location;
        description.costume = info.costume;
        Pub.GF.GetCostumeSkeletonGender(in info.costume, ref gender);
        description.individualName = info.individual_name;
        description.affiliation = info.affiliation;
        if (info.posture.Length == 0)
        {
            uint posture = 0;
            Pub.GF.GetCharacterPlacementPosture(info.location, info.placement, ref posture);
            description.posture = GetPosture(gender, posture);
        }
        else
        {
            description.posture = info.posture;
        }
        description.behavior = -1;
        description.placementName = info.placement != -1 ? Pub.GF.GetCharacterPlacementName(info.location, info.placement) : null;
        description.voice = info.voice;
        description.client = info.client;

        handle = Pub.GF.CharacterCreate(description);
        client = info.client;
        affiliation = (int)info.affiliation;
        location = info.location;
        placement = info.placement;
        fixture = info.fixture;
        nickname = info.nickname;
        voice = info.voice;
    }

    public void add_talk()
    {
        talk_count++;
    }

    public void set_offer(Offer new_offer)
    {
        offer.CopyFrom(new_offer);
    }
}

public partial class RoomInfo
{
    public bool has_user(uint client, uint user)
    {
        foreach (RoomUser entry in users)
        {
            if (entry.client == client && entry.user == user)
            {
                return true;
            }
        }
        return false;
    }

    public bool has_character(uint client, int placement)
    {
        foreach (Character character in characters)
        {
            if (character.client == client && character.placement == placement)
            {
                return true;
            }
        }
        return false;
    }

    public void add_user(uint client, uint user)
    {
        foreach (RoomUser entry2 in users)
        {
            if (entry2.client == client && entry2.user == user)
            {
                entry2.count++;
                return;
            }
        }

        RoomUser entry = new();
        entry.client = client;
        entry.user = user;
        entry.count = 1;
        users.push_back(entry);
    }

    public void remove_user(uint client, uint user)
    {
        for (StdList<RoomUser>.Iterator it = users.begin(); it != users.end(); ++it)
        {
            if (it.Value.client == client && it.Value.user == user)
            {
                if (--it.Value.count == 0)
                {
                    users.erase(it);
                }
                return;
            }
        }
    }

    public bool find_character(string fixture, uint client, ref StdList<Character>.Iterator character)
    {
        for (StdList<Character>.Iterator it = characters.begin(); it != characters.end(); ++it)
        {
            if (CRuntime.StrICmp(fixture, it.Value.fixture) == 0 && it.Value.client == client)
            {
                character = it;
                return true;
            }
        }
        return false;
    }

    public int count_characters(uint client)
    {
        int result = 0;
        foreach (Character character in characters)
        {
            if (character.client == client)
            {
                result++;
            }
        }
        return result;
    }
}

public partial class BaseInfo
{
    public StdList<Character>.Iterator add_character(CharacterInfo info)
    {
        Character character = new();
        character.create(info);
        StdList<Character>.Iterator result = place_character(character, info.location);
        character.Delete();
        return result;
    }

    public void release_character(int arg0, StdList<Character>.Iterator character, StdVector<SceneActor>? keep)
    {
        if (--character.Value.refs != 0)
        {
            return;
        }

        if (keep != null)
        {
            foreach (SceneActor actor in keep)
            {
                if (actor.fixture == character.Value.fixture)
                {
                    return;
                }
            }
        }

        StdMap<uint, RoomInfo>.Iterator room = find_room_entry(character.Value.location);
        if (character.Value.offer.type != Offer.NONE)
        {
            character.Value.set_behavior(unchecked((uint)-1));
        }

        uint handle = character.Value.handle;
        Pub.GF.CharacterDestroy(ref handle);
        character.Value.Delete();
        room.Value.second.characters.erase(character);
    }

    public bool find_character(ref StdList<Character>.Iterator character, ref RoomInfo? room, uint handle)
    {
        foreach (ref StdPair<uint, RoomInfo> entry in rooms)
        {
            StdList<Character> characters = entry.second.characters;
            for (StdList<Character>.Iterator it = characters.begin(); it != characters.end(); ++it)
            {
                if (it.Value.handle == handle)
                {
                    character = it;
                    room = entry.second;
                    return true;
                }
            }
        }
        return false;
    }

    public void add_client(uint client)
    {
        foreach (MRoom mroom in mrooms)
        {
            for (StdList<RefCounted?>.Iterator it = mroom.fixtures.begin(); it != mroom.fixtures.end(); ++it)
            {
                Fixture fixture = (Fixture)it.Value!;

                RoomInfo? room = find_room(mroom.room);
                if (room != null)
                {
                    if (room.has_user(client, (uint)fixture.placement))
                    {
                        continue;
                    }

                    StdList<Character>.Iterator character = default;
                    if (room.find_character(fixture.type, client, ref character))
                    {
                        character.Value.refs++;
                        room.client_characters.push_back(character);
                        continue;
                    }
                }

                CharacterInfo info = new();
                info.individual_name = fixture.npc!.individual_name;
                info.affiliation = fixture.npc.affiliation;
                info.client = client;
                info.location = mroom.room;
                info.placement = fixture.placement;
                info.fixture = fixture.type;
                info.posture = fixture.name;
                info.costume = fixture.npc.costume;
                info.nickname = fixture.npc.nickname;
                info.voice = fixture.npc.voice;

                StdList<Character>.Iterator character2 = add_character(info);
                find_room(mroom.room)!.client_characters.push_back(character2);

                Offer offer = new();
                fixture.npc.make_offer(offer, FindPlayer(client));
                character2.Value.set_offer(offer);
                StartCharacterScript(character2);
                offer.Delete();
            }
        }
    }

    public void remove_client(uint client)
    {
        foreach (ref StdPair<uint, RoomInfo> entry in rooms)
        {
            StdList<StdList<Character>.Iterator> characters = entry.second.client_characters;
            for (StdList<StdList<Character>.Iterator>.Iterator it = characters.begin(); it != characters.end();)
            {
                if (it.Value.Value.client == client)
                {
                    release_character(-1, it.Value, null);
                    it = characters.erase(it);
                }
                else
                {
                    ++it;
                }
            }
        }
    }
}

internal static partial class Characters_cpp
{
}
