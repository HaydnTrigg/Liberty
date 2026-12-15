using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Content.Bases;

public class Scene
{
    public required BaseInfo Base;
    public int Id;
    public ClientId Client;
    public RoomId Location;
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
            Base.ReleaseCharacter(character, keptActors);
        }
        Characters.Clear();

        RoomInfo room = Base.RequireRoom(Location);
        foreach (int spot in Users)
        {
            room.RemoveUser(Client, (uint)spot);
        }
        Users.Clear();
    }

    internal static readonly ImmutableArray<SceneLine> s_sceneLines =
    [
        new() { Id = SceneStringId.Walkup, Type = SequenceScriptType.Next },
        new() { Id = SceneStringId.Greet, Type = SequenceScriptType.Next },
        new() { Id = SceneStringId.Action, Type = SequenceScriptType.Next },
        new() { Id = SceneStringId.Offer, Type = SequenceScriptType.Next },
        new() { Id = SceneStringId.Decision, Type = SequenceScriptType.Offer },
        new() { Id = SceneStringId.Accept, Type = SequenceScriptType.Accepted },
        new() { Id = SceneStringId.Decline, Type = SequenceScriptType.Declined },
    ];
}
