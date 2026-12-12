using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Docking;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class MetaBehaviorParameters : MetaBehaviorInfo
{
    public MetaBehaviorRoute Route = new();
    public uint[]? Zone;
    public uint Good;
    public uint WantedGood;
    public uint Home;
    public uint Destination;
    public BaseInfo? HomeBase;
    public BaseInfo? DestinationBase;

    public MetaBehaviorParameters() : base(MetaBehaviorType.None, null)
    {
        Zone = null;
        Good = 0;
        WantedGood = 0;
        Home = 0;
        Destination = 0;
        HomeBase = null;
        DestinationBase = null;
    }

    public MetaBehaviorParameters(int type, NpcShip? owner) : base(type, owner)
    {
        Zone = null;
        Good = 0;
        WantedGood = 0;
        Home = 0;
        Destination = 0;
        HomeBase = null;
        DestinationBase = null;
    }

    public void SetRoute(uint home, uint destination, int reputation)
    {
        this.Home = home;
        this.Destination = destination;
        HomeBase = FindBase(home, reputation);
        DestinationBase = FindBase(destination, reputation);
    }

    public void GetRoute(ref uint home, ref uint destination, ref BaseInfo? homeBase, ref BaseInfo? destinationBase)
    {
        home = this.Home;
        destination = this.Destination;
        homeBase = this.HomeBase;
        destinationBase = this.DestinationBase;
    }

    public BaseInfo? FindBase(uint objectId, int reputation)
    {
        uint @base = 0;
        ObjectType type = ObjectType.None;

        SpaceObjects.GetType(objectId, ref type);
        if ((type & ObjectType.JumpGate) != 0)
        {
            uint system = 0;
            uint gate = 0;
            SpaceObjects.GetJumpTarget(objectId, ref system, ref gate);

            global::System.Span<uint> ids = stackalloc uint[20];
            uint count = 0;
            GameApi.GetBases(system, ids, 20, ref count);

            List<uint> candidates = new(ids.Slice(0, (int)count).ToArray());
            while (candidates.Count > 0 && @base == 0)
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
