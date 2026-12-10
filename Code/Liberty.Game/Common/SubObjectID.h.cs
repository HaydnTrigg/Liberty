
namespace Liberty.Game.Common;

public static partial class SubObjectID
{
    public partial struct CollGroupIdMaker
    {
        private ushort lastID;
    }

    public partial class EquipIdMaker : IClone<EquipIdMaker>
    {
        private ushort lastID;

        public EquipIdMaker Clone()
        {
            EquipIdMaker copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(EquipIdMaker other)
        {
            lastID = other.lastID;
        }
    }

    public partial struct ShieldIdMaker
    {
        private ushort lastID;
    }
}
