using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class NavBarEntry
{
    public bool Disabled = false;
    public bool IsRoom = true;
    [AllowNull]
    public string Name { get => field ?? throw new InvalidOperationException("The hotspot has no name."); set; } = "";
    public string? HotspotName;
    public required WindowControl Button;
    public RoomButtonInfo? Target;

    public RoomButtonInfo RequiredTarget => Target ?? throw new InvalidOperationException("The entry has no hotspot.");
    public bool TargetShown;
    public bool Lowered = false;
    public Vector Offset;
    public HotspotBehavior Behavior = HotspotBehavior.None;
    public RoomId Location;
}
