namespace Liberty.Game.Common;

public static class SubObjectIds
{
    public struct CollisionGroupIdMaker
    {
        private ushort _lastId;

        public CollisionGroupIdMaker()
        {
            _lastId = FirstGroupId;
        }

        public ushort CreateGroupId()
        {
            return ++_lastId;
        }

        public void Reset()
        {
            _lastId = FirstGroupId;
        }
    }

    public class EquipmentIdMaker
    {
        private ushort _lastId;

        public EquipmentIdMaker Clone()
        {
            EquipmentIdMaker copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(EquipmentIdMaker other)
        {
            _lastId = other._lastId;
        }

        public EquipmentIdMaker()
        {
            _lastId = FirstEquipmentId;
        }

        public ushort CreateEquipmentId()
        {
            return ++_lastId;
        }

        public void Reset()
        {
            _lastId = FirstEquipmentId;
        }
    }

    public struct ShieldIdMaker
    {
        private ushort _lastId;

        public ShieldIdMaker()
        {
            _lastId = FirstShieldId;
        }

        public ushort CreateShieldId()
        {
            return ++_lastId;
        }
    }

    public static bool IsCollisionGroupId(ushort id)
    {
        return id >= FirstGroupId && id < FirstEquipmentId;
    }

    public static bool IsEquipmentId(ushort id)
    {
        return id >= FirstEquipmentId && id < EndEquipmentId;
    }

    public static bool IsShieldId(ushort id)
    {
        return id >= FirstShieldId && id < EndEquipmentId;
    }

    internal const ushort FirstGroupId = 0x0003;

    internal const ushort FirstEquipmentId = 0x0021;

    internal const ushort FirstShieldId = 0xFFF0;

    internal const ushort EndEquipmentId = 0xFFFF;

    public const ushort None = 0;

    public const ushort Root = 1;

    public const ushort Power = 2;
}
