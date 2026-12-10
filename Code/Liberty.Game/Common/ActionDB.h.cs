
namespace Liberty.Game.Common;

public partial class ActionDB
{
    public ActionDB()
    {
        head = null;
        tail = null;
    }

    public IAction? head;
    public IAction? tail;
}
