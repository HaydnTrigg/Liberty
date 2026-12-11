using System.Collections.Generic;

namespace Liberty.Game.Network;

public partial class PacketCostume
{
    public PacketCostume CopyFrom(in Costume other)
    {
        head = other.head;
        body = other.body;
        leftHand = other.leftHand;
        rightHand = other.rightHand;
        accessories = (uint)other.accessories;
        accessory = new uint[other.accessories];
        for (int i = 0; i < other.accessories; i++)
        {
            accessory[i] = other.accessory[i];
        }
        return this;
    }

    public uint head = 0;
    public uint body = 0;
    public uint leftHand = 0;
    public uint rightHand = 0;
    public uint accessories = 0;
    public uint[]? accessory;
}

public partial class CDAPCreateObjectPacket : CDAPacket
{
    public uint id = 0;
    public uint archID = 0;
    public uint @base = 0;
    public int rep = 0;
    public PacketCostume costume = new();
    public uint voiceID = 0;
    public PacketVector pos;
    public PacketQuaternion dir = new();
    public int hitPoints = 0;
    public uint loadout = 0;
    public PacketEquipList equipment = new();
    public List<CollisionGroupDesc> groups = new();
}
