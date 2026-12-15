using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Bases;

public class DockObjectFinder : StarSystems.SystemObjectEnumerator
{
    public DockObjectFinder(BaseId @base, ref Vector position)
    {
        this.Base = @base;
        DockObject = ObjectId.None;
        this.Position = position;
    }

    public override bool Invoke(StarSystems.SystemObject gameObject)
    {
        if (gameObject.DockWith != Base)
        {
            return true;
        }
        DockObject = ObjectId.FromNickname(gameObject.Nickname);
        Position = gameObject.Position;
        return false;
    }

    public BaseId Base;
    public ObjectId DockObject;
    public Vector Position;
}
