namespace Liberty.Game.Content;

public static class NpcShipQueue
{
    public static uint? NextQueue(uint? queue)
    {
        foreach (uint @object in ContentModule.Current._queuedNpcShips.Keys)
        {
            if (queue == null || @object > queue)
            {
                return @object;
            }
        }
        return null;
    }
}
