
namespace Liberty.Game.Common;

public partial class CArchGrpTraverser
{
    public CArchGrpTraverser()
    {
        restart = true;
    }

    public void Restart()
    {
        restart = true;
    }

    public bool restart;
    public StdMap<ushort, CArchGroup?>.Iterator current = new();
}
