namespace Liberty.Game.Common;

public class CollisionGroupTraverser
{
    public CollisionGroupTraverser()
    {
        RestartPending = true;
    }

    public void Restart()
    {
        RestartPending = true;
    }

    public bool RestartPending;
    public ushort Current;
}
