
using System;
namespace Liberty.Client;
using static Liberty.Client.CharacterBindings_cpp;

public partial class CharacterBindings
{
    public void add(CharacterObject? character, string? name)
    {
        bindings.Add(new CharacterBinding { character = character, name = name != null ? name : "" });
    }

    public CharacterObject? first()
    {
        return bindings.Count != 0 ? bindings[0].character : null;
    }

    public CharacterObject? find(string? name)
    {
        foreach (CharacterBinding binding in bindings)
        {
            if (string.Equals(binding.name, name, StringComparison.OrdinalIgnoreCase))
            {
                return binding.character;
            }
        }
        return null;
    }
}

internal static partial class CharacterBindings_cpp
{
}
