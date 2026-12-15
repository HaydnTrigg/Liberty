using System;
namespace Liberty.Game.Content;

public class SceneActor
{
    public SceneActor()
    {
        Npc = null;
        Placement = -1;
    }

    public string Fixture { get; set => field = NameLimits.Cut(value, NameLimits.ShortName); } = "";
    public NpcCharacter? Npc;

    public int Placement;
    public string Posture = "";
}
