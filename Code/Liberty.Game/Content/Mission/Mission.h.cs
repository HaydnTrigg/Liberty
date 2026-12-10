
namespace Liberty.Game.Content;

public static partial class Globals
{
    public static readonly uint ID_LOCAL_OBJECTIVE = CreateID("LOCAL_OBJECTIVE");
    public static readonly uint ID_MISSION_RANDOM_ENCOUNTER = CreateID("Mission_Random_Encounter");
    public const int NAV_STATE_CURRENT = 10;
    public const int NAV_STATE_NEXT = 9;
    public const int NAV_STATE_NEW_PATH = 58;
    public const int NAV_STATE_ARRIVED = 26;
    public const int NAV_STATE_FIRST = 8;

    public static DirectiveList ToDirectiveList(RefList list)
    {
        DirectiveList directives = new();
        foreach (RefCounted? item in list.items)
        {
            directives.add((NpcDirective?)item);
        }
        return directives;
    }

    public static void AssignDirectives(RefList list, DirectiveList directives)
    {
        list.release_all();
        foreach (NpcDirective? directive in directives)
        {
            list.add(directive);
        }
    }
}
