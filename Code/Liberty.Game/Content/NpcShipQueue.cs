namespace Liberty.Game.Content;

public static class NpcShipQueue
{
    public static ObjectId? NextQueue(ObjectId? queue)
    {
        foreach (ObjectId @object in ContentModule.Current._queuedNpcShips.Keys)
        {
            if (queue == null || @object.CompareTo(queue.Value) > 0)
            {
                return @object;
            }
        }
        return null;
    }
}
