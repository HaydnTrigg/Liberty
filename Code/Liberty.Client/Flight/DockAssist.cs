using Liberty.Game;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public static class DockAssist
{
    public static bool Enabled = true;

    private const float TouchTime = 30.0f;
    private const float NearTime = 60.0f;
    private const float NearDistance = 1000.0f;
    private static ObjectId s_station;
    private static float s_waited;
    private static bool s_touched;

    internal static void NoteCollision(ClientGameObject first, ClientGameObject second)
    {
        ClientGameObject? player = (ClientGameObject?)Space.GetPlayer();
        if (s_station != ObjectId.None && (first == player && second.GetId() == s_station || second == player && first.GetId() == s_station))
        {
            s_touched = true;
        }
    }

    internal static void Update(float delta)
    {
        bool touched = s_touched;
        s_touched = false;

        ClientShip? ship = Space.GetPlayer() as ClientShip;
        BehaviorManager? manager = ship?.GetCommonShip()?.GetBehaviorInterface();
        DockBehavior? dock = manager?.CurrentBehavior == BehaviorType.Dock ? manager.Dock : null;
        var station = dock?.Target.Get();
        if (!Enabled || !GameMode.IsSinglePlayer() || station == null || ship == null || ship.Landing || s_station != ObjectId.None && station.GetId() != s_station)
        {
            s_station = ObjectId.None;
            return;
        }

        BaseId baseId = BaseId.None;
        station.GetDockTarget(ref baseId);
        if (s_station == ObjectId.None)
        {
            if (dock != null && dock.Requested && dock.DockIndex >= 0 && baseId != BaseId.None)
            {
                s_station = station.GetId();
                s_waited = 0.0f;
            }
            return;
        }

        if (dock == null || dock.DockIndex < 0)
        {
            return;
        }

        s_waited += delta;
        var position = ship.GetPosition();
        bool near = (position - station.GetPosition()).Magnitude() <= NearDistance ||
            (position - dock.DockPosition).Magnitude() <= NearDistance;
        if (s_waited >= TouchTime && touched || s_waited >= NearTime && near)
        {
            GameLog.Notice($"dock assist: docked after {s_waited:F0} s, {(touched ? "touching the station" : "near it")}");
            s_waited = float.NegativeInfinity;
            ClientMain.Server.Dock(baseId, Screens.Player.ClientId);
        }
        else if (s_waited >= NearTime)
        {
            GameLog.Notice("dock assist: dock canceled");
            s_station = ObjectId.None;
            HudManeuvers.Required.StartManeuver(BehaviorType.FreeFlight, false);
            ship.RequestDockCancel(DockCancelReason.GaveUp);
        }
    }
}
