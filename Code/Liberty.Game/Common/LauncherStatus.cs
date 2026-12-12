namespace Liberty.Game.Common;

[global::System.Flags]
public enum LauncherStatus : uint
{
    None = 0,

    RefireReady = 0x2,

    NoAmmo = 0x4,

    Powered = 0x8,
}
