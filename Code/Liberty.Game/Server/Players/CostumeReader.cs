namespace Liberty.Game.Server.Players;

public ref struct CostumeReader
{
    public CostumeReader(ref Costume target)
    {
        _costume = ref target;
    }

    public bool Read(IniFileReader ini, string? prefix)
    {
        string? key = ini.GetValueName();
        string? file = ini.GetFileName();
        if (prefix != null)
        {
            if (key.IndexOf(prefix, global::System.StringComparison.Ordinal) != 0)
            {
                return false;
            }
            key = key.Substring(prefix.Length);
        }

        foreach (BodyPartKey bodyPart in PlayerData.s_bodyParts)
        {
            if (string.CompareOrdinal(key, bodyPart.Key) == 0)
            {
                _costume.Part(bodyPart.Part) = GetBodypart(bodyPart.Part, ini.GetValueString(), file);
                return true;
            }
        }

        if (string.CompareOrdinal(key, "hair") == 0)
        {
            GameLog.Warning($"hair is no longer a valid bodypart in character ({file})");
        }
        else if (string.CompareOrdinal(key, "accessory") == 0)
        {
            uint id = GetAccessory(ini.GetValueString(), file);
            if (_costume.AccessoryCount < Costume.MaxAccessories)
            {
                _costume.AddAccessory(id);
            }
        }
        else if (string.CompareOrdinal(key, "costume") == 0)
        {
            CostumeDescriptions.Required.GetCostume(ini.GetValueString(), ref _costume);
        }
        else
        {
            return false;
        }
        return true;
    }

    private uint GetBodypart(CostumePart part, string? name, string? file)
    {
        Bodypart? found = CostumeDescriptions.Required.FindBodypart(part, name);
        uint id = found != null ? found.Id : 0;
        if (id == 0)
        {
            GameLog.Warning($"invalid costume part ({name}) in ({file})");
        }
        return id;
    }

    private uint GetAccessory(string? name, string? file)
    {
        AccessoryDescription? part = CostumeDescriptions.Required.FindAccessory(name);
        uint id = part != null ? part.Id : 0;
        if (id == 0)
        {
            GameLog.Warning($"invalid accessory ({name}) in character ({file})");
        }
        return id;
    }

    private ref Costume _costume;
}
