using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Docking;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class MetaBehaviorParameters : MetaBehaviorInfo
{
    public MetaBehaviorRoute Route = new();
    public uint[]? Zone;
    public GoodId Good;
    public GoodId WantedGood;
    public ObjectId Home;
    public ObjectId Destination;
    public BaseInfo? HomeBase;
    public BaseInfo? DestinationBase;

    public MetaBehaviorParameters() : base(MetaBehaviorType.None, null)
    {
        Zone = null;
        Good = GoodId.None;
        WantedGood = GoodId.None;
        Home = ObjectId.None;
        Destination = ObjectId.None;
        HomeBase = null;
        DestinationBase = null;
    }

    public MetaBehaviorParameters(MetaBehaviorType type, NpcShip? owner) : base(type, owner)
    {
        Zone = null;
        Good = GoodId.None;
        WantedGood = GoodId.None;
        Home = ObjectId.None;
        Destination = ObjectId.None;
        HomeBase = null;
        DestinationBase = null;
    }

    public void SetRoute(ObjectId home, ObjectId destination, int reputation)
    {
        this.Home = home;
        this.Destination = destination;
        HomeBase = FindBase(home, reputation);
        DestinationBase = FindBase(destination, reputation);
    }

    public void GetRoute(ref ObjectId home, ref ObjectId destination, ref BaseInfo? homeBase, ref BaseInfo? destinationBase)
    {
        home = this.Home;
        destination = this.Destination;
        homeBase = this.HomeBase;
        destinationBase = this.DestinationBase;
    }

    public BaseInfo? FindBase(ObjectId objectId, int reputation)
    {
        BaseId @base = BaseId.None;
        ObjectType type = ObjectType.None;

        SpaceObjects.GetType(objectId, ref type);
        if (type == ObjectType.JumpGate)
        {
            SystemId system = SystemId.None;
            ObjectId gate = ObjectId.None;
            SpaceObjects.GetJumpTarget(objectId, ref system, ref gate);

            const int MaxBases = 20;
            global::System.Span<BaseId> ids = stackalloc BaseId[MaxBases];
            uint count = 0;
            GameApi.GetBases(system, ids, MaxBases, ref count);

            List<BaseId> candidates = new(ids.Slice(0, (int)count).ToArray());
            while (candidates.Count > 0 && @base == BaseId.None)
            {
                int pick = GameRandom.Next(candidates.Count);
                if (DockPoints.BaseHasFaction(reputation, candidates[pick]))
                {
                    @base = candidates[pick];
                }
                else
                {
                    candidates.RemoveAt(pick);
                }
            }
        }
        else
        {
            SpaceObjects.GetDockingTarget(objectId, ref @base);
        }

        return BaseInfo.Find(@base);
    }
}
