using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public static class PlayerControls
{
    public static void SetDirection(float x, float y, float z)
    {
        if ((x != 0.0f || y != 0.0f) && HudStatus.Instance != null && (HudStatus.Instance.TurretView || HudStatus.Instance.RearView))
            return;
        BehaviorManager? manager = PlayerBehaviorManager();
        manager?.UpdateCurrentBehaviorDirection(new Vector(x, y, z));
    }

    public static void ResetDirection()
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        manager?.ResetCurrentBehaviorDirection();
    }

    public static void SetAfterburner(bool engaged)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        manager?.UpdateCurrentBehaviorAfterburner(engaged);
    }

    public static void SetAutoLevel(bool enabled)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        manager?.UpdateCurrentBehaviorAutoLevel(enabled);
    }

    public static void SetAutoAvoidance(bool enabled)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        manager?.UpdateCurrentBehaviorAutoAvoidance(enabled);
    }

    public static void SetBrakeReverse(bool engaged)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        manager?.UpdateCurrentBehaviorBrakeReverse(engaged);
    }

    public static void SetCruise(bool engaged)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        manager?.UpdateCurrentBehaviorCruise(engaged);
    }

    public static void SetEngineEngaged(bool engaged)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        manager?.UpdateCurrentBehaviorEngageEngine(engaged);
    }

    public static void StrafeBurst(StrafeDirection direction)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        manager?.UpdateCurrentBehaviorSlideStrafeBurst(direction);
    }

    public static float GetThrottle()
    {
        if (Space.GetPlayer() is not { } player)
            return 0.0f;
        player.GetThrottle(ref s_throttle);
        return s_throttle;
    }

    public static void SetThrottle(float value)
    {
        s_throttle = value;
        if (value < -1.0f)
            s_throttle = -1.0f;
        else if (value > 1.0f)
            s_throttle = 1.0f;

        BehaviorManager? manager = PlayerBehaviorManager();
        manager?.UpdateCurrentBehaviorThrottle(s_throttle);
        if (s_throttle == 0.0f)
            SetCruise(false);
    }

    public static bool IsCruiseEngaged()
    {
        EngineEquip? engine = PlayerEngine();
        return engine != null ? engine.IsCruiseEngaged() : false;
    }

    public static bool IsEngineActive()
    {
        EngineEquip? engine = PlayerEngine();
        return engine != null ? engine.IsActive() : false;
    }

    internal static float s_throttle;

    internal static void SetTurnSensitivity(float value)
    {
        if (Ship.Cast(Space.GetPlayer()) is { } ship)
        {
            BehaviorManager? behavior = ship.GetBehaviorInterface();
            behavior?.SetTurnSensitivity(value);
        }
    }

    internal static BehaviorManager? PlayerBehaviorManager() => BehaviorManager.GetOrCreate(Space.GetPlayer());

    internal static EngineEquip? PlayerEngine()
    {
        if (Ship.Cast(Space.GetPlayer()) is { } ship)
            return EngineEquip.Cast(ship.EquipManager.FindFirst(EquipType.Engine));
        return null;
    }
}
