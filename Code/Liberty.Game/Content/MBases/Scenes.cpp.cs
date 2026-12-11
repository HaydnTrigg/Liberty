
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.Collections.Immutable;
using static Liberty.Game.Content.Scenes_cpp;

public partial class BaseInfo
{
    public int start_scene(SceneInfo info, uint client, uint user)
    {
        int id = ContentModule.Current.next_scene_id++;

        Scene scene = new();
        scene.@base = this;
        scene.id = id;
        scene.client = client;
        scene.location = info.location;

        CharacterBehaviorDescription behavior = new();
        behavior.location = info.location;
        behavior.rtc = info.rtc;
        behavior.autoplay = info.autoplay;
        behavior.skippable = false;
        behavior.bindCharacter = false;
        behavior.placeEntities = true;
        foreach (SceneLine line in SCENE_LINES)
        {
            AddScriptString(behavior, info.get_string(line.id), line.type);
        }
        behavior.numCharacters = 0;
        behavior.relocateLocation = (int)info.relocate_location;
        behavior.startRoom = info.start_room;
        behavior.text1.begin_mad_lib(info.text);
        behavior.offerType = info.get_string(3) != null ? 3 : 5;
        behavior.user = user;
        behavior.client = client;
        behavior.responseType = 0;

        RoomInfo room = room_at(info.location);
        scene.users.EnsureCapacity(info.users.Count);
        foreach (int spot in info.users)
        {
            room.add_user(client, (uint)spot);
            scene.users.Add(spot);
        }

        for (int i = info.actors.Count - 1; i >= 0; i--)
        {
            SceneActor actor = info.actors[i];
            Character? character = default;

            bool found = actor.fixture.Length != 0 && room.find_character(actor.fixture, client, ref character);
            if (!found)
            {
                CharacterInfo character_info = new();
                character_info.client = client;
                character_info.individual_name = actor.npc!.individual_name;
                character_info.affiliation = actor.npc.affiliation;
                character_info.costume = actor.npc.costume;
                character_info.voice = actor.npc.voice;
                character_info.location = info.location;
                character_info.placement = actor.placement;
                character_info.fixture = actor.fixture;
                character_info.posture = actor.name;

                Character new_character = new();
                new_character.create(character_info);
                behavior.fixtures[i] = actor.fixture;
                behavior.characters[i] = new_character.handle;
                character = place_character(new_character, info.location);
                new_character.Delete();
            }
            else
            {
                character.refs++;
                behavior.fixtures[i] = character.fixture;
                behavior.characters[i] = character.handle;
            }

            behavior.numCharacters++;
            if (i == 0)
            {
                uint behavior_id = Pub.GF.CharacterBehaviorCreate(behavior);
                character.set_offer(new Offer());
                character.set_behavior(behavior_id);
            }
            else if (character.offer.type == Offer.NONE)
            {
                character.set_behavior(unchecked((uint)-1));
            }

            scene.characters.Insert(0, character);
        }

        running_scenes.Add(scene);
        return id;
    }

    public void end_scene(int id, List<SceneActor>? keep)
    {
        foreach (Scene scene in running_scenes)
        {
            if (scene.id == id)
            {
                scene.end(keep);
                running_scenes.Remove(scene);
                break;
            }
        }
    }
}

public partial class Scene
{
    public void end(List<SceneActor>? keep)
    {
        if (characters.Count != 0)
        {
            Character? speaker = characters[0];
            bool kept = false;
            if (keep != null)
            {
                foreach (SceneActor actor in keep)
                {
                    if (speaker.fixture == actor.fixture)
                    {
                        kept = true;
                        break;
                    }
                }
            }

            if (!kept)
            {
                speaker.set_behavior(unchecked((uint)-1));
            }
        }

        foreach (Character? character in characters)
        {
            @base!.release_character(character, keep);
        }
        characters.Clear();

        RoomInfo? room = @base!.find_room(location);
        foreach (int spot in users)
        {
            room!.remove_user(client, (uint)spot);
        }
        users.Clear();
    }
}

internal static partial class Scenes_cpp
{
    public sealed partial class SceneLine
    {
        public int id { get; init; }
        public int type { get; init; }
    }

    internal static readonly ImmutableArray<SceneLine> SCENE_LINES =
    [
        new() { id = 1, type = 0 },
        new() { id = 0, type = 0 },
        new() { id = 2, type = 0 },
        new() { id = 3, type = 0 },
        new() { id = 4, type = 1 },
        new() { id = 5, type = 2 },
        new() { id = 6, type = 3 },
    ];
}
