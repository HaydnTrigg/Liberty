
namespace Liberty.Game.Common;

public partial class CNonPhysAttachment : CAttachmentObj
{
    protected override void Destruct()
    {
        base.Destruct();
    }

    public int instance;
    public uint part;
    public bool listed;
    public bool shield;
}
