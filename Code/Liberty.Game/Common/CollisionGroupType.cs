namespace Liberty.Game.Common;

public enum CollisionGroupType : uint
{
    None = 0,
    Component = 0x1,
    Fin = 0x2,
    TopFin = 0x4,
    PortFin = 0x8,
    StarboardFin = 0x10,
    PortWing = 0x20,
    StarboardWing = 0x40,
    MiddleWing = 0x80,
    Engine = 0x100,
    PortEngine = 0x200,
    MiddleEngine = 0x400,
    StarboardEngine = 0x800,
    TopEngine = 0x1000,
    BottomEngine = 0x2000,
    Spoiler = 0x4000,
    Tail = 0x8000,
    PortSidePanel = 0x10000,
    StarboardSidePanel = 0x20000,
    PortArm = 0x40000,
    StarboardArm = 0x80000,
}
