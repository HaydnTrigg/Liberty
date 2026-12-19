namespace Liberty.Game.Common;

public class RoomButtonInfo
{
    public string? Name;
    public string? RoomSwitch;
    public string? VirtualRoom;
    public string? SetVirtualRoom;

    public HotspotBehavior Behavior;

    public uint StateRead;

    public string?[] StateTransitions = new string?[4];

    public RoomButtonInfo()
    {
        Clear();
    }

    protected virtual void Destruct()
    {
        Destroy();
    }

    public void Delete() => Destruct();

    public void Clear()
    {
        Name = null;
        Behavior = HotspotBehavior.None;
        RoomSwitch = null;
        VirtualRoom = null;
        SetVirtualRoom = null;
        StateRead = 0;
        for (int transitionIndex = 0; transitionIndex < StateTransitions.Length; transitionIndex++)
        {
            StateTransitions[transitionIndex] = null;
        }
    }

    public void Destroy()
    {
        Name = null;
        RoomSwitch = null;
        VirtualRoom = null;
        SetVirtualRoom = null;
        for (int transitionIndex = 0; transitionIndex < StateTransitions.Length; transitionIndex++)
        {
            ref string? transition = ref StateTransitions[transitionIndex];
            transition = null;
        }
        Clear();
    }
}
