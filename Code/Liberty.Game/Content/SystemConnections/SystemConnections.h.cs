
namespace Liberty.Game.Content;
using System.Collections.Immutable;

public static partial class Globals
{
    public static readonly ImmutableArray<string> SYSTEM_PATH_FILES =
    [
        "systems_shortest_path.ini",
        "shortest_legal_path.ini",
        "shortest_illegal_path.ini",
    ];
}
