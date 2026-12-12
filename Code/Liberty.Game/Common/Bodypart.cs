using System.Globalization;

namespace Liberty.Game.Common;

public class Bodypart
{
    public int GetGender()
    {
        return Gender;
    }

    public string? GetMesh()
    {
        return Mesh;
    }

    public uint GetNameCrc()
    {
        return Id;
    }

    public DetailSwitchTable? GetSwitchTable()
    {
        return SwitchTable;
    }

    public uint Id;
    public string Mesh = "";
    public int Gender;
    public DetailSwitchTable? SwitchTable;

    public Bodypart()
    {
        Id = 0;
        Gender = 0;
        SwitchTable = null;
    }

    public void Initialize(string? name, string? meshName, int partGender, DetailSwitchTable? table)
    {
        Id = CostumeDescriptions.NameToId(name);
        Mesh = meshName;
        Gender = partGender;
        SwitchTable = table;
    }

    public string GetName()
    {
        return Id.ToString(CultureInfo.InvariantCulture);
    }
}
