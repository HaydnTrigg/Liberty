namespace Liberty.Game.Content.RandomMissions;

public class VignetteCavalryStage : VignetteDestroySolarsStage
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
