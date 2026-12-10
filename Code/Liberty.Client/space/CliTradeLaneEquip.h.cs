
namespace Liberty.Client;

public partial class CliTradeLaneEquip : ClientEquip
{
    public partial class RingAnimation : AnimDB.VChannel
    {
        public override int GetInstance()
        {
            return instance;
        }

        public int instance;
        public CliTradeLaneEquip? equip;
    }

    public CliTradeLaneEquip.RingAnimation left = new();
    public CliTradeLaneEquip.RingAnimation right = new();
    public float angle;
    public float speed;
    public int disabled;
}
