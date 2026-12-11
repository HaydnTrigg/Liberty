
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;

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
        users.Add(entry);
    }

    public void remove_user(uint client, uint user)
    {
        for (int index = 0; index < users.Count; index++)
        {
            RoomUser entry = users[index];
            if (entry.client == client && entry.user == user)
            {
                if (--entry.count == 0)
                {
                    users.RemoveAt(index);
                }
                return;
            }
        }
    }

    public bool find_character(string fixture, uint client, ref Character? character)
    {
        foreach (Character it in characters)
        {
            if (string.Equals(fixture, it.fixture, StringComparison.OrdinalIgnoreCase) && it.client == client)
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
    public Character? add_character(CharacterInfo info)
    {
        Character character = new();
        character.create(info);
        Character? result = place_character(character, info.location);
        character.Delete();
        return result;
    }

    public void release_character(Character? character, List<SceneActor>? keep)
    {
        if (--character.refs != 0)
        {
            return;
        }

        if (keep != null)
        {
            foreach (SceneActor actor in keep)
            {
                if (actor.fixture == character.fixture)
                {
                    return;
                }
            }
        }

        RoomInfo room = rooms[character.location];
        if (character.offer.type != Offer.NONE)
        {
            character.set_behavior(unchecked((uint)-1));
        }

        uint handle = character.handle;
        Pub.GF.CharacterDestroy(ref handle);
        character.Delete();
        room.characters.Remove(character);
    }

    public bool find_character(ref Character? character, uint handle)
    {
        foreach (RoomInfo room in rooms.Values)
        {
            List<Character> characters = room.characters;
            foreach (Character it in characters)
            {
                if (it.handle == handle)
                {
                    character = it;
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
            foreach (Fixture fixture in mroom.fixtures)
            {

                RoomInfo? room = find_room(mroom.room);
                if (room != null)
                {
                    if (room.has_user(client, (uint)fixture.placement))
                    {
                        continue;
                    }

                    Character? character = default;
                    if (room.find_character(fixture.type, client, ref character))
                    {
                        character.refs++;
                        room.client_characters.Add(character);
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

                Character? character2 = add_character(info);
                find_room(mroom.room)!.client_characters.Add(character2);

                Offer offer = new();
                fixture.npc.make_offer(offer, FindPlayer(client));
                character2.set_offer(offer);
                StartCharacterScript(character2);
                offer.Delete();
            }
        }
    }

    public void remove_client(uint client)
    {
        foreach (RoomInfo room in rooms.Values)
        {
            List<Character> characters = room.client_characters;
            for (int index = 0; index < characters.Count;)
            {
                Character character = characters[index];
                if (character.client == client)
                {
                    release_character(character, null);
                    characters.RemoveAt(index);
                }
                else
                {
                    ++index;
                }
            }
        }
    }
}
