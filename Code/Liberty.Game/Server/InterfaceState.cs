namespace Liberty.Game.Server;

[global::System.Flags]
public enum InterfaceState
{
    None = 0,
    TargetOpen = 0x01,
    StatusOpen = 0x02,

    WeaponList = 0x04,

    Cockpit = 0x08,

    Default = TargetOpen | StatusOpen,
}
