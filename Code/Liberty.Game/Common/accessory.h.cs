using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class accessory
{
    public string? get_accessory_hardpoint()
    {
        return accessoryHardpoint;
    }

    public string? get_character_hardpoint()
    {
        return characterHardpoint;
    }

    public List<string> get_materials()
    {
        return materials;
    }

    public string? get_mesh()
    {
        return mesh;
    }

    public uint get_name_crc()
    {
        return id;
    }

    public uint id;
    public string mesh = "";
    public string accessoryHardpoint = "";
    public string characterHardpoint = "";
    public List<string> materials = [];
}
