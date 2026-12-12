namespace Liberty.Game.Content.RandomMissions;

public class VignetteFinalStage : VignetteStage
{
    public override bool Decided()
    {
        return false;
    }

    public override bool Select(VignetteNode node, bool takesFirstChild)
    {
        return false;
    }
}
