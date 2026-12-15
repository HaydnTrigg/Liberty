using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public static class PlayerControls
{
    public static void SetDirection(float x, float y, float z)
    {
        if ((x != 0.0f || y != 0.0f) && HudStatus.Instance != null && (HudStatus.Instance.TurretView || HudStatus.Instance.RearView))
            return;
        BehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.UpdateCurrentBehaviorDirection(new Vector(x, y, z));
    }

    public static void ResetDirection()
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.ResetCurrentBehaviorDirection();
    }

    public static void SetAfterburner(bool engaged)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.UpdateCurrentBehaviorAfterburner(engaged);
    }

    public static void SetAutoLevel(bool enabled)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.UpdateCurrentBehaviorAutoLevel(enabled);
    }

    public static void SetAutoAvoidance(bool enabled)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.UpdateCurrentBehaviorAutoAvoidance(enabled);
    }

    public static void SetBrakeReverse(bool engaged)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.UpdateCurrentBehaviorBrakeReverse(engaged);
    }

    public static void SetCruise(bool engaged)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.UpdateCurrentBehaviorCruise(engaged);
    }

    public static void SetEngineEngaged(bool engaged)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.UpdateCurrentBehaviorEngageEngine(engaged);
    }

    public static void StrafeBurst(StrafeDirection direction)
    {
        BehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.UpdateCurrentBehaviorSlideStrafeBurst(direction);
    }

    public static float GetThrottle()
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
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
        if (manager != null)
            manager.UpdateCurrentBehaviorThrottle(s_throttle);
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

    internal static float s_throttle = 0.0f;

    internal static void SetTurnSensitivity(float value)
    {
        Ship? ship = Ship.Cast(Space.GetPlayer());
        if (ship != null)
        {
            BehaviorManager? behavior = ship.GetBehaviorInterface();
            if (behavior != null)
                behavior.SetTurnSensitivity(value);
        }
    }

    internal static BehaviorManager? PlayerBehaviorManager()
    {
        return BehaviorManager.GetOrCreate(Space.GetPlayer());
    }

    internal static EngineEquip? PlayerEngine()
    {
        Ship? ship = Ship.Cast(Space.GetPlayer());
        if (ship != null)
            return EngineEquip.Cast(ship.EquipManager.FindFirst(EquipType.Engine));
        return null;
    }
}
