using System;

namespace Liberty.Game;

public static class TestHooks
{
    public static event Action<ObjectId>? ShipLaunched;

    public static event Action<ObjectId>? ShipHailed;

    public static event Action<ObjectId, bool>? ScanResolved;

    public static event Action<ObjectId, ObjectId, ushort>? MunitionHit;

    internal static void RaiseShipLaunched(ObjectId ship)
    {
        ShipLaunched?.Invoke(ship);
    }

    internal static void RaiseShipHailed(ObjectId ship)
    {
        ShipHailed?.Invoke(ship);
    }

    internal static void RaiseScanResolved(ObjectId ship, bool satisfied)
    {
        ScanResolved?.Invoke(ship, satisfied);
    }

    internal static void RaiseMunitionHit(ObjectId attacker, ObjectId target, ushort subObject)
    {
        MunitionHit?.Invoke(attacker, target, subObject);
    }
}
