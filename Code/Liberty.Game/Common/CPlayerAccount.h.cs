
namespace Liberty.Game.Common;

public partial class CPlayerAccount
{
    protected static uint g_dwAccountIndex;
    public MD5Hash? accountName;
    public MD5Hash? accountNameSig;
}
