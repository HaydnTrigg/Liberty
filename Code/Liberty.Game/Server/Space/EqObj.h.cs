
namespace Liberty.Game.Server;

public abstract partial class EqObj : GameObject
{
    public partial class Docking
    {
        public int dock;
        public uint @object;
    }

    public CEqObj? ceqobj()
    {
        return CObjectCast<CEqObj>(CBase_state.cobj);
    }

    public uint get_owner_player()
    {
        return csimple().GetOwnerPlayer();
    }

    public global::System.Collections.Generic.LinkedList<EqObj.Docking> dockings = new();
    public float decayTimer;
    public global::System.Collections.Generic.List<ServerEquip> equipment = new();
    public global::System.Collections.Generic.List<ServerFuse> fuses = new();
    public bool dying;
}
