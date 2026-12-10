
namespace Liberty.Game.Common;

public partial class CFLIDMaker
{
    public uint AllocateObjectID()
    {
        return m_nextObjectID++ & 0x3FFFFFFF;
    }

    public static CFLIDMaker? m_pTheMaker;

    protected CFLIDMaker()
    {
        m_pCRC = null;
        m_nextObjectID = 1;
    }

    protected Crc? m_pCRC;
    protected uint m_nextObjectID;
}
