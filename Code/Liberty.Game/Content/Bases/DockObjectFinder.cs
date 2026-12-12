using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Bases;

public class DockObjectFinder : StarSystems.SystemObjectEnumerator
{
    public DockObjectFinder(uint @base, ref Vector position)
    {
        this.Base = @base;
        DockObject = 0;
        this.Position = position;
    }

    public override bool Invoke(StarSystems.SystemObject gameObject)
    {
        if (gameObject.DockWith != Base)
        {
            return true;
        }
        DockObject = GameApi.GetNicknameId(gameObject.Nickname);
        Position = gameObject.Position;
        return false;
    }

    public uint Base;
    public uint DockObject;
    public Vector Position;
}
