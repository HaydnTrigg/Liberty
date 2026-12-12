using System;
using System.Collections.Generic;

namespace Liberty.Client.Bases;

public class CharacterBindings
{
    public List<CharacterBinding> Bindings = [];

    public void Add(CharacterObject? character, string? name)
    {
        Bindings.Add(new CharacterBinding { Character = character, Name = name != null ? name : "" });
    }

    public CharacterObject? First()
    {
        return Bindings.Count != 0 ? Bindings[0].Character : null;
    }

    public CharacterObject? Find(string? name)
    {
        foreach (CharacterBinding binding in Bindings)
        {
            if (string.Equals(binding.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return binding.Character;
            }
        }
        return null;
    }
}
