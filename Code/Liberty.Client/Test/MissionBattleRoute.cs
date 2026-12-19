using Liberty.Client.Flight;
using Liberty.Client.Screens;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class MissionBattleRoute
{
    public static readonly TestRoute Route = new() { Name = "mission-battle", Start = Start, Update = Update };

    internal const float EngageRange = 300.0f;

    internal static bool s_inSpace;

    internal static int s_targetCount;

    internal static void Start()
    {
        if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
        }
    }

    internal static void Update()
    {
        if (!TestDriver.InControlInSpace())
        {
            return;
        }
        ClientGameObject? player = Space.GetPlayer();
        if (!s_inSpace)
        {
            s_inSpace = true;
            TestDriver.Report($"in space, {Player.GetObjectiveCount()} objective(s)");
        }

        int count = 0;
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Ship); @object != null; @object = @object.Next)
        {
            if (@object != player && ((ClientSimple)@object).Listed)
            {
                count++;
            }
        }
        if (count != s_targetCount)
        {
            s_targetCount = count;
            TestDriver.Report($"{s_targetCount} target(s)");
        }

        ObjectKind[] kinds = { ObjectKind.Beam, ObjectKind.Guided };
        foreach (ObjectKind kind in kinds)
        {
            for (ClientGameObject? @object = ObjectDatabase.First(kind); @object != null; @object = @object.Next)
            {
                Projectile? shot = Projectile.Cast(@object.Link.CommonObject);
                ClientGameObject? owner = shot != null ? ObjectDatabase.FindById(shot.GetOwner(), ObjectKind.Ship) : null;
                if (owner != null && owner != player && ((ClientSimple)owner).Listed &&
                    (@object.GetPosition() - Require(player).GetPosition()).Magnitude() < EngageRange)
                {
                    TestDriver.Report($"a shot of target {owner.GetId()} came near");
                    TestDriver.Finish(true, null);
                    return;
                }
            }
        }
    }
}
