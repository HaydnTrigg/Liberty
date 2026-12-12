namespace Liberty.Game.Server.Bases;

public class IdAllocator
{
    public int Allocate()
    {
        for (uint step = 1; step < IdCount; step++)
        {
            uint id = (_lastAllocated + step) % IdCount;
            if (!_used[(int)id])
            {
                _used[(int)id] = true;
                _lastAllocated = id;
                return (int)id;
            }
        }
        return -1;
    }

    public void Free(uint id)
    {
        if (id < IdCount)
        {
            _used[(int)id] = false;
        }
    }

    private const uint IdCount = 4096;
    private global::System.Collections.BitArray _used = new((int)IdCount);
    private uint _lastAllocated = 0;
}
