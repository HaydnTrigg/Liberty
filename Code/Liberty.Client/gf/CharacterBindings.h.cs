
using System.Collections.Generic;
namespace Liberty.Client;

public partial class CharacterBinding
{
    public CharacterObject? character;
    public string name = "";
}

public partial class CharacterBindings
{
    public List<CharacterBinding> bindings = [];
}
