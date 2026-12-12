namespace Liberty.Client.Flight;

public class LargeObjects
{
    public int Index;

    public ClientGameObject? First()
    {
        Index = 0;
        return Index < ObjectDatabase.s_largeObjects.Count ? ObjectDatabase.s_largeObjects[Index] : null;
    }

    public ClientGameObject? Next()
    {
        ++Index;
        return Index < ObjectDatabase.s_largeObjects.Count ? ObjectDatabase.s_largeObjects[Index] : null;
    }
}
