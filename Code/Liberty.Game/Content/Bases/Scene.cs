using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Content.Bases;

public class Scene
{
    public BaseInfo? Base;
    public int Id;
    public uint Client;
    public uint Location;
    public List<int> Users = new();
    public List<Character> Characters = new();

    public void End(List<SceneActor>? keptActors)
    {
        if (Characters.Count != 0)
        {
            Character? speaker = Characters[0];
            bool kept = false;
            if (keptActors != null)
            {
                foreach (SceneActor actor in keptActors)
                {
                    if (speaker.Fixture == actor.Fixture)
                    {
                        kept = true;
                        break;
                    }
                }
            }

            if (!kept)
            {
                speaker.SetBehavior(Character.NoBehavior);
            }
        }

        foreach (Character? character in Characters)
        {
            Base!.ReleaseCharacter(character, keptActors);
        }
        Characters.Clear();

        RoomInfo? room = Base!.FindRoom(Location);
        foreach (int spot in Users)
        {
            room!.RemoveUser(Client, (uint)spot);
        }
        Users.Clear();
    }

    internal static readonly ImmutableArray<SceneLine> s_sceneLines =
    [
        new() { Id = 1, Type = 0 },
        new() { Id = 0, Type = 0 },
        new() { Id = 2, Type = 0 },
        new() { Id = 3, Type = 0 },
        new() { Id = 4, Type = 1 },
        new() { Id = 5, Type = 2 },
        new() { Id = 6, Type = 3 },
    ];
}
