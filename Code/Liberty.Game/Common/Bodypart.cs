using System;
using System.Globalization;

namespace Liberty.Game.Common;

public class Bodypart
{
    public string? GetMesh()
    {
        return Mesh;
    }

    public uint GetNameCrc()
    {
        return Id;
    }

    public DetailSwitchTable RequiredSwitchTable => SwitchTable ?? throw new InvalidOperationException("The body part has no level of detail table.");

    public uint Id;
    public string Mesh = "";
    public Gender Gender;
    public DetailSwitchTable? SwitchTable;

    public void Initialize(string? name, string meshName, Gender partGender, DetailSwitchTable? table)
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
