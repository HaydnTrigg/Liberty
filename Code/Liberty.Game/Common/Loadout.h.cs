
namespace Liberty.Game.Common;

public static partial class Loadout
{
    public partial class Map
    {
        public Map()
        {
        }

        public ID_String nickname = new();
        public EquipDescVector equipment = new();
        public SubObjectID.EquipIdMaker maker = new();
    }
}
