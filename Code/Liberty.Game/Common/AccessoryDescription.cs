using System.Collections.Generic;

namespace Liberty.Game.Common;

public class AccessoryDescription
{
    public string? GetAccessoryHardpoint()
    {
        return AccessoryHardpoint;
    }

    public string? GetCharacterHardpoint()
    {
        return CharacterHardpoint;
    }

    public List<string> GetMaterials()
    {
        return Materials;
    }

    public string? GetMesh()
    {
        return Mesh;
    }

    public uint GetNameCrc()
    {
        return Id;
    }

    public uint Id;
    public string Mesh = "";
    public string AccessoryHardpoint = "";
    public string CharacterHardpoint = "";
    public List<string> Materials = [];

    public AccessoryDescription()
    {
        Id = 0;
    }

    public void Initialize(string? name, string? meshName, string? accessoryHardpointName, string? characterHardpointName, List<string> materialList)
    {
        Id = CostumeDescriptions.NameToId(name);
        Mesh = meshName;
        AccessoryHardpoint = accessoryHardpointName;
        CharacterHardpoint = characterHardpointName;
        Materials = [.. materialList];
    }
}
