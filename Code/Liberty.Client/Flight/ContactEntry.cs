using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ContactEntry
{
    public int Kind;

    public Watcher<SpaceObject> Object = new();
    public float Distance;
    public uint ObjectId;
    public int WaypointOrObjectiveIndex;

    public bool Watched;

    protected virtual void Destruct()
    {
        Object.Delete();
    }

    public void Delete() => Destruct();

    internal static Vector s_listPosition;

    internal static uint s_listTargetId = 0;

    internal static bool s_listTargetFound = false;

    internal static bool Matches(ContactEntry entry, uint id, bool includeNamedObjects)
    {
        if (entry.Object.Get() != null && entry.ObjectId == id)
            return true;
        if (entry.Kind == HudContactList.ContactWaypoint)
        {
            if (entry.WaypointOrObjectiveIndex < Player.GetWaypointCount())
            {
                PlayerWaypoint waypoint = Player.GetWaypoint(entry.WaypointOrObjectiveIndex)!;
                if (HudWaypoint.Current!.IsAt(waypoint.Position))
                    return true;
                if (includeNamedObjects && waypoint.ObjectId != 0 && waypoint.ObjectId == id)
                    return true;
            }
        }
        else if (entry.Kind == HudContactList.ContactObjective)
        {
            if (entry.WaypointOrObjectiveIndex < Player.GetObjectiveCount())
            {
                MissionObjective objective = Player.GetObjective(entry.WaypointOrObjectiveIndex)!;
                Vector position = default;
                uint system = 0;
                if (objective.GetLocation(ref position, ref system) && HudWaypoint.Current!.IsAt(position))
                    return true;
                ClientGameObject? @object = objective.GetObject();
                if (includeNamedObjects && @object != null && @object.GetId() == id)
                    return true;
            }
        }
        return false;
    }

    public ContactEntry(int kind, SpaceObject? @object, float distance, uint id, int index)
    {
        this.Kind = kind;
        this.Object.Set(@object);
        this.Distance = distance;
        this.ObjectId = id;
        this.WaypointOrObjectiveIndex = index;
        Watched = false;
        if (this.Object.Get() != null)
        {
            SpaceObject own = this.Object.Get()!;
            this.ObjectId = own.GetId();
            if (s_listTargetId == this.ObjectId)
                s_listTargetFound = true;
            if (own != Space.GetPlayer())
            {
                Vector center = default;
                float radius = own.GetCommonObject()!.GetPhysicalRadius(ref center);
                this.Distance = (center - s_listPosition).Magnitude() - radius;
            }
        }
        else if (kind == HudContactList.ContactWaypoint)
        {
            if (index < Player.GetWaypointCount())
            {
                PlayerWaypoint waypoint = Player.GetWaypoint(index)!;
                this.Distance = (waypoint.Position - s_listPosition).Magnitude();
                if (waypoint.ObjectId != 0)
                {
                    ClientGameObject? target = ObjectDatabase.FindById(waypoint.ObjectId, (int)ObjectKind.Any);
                    if (target != null)
                    {
                        Vector center = default;
                        float radius = target.Link.CommonObject!.GetPhysicalRadius(ref center);
                        this.Distance = (float)FloatToInt(this.Distance) - radius;
                    }
                }
            }
            else
                this.Distance = 0.0f;
            if (!s_listTargetFound && Matches(this, s_listTargetId, true))
                s_listTargetFound = true;
        }
        else if (kind == HudContactList.ContactObjective)
        {
            if (!s_listTargetFound && Matches(this, s_listTargetId, true))
                s_listTargetFound = true;
            if (index < Player.GetObjectiveCount())
            {
                MissionObjective objective = Player.GetObjective(index)!;
                Vector position = default;
                uint system = 0;
                if (objective.GetLocation(ref position, ref system) &&
                    system == Universe.GetSystem(Player.GetSystem())!.GetId())
                {
                    this.Distance = (position - s_listPosition).Magnitude();
                    ClientGameObject? target = objective.GetObject();
                    if (target != null)
                    {
                        Vector center = default;
                        float radius = target.Link.CommonObject!.GetPhysicalRadius(ref center);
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
