using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ContactEntry
{
    public ContactKind Kind;

    public readonly Watcher<SpaceObject> Object = new();
    public float Distance;
    public ObjectId ObjectId;
    public int WaypointOrObjectiveIndex;

    public bool Watched;

    public virtual void Delete() => Object.Delete();

    internal static Vector s_listPosition;

    internal static ObjectId s_listTargetId;

    internal static bool s_listTargetFound;

    internal static bool Matches(ContactEntry entry, ObjectId id, bool includeNamedObjects)
    {
        if (entry.Object.Get() != null && entry.ObjectId == id)
            return true;
        if (entry.Kind == ContactKind.Waypoint)
        {
            if (Player.GetWaypoint(entry.WaypointOrObjectiveIndex) is { } waypoint)
            {
                if (HudWaypoint.Required.IsAt(waypoint.Position))
                    return true;
                if (includeNamedObjects && waypoint.ObjectId != ObjectId.None && waypoint.ObjectId == id)
                    return true;
            }
        }
        else if (entry.Kind == ContactKind.Objective)
        {
            if (entry.WaypointOrObjectiveIndex < Player.GetObjectiveCount())
            {
                MissionObjective objective = Player.RequireObjective(entry.WaypointOrObjectiveIndex);
                Vector position = default;
                SystemId system = SystemId.None;
                if (objective.GetLocation(ref position, ref system) && HudWaypoint.Required.IsAt(position))
                    return true;
                ClientGameObject? @object = objective.GetObject();
                if (includeNamedObjects && @object != null && @object.GetId() == id)
                    return true;
            }
        }
        return false;
    }

    public ContactEntry(ContactKind kind, SpaceObject? @object, float distance, ObjectId id, int index)
    {
        this.Kind = kind;
        this.Object.Set(@object);
        this.Distance = distance;
        this.ObjectId = id;
        this.WaypointOrObjectiveIndex = index;
        Watched = false;
        if (this.Object.Get() is { } own)
        {
            this.ObjectId = own.GetId();
            if (s_listTargetId == this.ObjectId)
                s_listTargetFound = true;
            if (own != Space.GetPlayer())
            {
                Vector center = default;
                float radius = own.RequiredCommonObject.GetPhysicalRadius(ref center);
                this.Distance = (center - s_listPosition).Magnitude() - radius;
            }
        }
        else if (kind == ContactKind.Waypoint)
        {
            if (Player.GetWaypoint(index) is { } waypoint)
            {
                this.Distance = (waypoint.Position - s_listPosition).Magnitude();
                if (waypoint.ObjectId != ObjectId.None)
                {
                    if (ObjectDatabase.FindById(waypoint.ObjectId, ObjectKind.Any) is { } target)
                    {
                        Vector center = default;
                        float radius = target.RequiredCommonObject.GetPhysicalRadius(ref center);
                        this.Distance = (float)FloatToInt(this.Distance) - radius;
                    }
                }
            }
            else
                this.Distance = 0.0f;
            if (!s_listTargetFound && Matches(this, s_listTargetId, true))
                s_listTargetFound = true;
        }
        else if (kind == ContactKind.Objective)
        {
            if (!s_listTargetFound && Matches(this, s_listTargetId, true))
                s_listTargetFound = true;
            if (index < Player.GetObjectiveCount())
            {
                MissionObjective objective = Player.RequireObjective(index);
                Vector position = default;
                SystemId system = SystemId.None;
                if (objective.GetLocation(ref position, ref system) &&
                    system == Universe.RequireSystem(Player.System).GetId())
                {
                    this.Distance = (position - s_listPosition).Magnitude();
                    if (objective.GetObject() is { } target)
                    {
                        Vector center = default;
                        float radius = target.RequiredCommonObject.GetPhysicalRadius(ref center);
                        this.Distance = (float)FloatToInt(this.Distance) - radius;
                    }
                }
                else
                    this.Distance = 0.0f;
            }
            else
                this.Distance = 0.0f;
        }
        if (this.Distance < 0.0f)
            this.Distance = 0.0f;
    }
}
