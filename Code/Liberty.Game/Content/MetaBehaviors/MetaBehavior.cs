using System.Collections.Generic;
using System;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Bases;

namespace Liberty.Game.Content.MetaBehaviors;

public abstract class MetaBehavior : IReferenceCounted
{
    public abstract MetaBehavior? CloneBehavior();

    public abstract void Apply();

    public abstract void Reset();

    public abstract void DirectiveEvent();

    public virtual void HandleEvent(ControllerMessage message)
    {
    }

    public virtual void SetOwner(NpcShip? owner)
    {
        this.Owner = owner;
    }

    public virtual bool IsDone()
    {
        return Done;
    }

    public virtual MetaBehaviorType GetBehaviorType()
    {
        return Type;
    }

    public virtual void ScanStateChange(bool scanning)
    {
    }

    public virtual bool GetDestination(ref FleeDestinationType kind, ref Vector position, ref ObjectId objectId, ref float radius)
    {
        return false;
    }

    public virtual void GetRoute(ref ObjectId home, ref ObjectId destination, ref BaseInfo? homeBase, ref BaseInfo? destinationBase)
    {
        destination = ObjectId.None;
        home = ObjectId.None;
        homeBase = null;
        destinationBase = null;
    }

    protected MetaBehavior(MetaBehavior other)
    {
        ReferenceCount = other.ReferenceCount;
        Owner = other.Owner;
        Type = other.Type;
        Done = other.Done;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public NpcShip? Owner;
    public MetaBehaviorType Type;
    public bool Done;

    public NpcShip RequiredOwner => Owner ?? throw new InvalidOperationException("The behavior has no ship.");

    public int ReferenceCount { get; set; } = 1;

    public MetaBehavior(MetaBehaviorInfo info)
    {
        Owner = info.Owner;
        Type = info.Type;
        Done = false;
    }

    public static MetaBehaviorType GetTypeByName(string name)
    {
        if (string.CompareOrdinal(name, "trade") == 0)
        {
            return MetaBehaviorType.Trade;
        }
        if (string.CompareOrdinal(name, "patrol_path") == 0)
        {
            return MetaBehaviorType.PatrolPath;
        }
        if (string.CompareOrdinal(name, "nothing") == 0)
        {
            return MetaBehaviorType.Nothing;
        }
        if (string.CompareOrdinal(name, "wander") == 0)
        {
            return MetaBehaviorType.Wander;
        }
        if (string.CompareOrdinal(name, "goto_guide") == 0)
        {
            return MetaBehaviorType.GotoGuide;
        }
        if (string.CompareOrdinal(name, "dock_guide") == 0)
        {
            return MetaBehaviorType.DockGuide;
        }
        if (string.CompareOrdinal(name, "patrol_guide") == 0)
        {
            return MetaBehaviorType.PatrolGuide;
        }
        if (string.CompareOrdinal(name, "") == 0)
        {
            return MetaBehaviorType.None;
        }
        return MetaBehaviorType.Nothing;
    }

    public static void Create(MetaBehaviorInfo info, CountedReference<MetaBehavior> behavior)
    {
        MetaBehavior? created = null;

        switch (info.Type)
        {
            case MetaBehaviorType.Nothing:
                created = new NothingBehavior((MetaBehaviorParameters)info);
                break;

            case MetaBehaviorType.Trade:
                created = new TradeBehavior((MetaBehaviorParameters)info);
                break;

            case MetaBehaviorType.PatrolPath:
                created = new PatrolBehavior((MetaBehaviorParameters)info);
                break;

            case MetaBehaviorType.Wander:
                created = new WanderBehavior((MetaBehaviorParameters)info);
                break;

            case MetaBehaviorType.GotoGuide:
                created = new GotoGuideBehavior((GotoGuideDefinition)info);
                break;

            case MetaBehaviorType.DockGuide:
                created = new DockGuideBehavior((DockGuideDefinition)info);
                break;
        }

        behavior.CopyFrom(created);
        if (behavior.Object != null)
        {
            ((IReferenceCounted)behavior.Object).Release();
        }
    }

    public static void ReadDefinitions(IniFileReader ini, List<MetaBehaviorDefinition> definitions, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname = ini.GetValueString();
            }
            else if (!ini.IsValue("system"))
            {
                MetaBehaviorDefinition definition;
                if (string.Equals(ini.GetValueName(), "MB_GOTOGUIDE", StringComparison.OrdinalIgnoreCase))
                {
                    definition = new GotoGuideDefinition();
                    definition.Type = MetaBehaviorType.GotoGuide;
                }
                else if (string.Equals(ini.GetValueName(), "MB_DOCKGUIDE", StringComparison.OrdinalIgnoreCase))
                {
                    definition = new DockGuideDefinition();
                    definition.Type = MetaBehaviorType.DockGuide;
                }
                else
                {
                    continue;
                }

                definition.ReadSection(ini);
                definitions.Add(definition);
            }
        }
    }
}
