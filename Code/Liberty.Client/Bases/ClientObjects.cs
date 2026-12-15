using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public static class ClientObjects
{
    public static T RequireClientObject<T>(this Archetype.Root archetype) where T : ArchetypeClient.Root
    {
        return (T)archetype.RequiredClientObject;
    }
}
