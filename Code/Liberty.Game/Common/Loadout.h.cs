
namespace Liberty.Game.Common;

public static partial class Loadout
{
    public partial class Map
    {
        public Map()
        {
        }

        protected virtual void Destruct()
        {
            equipment.Delete();
        }

        public void Delete() => Destruct();

        public ID_String nickname = new();
        public EquipDescVector equipment = new();
        public SubObjectID.EquipIdMaker maker = new();
    }
}
