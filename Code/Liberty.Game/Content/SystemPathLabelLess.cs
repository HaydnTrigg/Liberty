namespace Liberty.Game.Content;

public struct SystemPathLabelLess
{
    public readonly bool Invoke(SystemPathLabel first, SystemPathLabel second)
    {
        return first.Label.Id < second.Label.Id;
    }
}
