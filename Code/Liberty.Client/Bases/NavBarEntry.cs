using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class NavBarEntry
{
    public bool Disabled = false;
    public bool IsRoom = true;
    public string Name = "";
    public string? HotspotName;
    public WindowControl? Button;
    public RoomButtonInfo? Target;
    public bool Lowered = false;
    public Vector Offset;
    public int Kind = 0;
    public uint Location { get => (uint)Kind; set => Kind = (int)value; }
}
