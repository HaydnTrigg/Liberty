using System;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Space;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class WanderBehavior : RouteBehavior
{
    public override void DirectiveEvent()
    {
        Apply();
    }

    public NpcDirective? Directive;
    public uint[]? Zone;
    public float Radius;
    public float MaxRadius;
    public float Height;

    protected WanderBehavior(WanderBehavior other) : base(other)
    {
        Directive = other.Directive;
        Zone = other.Zone;
        Radius = other.Radius;
        MaxRadius = other.MaxRadius;
        Height = other.Height;
    }

    public new WanderBehavior Clone()
    {
        return new WanderBehavior(this);
    }

    public WanderBehavior(MetaBehaviorParameters parameters) : base(parameters)
    {
        Zone = parameters.Zone;
        Radius = WanderRadius;
        MaxRadius = WanderMaxRadius;
        Height = WanderHeight;
    }

    public override MetaBehavior? CloneBehavior()
    {
        return Clone();
    }

    public override void Apply()
    {
        Vector position = RequiredOwner.GetPosition();
        Vector nearest = default;

        if (SpawnPlaces.FindNearObject(RequiredOwner.RequiredSystem.GetId(), position, NpcRanges.WanderClearance, ref nearest))
        {
            Vector away = position - nearest;
            away.Normalize();
            away = away * 200.0f;

            SetWanderGoto(out NpcGotoDirective gotoDirective, position + away, 100.0f);
            Directive = gotoDirective;
        }
        else
        {
            Vector center = position;
            center.Y = Height;
            Vector[] points = new Vector[16];
            SpawnPlaces.GetWanderPoints(center, Radius, MaxRadius, points);

            bool found = false;
            VectorSet<uint> tried = new();
            tried.EnsureCapacity(16);

            for (uint tries = 0; tries < 16 && !found; tries++)
            {
                uint index = (uint)GameRandom.Next(16);
                while (tried.Contains(index & 15))
                {
                    index++;
                }
                index &= 15;
                tried.AddUnique(index);

                if ((Zone == null || Zones.ClassifyPoint(Zone[0], points[index]) < 1.0f) &&
                    SpawnPlaces.IsWayClear(position, points[index], RequiredOwner.RequiredSystem))
                {
                    found = true;

                    SetWanderGoto(out NpcGotoDirective gotoDirective, points[index], 500.0f);
                    Directive = gotoDirective;
                    if (Radius < WanderRadius)
                    {
                        MaxRadius = WanderMaxRadius;
                        Radius = WanderRadius;
                    }
                }
            }

            if (!found)
            {
                if (Radius > 100.0f)
                {
                    NpcDirective.CreateWithPriority(NpcDirectiveType.Delay, out NpcDelayDirective delay, ShipAi.DirectivePriority.MayFight);
                    delay.SetDelay(0.5f);
                    Directive = delay;
                    Radius = Radius * 0.5f;
                    MaxRadius = MaxRadius * 0.5f;
                }
                else
                {
                    MaxRadius = WanderMaxRadius;
                    Radius = WanderRadius;
                    if (Zone != null)
                    {
                        Vector zoneCenter = Zones.GetPosition(Zone[0]);
                        Vector delta = zoneCenter - position;
                        Vector target = default;
                        if (delta.MagnitudeSquared() > 1000000.0f)
                        {
                            delta.Normalize();
                            delta = delta * 1000.0f;
                            target = position + delta;
                        }
                        else
                        {
                            target = zoneCenter;
                        }

                        SetWanderGoto(out NpcGotoDirective gotoDirective, target, 250.0f);
                        Directive = gotoDirective;
                    }
                }
            }
        }

        RequiredOwner.CancelDirectives();
        RequiredOwner.AddDirective(Directive ?? throw new InvalidOperationException("The behavior has given no directive."));
        RequiredOwner.RestartDirectives();
    }

    internal const float WanderRadius = 1500.0f;
    internal const float WanderMaxRadius = 3000.0f;
    internal const float WanderHeight = 500.0f;

    internal static void SetWanderGoto(out NpcGotoDirective gotoDirective, in Vector position, float range)
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.GotoPosition, out gotoDirective, ShipAi.DirectivePriority.MayFight);
        gotoDirective.SetTarget(position, range, -1.0f, ObjectId.None, false, false);
        gotoDirective.Operation.ForceCruise = false;
        gotoDirective.Operation.NoCruise = true;
        gotoDirective.Operation.KeepMoving = true;
    }
}
