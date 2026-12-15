using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common.Ai;

public class ShipInfo
{
    public ShipInfo(SpaceObject? observer, SpaceObject ship)
    {
        Set(observer, ship);
    }

    [MemberNotNull(nameof(Ship))]
    public void Set(SpaceObject? observer, SpaceObject ship)
    {
        Observer = observer;
        Ship = ship;
        TypeValid = false;
        AttitudeValid = false;
        BoundsValid = false;
        BoxValid = false;
    }

    public SpaceObject GetShip()
    {
        return Ship;
    }

    public ObjectId GetId()
    {
        return Ship.GetId();
    }

    public bool IsPlayer()
    {
        return Ship.IsPlayer();
    }

    public ref readonly Matrix3 GetOrientation()
    {
        return ref Ship.GetOrientation();
    }

    public ref readonly Transform GetTransform()
    {
        return ref Ship.GetTransform();
    }

    public Vector GetHeading()
    {
        return -Ship.GetOrientation().GetK();
    }

    public Vector GetVelocity()
    {
        return Ship.GetVelocity();
    }

    public float GetSpeed()
    {
        return GetVelocity().Magnitude();
    }

    public SpaceObject? GetTarget()
    {
        SpaceObject? target = null;
        Ship.GetTarget(ref target);
        return target;
    }

    public ushort GetSubtarget()
    {
        ushort subtarget = 0;
        Ship.GetSubtarget(ref subtarget);
        return subtarget;
    }

    public float GetHitPoints()
    {
        float hitPoints = 0.0f, maxHitPoints = 0.0f;
        Ship.GetStatus(ref hitPoints, ref maxHitPoints);
        return hitPoints;
    }

    public float GetMaxHitPoints()
    {
        float hitPoints = 0.0f, maxHitPoints = 0.0f;
        Ship.GetStatus(ref hitPoints, ref maxHitPoints);
        return maxHitPoints;
    }

    public void UpdateBounds()
    {
        if (!BoundsValid)
        {
            BoundsValid = true;
            Ship.GetPhysicalRadius(ref Radius, ref Center);
        }
    }

    public ref readonly Vector GetCenter()
    {
        UpdateBounds();
        return ref Center;
    }

    public float GetRadius()
    {
        UpdateBounds();
        return Radius;
    }

    public void UpdateBox()
    {
        if (!BoxValid)
        {
            BoxValid = true;
            Vector lowCorner = default, highCorner = default;
            Ship.GetArchetypeExtents(ref lowCorner, ref highCorner);
            TurnHelper.GetBoxCorners(Ship.GetTransform(), lowCorner, highCorner, BoxCorners);
        }
    }

    public ObjectType GetObjectType()
    {
        if (!TypeValid)
        {
            Ship.QueryObjectType(ref Type);
            TypeValid = true;
        }
        return Type;
    }

    public float GetMyAttitude()
    {
        float mine = 0.0f, theirs = 0.0f;
        GetAttitude(ref mine, ref theirs);
        return mine;
    }

    public float GetTheirAttitude()
    {
        float mine = 0.0f, theirs = 0.0f;
        GetAttitude(ref mine, ref theirs);
        return theirs;
    }

    public float MyAttitude;
    public float TheirAttitude;
    public ObjectType Type;
    public Vector Center;
    public float Radius;
    public Vector[] BoxCorners = new Vector[8];
    public bool AttitudeValid;
    public bool TypeValid;
    public bool BoundsValid;
    public bool BoxValid;
    public SpaceObject? Observer;
    public SpaceObject Ship;

    public void GetAttitude(ref float mine, ref float theirs)
    {
        if (!AttitudeValid)
        {
            MyAttitude = 0.0f;
            TheirAttitude = 0.0f;
            if (Observer == null || Observer.GetAttitudeTowardsSymmetrical(ref MyAttitude, Ship, ref TheirAttitude) != ObjectResult.Ok)
            {
                MyAttitude = 0.0f;
                TheirAttitude = 0.0f;
            }
            AttitudeValid = true;
        }
        mine = MyAttitude;
        theirs = TheirAttitude;
    }
}
