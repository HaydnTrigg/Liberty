
namespace Liberty.Game.Common;

public partial class bodypart
{
    public int get_gender()
    {
        return gender;
    }

    public string? get_mesh()
    {
        return mesh;
    }

    public uint get_name_crc()
    {
        return id;
    }

    public StdList<string>? get_petal_anims()
    {
        return petalAnims;
    }

    public DetailSwitchTable? get_switch_table()
    {
        return switchTable;
    }

    public uint id;
    public string mesh = "";
    public int gender;
    public DetailSwitchTable? switchTable;
    public StdList<string>? petalAnims;
}
