using System;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Platform;

namespace Liberty.Client.Flight;

public class HudWaypoint : WindowControl, IHudItem
{
    public void RemoveObject()
    {
        if (Solar.Get() is { } solar)
        {
            solar.SetVanished(true);
            Solar.CopyFrom((ClientGameObject?)null);
        }
    }

    public readonly Watcher<ClientGameObject> Solar = new();
    private ClientGameObject RequiredSolar => Solar.Get() ?? throw new InvalidOperationException("The HUD waypoint has no solar.");
    public int NextSolarNumber;
    public float Angle;
    public bool IsPlayerWaypoint;
    public int WaypointIndex;
    public float Fade;
    public bool Reached;
    public int WaypointNumber;
    public bool Targeted;

    public HudItemState ItemState { get; } = new();

    private static readonly float s_reachedDistance = (float)Settings.Number("Hud", "WaypointReachedDistance", 300.0);

    public HudWaypoint()
    {
        Current = this;
        Setup(null, null);
        Angle = 0.0f;
        Name = "HUD_Waypoint";
        NextSolarNumber = -1;
        WaypointNumber = -1;
        Type = "HUD_Waypoint";
        IsPlayerWaypoint = false;
        Fade = 1.0f;
        Reached = false;
        Targeted = false;
    }

    public override void Delete()
    {
        Current = null;
        Solar.Delete();
        base.Delete();
        ItemState.Delete();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        SetOffset(new Vector(0.0f, 0.0f, -1.0f));
        MoveTo(Transform.Translation);
        return base.Setup(parent, setup);
    }

