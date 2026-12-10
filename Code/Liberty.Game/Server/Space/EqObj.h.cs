
namespace Liberty.Game.Server;

public abstract partial class EqObj : GameObject
{
    public partial class Docking : IClone<Docking>
    {
        public int dock;
        public uint @object;

        public Docking Clone()
        {
            Docking copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Docking other)
        {
            dock = other.dock;
            @object = other.@object;
        }
    }

    public CEqObj? ceqobj()
    {
        return CObjectCast<CEqObj>(CBase_state.cobj);
    }

    public uint get_owner_player()
    {
        return csimple().GetOwnerPlayer();
    }

    public StdList<EqObj.Docking> dockings = new(() => new EqObj.Docking());
    public float decayTimer;
    public StdList<ServerEquip?> equipment = new();
    public StdList<ServerFuse> fuses = new();
    public bool dying;
}
