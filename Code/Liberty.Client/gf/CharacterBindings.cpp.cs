
namespace Liberty.Client;
using static Liberty.Client.CharacterBindings_cpp;

public partial class CharacterBindings
{
    public void add(CharacterObject? character, string? name)
    {
        bindings.push_back(new CharacterBinding { character = character, name = name != null ? name : "" });
    }

    public CharacterObject? first()
    {
        if (bindings.empty())
        {
            return null;
        }
        return bindings.front().character;
    }

    public CharacterObject? find(string? name)
    {
        foreach (var binding in bindings)
        {
            if (CRuntime.StrICmp(binding.name, name) == 0)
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