    public virtual void Render(float delta)
    {
        if (Space.GetPlayer() is not { } ship)
        {
            return;
        }

        Fade = 1.0f;
        if (Solar.Get() != null && Targeted)
        {
            SpaceObject? target = null;
            ship.GetTarget(ref target);
            if (target != null && target.GetId() == RequiredSolar.GetId())
            {
                bool exists = false;
                if (IsPlayerWaypoint)
                {
                    int count = Liberty.Client.Screens.Player.WaypointCount;
                    for (int waypointIndex = 0; waypointIndex < count; waypointIndex++)
                    {
                        if (Liberty.Client.Screens.Player.GetRouteWaypoint(waypointIndex).Number == WaypointNumber)
                        {
                            exists = true;
                            break;
                        }
                    }
                }
                else
                {
                    int count = Liberty.Client.Screens.Player.GetObjectiveCount();
                    Vector position = RequiredSolar.GetPosition();
                    for (int objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
                    {
                        Vector location = default;
                        SystemId system = SystemId.None;
                        if (Liberty.Client.Screens.Player.RequireObjective(objectiveIndex).GetLocation(ref location, ref system) && Liberty.Client.Screens.Player.System == system &&
                            (location - position).MagnitudeSquared() < 16.0f)
                        {
                            exists = true;
                            break;
                        }
                    }
                }
                if (!exists)
                {
                    RemoveObject();
                    if (!IsPlayerWaypoint)
                    {
                        HudContactList.ShowObjective(0);
                    }
                    return;
                }

                float distance = (ship.GetPosition() - target.GetPosition()).Magnitude();
                if (distance < 15.0f)
                {
                    Fade = 0.0f;
                }
                else if (distance < 100.0f)
                {
                    Fade = 0.01f * distance;
                }

                if (!Reached && distance < 150.0f)
                {
                    Reached = true;
                    Messaging.Say(ObjectiveReachedLine);
                    if (IsPlayerWaypoint)
                    {
                        for (int removedIndex = WaypointIndex; removedIndex >= 0; removedIndex--)
                        {
                            Liberty.Client.Screens.Player.RemoveWaypoint(removedIndex);
                        }
                        RemoveObject();
                        if (Liberty.Client.Screens.Player.GetWaypoint(0) is { } next && next.SystemId == Liberty.Client.Screens.Player.System)
                        {
                            SetWaypoint(next.Position, true, 0, next.Number);
                        }
                    }
                }
            }
            else
            {
                Targeted = false;
            }
        }
        else
        {
            int count = Liberty.Client.Screens.Player.WaypointCount;
            for (int waypointIndex = 0; waypointIndex < count; waypointIndex++)
            {
                PlayerWaypoint? waypoint = Liberty.Client.Screens.Player.GetWaypoint(waypointIndex);
                if (waypoint != null && waypoint.SystemId == Liberty.Client.Screens.Player.System && (ship.GetPosition() - waypoint.Position).Magnitude() < s_reachedDistance)
                {
                    Messaging.Say(ObjectiveReachedLine);
                    for (int removedIndex = waypointIndex; removedIndex >= 0; removedIndex--)
                    {
                        Liberty.Client.Screens.Player.RemoveWaypoint(removedIndex);
                    }
                    break;
                }
            }
        }

        if (Solar.Get() != null)
        {
            Angle += delta * 250.0f;
            Matrix3 orientation = new Matrix3();
            orientation.SetOrientation(0.0f, 0.0f, Angle);
            SimpleObject.Cast(RequiredSolar.Link.CommonObject)?.SetOrientation(orientation);
        }
    }

    public bool GetWaypoint(ref bool isPlayerWaypoint, ref int index)
    {
        if (Solar.Get() != null && Targeted)
        {
            isPlayerWaypoint = this.IsPlayerWaypoint;
            index = this.WaypointIndex;
            return true;
        }
        return false;
    }

    public void SetWaypoint(in Vector position, bool isPlayerWaypoint, int index, int number)
    {
        if (Solar.Get() != null && isPlayerWaypoint == this.IsPlayerWaypoint && index == this.WaypointIndex && number == this.WaypointNumber &&
            IsNear(RequiredSolar.GetPosition(), position))
        {
            Targeted = true;
            Hud.TargetObject(RequiredSolar.GetId(), SubObjectIds.None);
            return;
        }

        RemoveObject();
        this.IsPlayerWaypoint = isPlayerWaypoint;
        this.WaypointIndex = index;
        this.WaypointNumber = number;

        Archetype.Solar archetype = Archetype.RequireSolar(Archetype.GetSolarId(new IdString("waypoint")));
        archetype.Load();
        archetype.RequiredClientObject.Load();

        Solar.CreateParameters parameters = new Solar.CreateParameters();
        parameters.ObjectDatabase = ObjectDatabase.Instance;
        string nickname = string.Create(CultureInfo.InvariantCulture, $"waypoint_target{NextSolarNumber++}");
        parameters.Nickname = new IdString(nickname);
        parameters.Id = new ObjectId(parameters.Nickname.GetId());
        parameters.Vibe = (int)parameters.Nickname.GetId();
        Reputation.Vibe.Alloc(parameters.Vibe);
        Reputation.Vibe.SetAffiliation(parameters.Vibe, ReputationGroupId.None, false);
        FormattedText name = new FormattedText();
        FormattedText none = new FormattedText();
        name.BeginMadLib(ResourceStrings.IdsWaypoint);
        Reputation.Vibe.SetName(parameters.Vibe, name, none, null);
        Reputation.Vibe.SetInfocard(parameters.Vibe, StringId.None);
        parameters.Position = position;

        ClientSolar @object = new ClientSolar();
        @object.MakeCommonObject(archetype);
        Solar commonSolar = @object.CommonSolar();
        commonSolar.Initialize(parameters);
        @object.OnCreated();
        ObjectDatabase.Add(@object);
        archetype.Release();
        commonSolar.EnableCollisions(false);

        Hud.TargetObject(@object.GetId(), SubObjectIds.None);
        Solar.CopyFrom(@object);
        Targeted = true;
        Reached = false;
        ClientGameObject? ship = Space.GetPlayer();
        if (ship != null && (ship.GetPosition() - RequiredSolar.GetPosition()).Magnitude() <= 100.0f)
        {
            Reached = true;
        }
    }

    public bool IsAt(in Vector position) => Solar.Get() != null && Targeted && IsNear(RequiredSolar.GetPosition(), position);

    public override void Update()
    {
        if (Mouse.IsEnabled && ClientConfig.IsOptionOn(ConfigOption.Interface) && ClientConfig.IsOptionOn(ConfigOption.Hud) &&
            Space.GetPlayer() != null)
        {
            SetHidden(false);
            base.Update();
        }
        else
        {
            SetHidden(true);
        }
    }

    public override void UpdateDisabled()
    {
        if (Mouse.IsEnabled && Space.GetPlayer() != null)
        {
            SetHidden(false);
        }
        base.UpdateDisabled();
    }

    public ClientGameObject? GetObject() => Solar.Get();

    internal static readonly uint ObjectiveReachedLine = NicknameId.Create("objective_reached");

    internal static bool IsNear(in Vector first, in Vector second)
    {
        Vector offset = first - second;
        return MathF.Abs(offset.X) < 2.0 && MathF.Abs(offset.Y) < 2.0 && MathF.Abs(offset.Z) < 2.0;
    }

    public static void OnWaypointsCleared()
    {
        if (Current != null)
        {
            ClientGameObject? ship = Space.GetPlayer();
            if (ship != null && Current.Solar.Get() != null && Current.Targeted)
            {
                ship.SetTarget(null, SubObjectIds.None, Player.ClientId);
            }
        }
    }

    public static HudWaypoint? Current;
    public static HudWaypoint Required => Current ?? throw new InvalidOperationException("There is no HUD waypoint.");
}
