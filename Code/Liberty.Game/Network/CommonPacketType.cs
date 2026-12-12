namespace Liberty.Game.Network;

public static class CommonPacketType
{
    public const uint UpdateObject = (PacketDirection.Common << 16) | 0x01;
    public const uint FireWeapon = (PacketDirection.Common << 16) | 0x02;
    public const uint SetTarget = (PacketDirection.Common << 16) | 0x04;
    public const uint ChatMessage = (PacketDirection.Common << 16) | 0x05;
    public const uint ActivateEquipment = (PacketDirection.Common << 16) | 0x08;
    public const uint ActivateCruise = (PacketDirection.Common << 16) | 0x0E;
    public const uint GoTradelane = (PacketDirection.Common << 16) | 0x0F;
    public const uint StopTradelane = (PacketDirection.Common << 16) | 0x10;
    public const uint SetWeaponGroup = (PacketDirection.Common << 16) | 0x11;
    public const uint PlayerTrade = (PacketDirection.Common << 16) | 0x12;
    public const uint SetVisitedState = (PacketDirection.Common << 16) | 0x13;
    public const uint JettisonCargo = (PacketDirection.Common << 16) | 0x14;
    public const uint ActivateThrusters = (PacketDirection.Common << 16) | 0x15;
    public const uint RequestBestPath = (PacketDirection.Common << 16) | 0x16;
    public const uint RequestGroupPositions = (PacketDirection.Common << 16) | 0x17;
    public const uint RequestPlayerStats = (PacketDirection.Common << 16) | 0x18;
    public const uint SetMissionLog = (PacketDirection.Common << 16) | 0x19;
    public const uint RequestRankLevel = (PacketDirection.Common << 16) | 0x1A;
    public const uint PopUpDialog = (PacketDirection.Common << 16) | 0x1B;
    public const uint SetInterfaceState = (PacketDirection.Common << 16) | 0x1C;
    public const uint TractorObjects = (PacketDirection.Common << 16) | 0x1D;
}
