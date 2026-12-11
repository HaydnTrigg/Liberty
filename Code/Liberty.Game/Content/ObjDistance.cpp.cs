
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class NpcObjectInfo
{
    public NpcObjectInfo()
    {
        @base = null;
        system = null;
        hit_points = -1;
    }

    protected virtual void Destruct()
    {
        rep.Dispose();
    }

    public void Delete() => Destruct();
}

public partial class ObjDistance
{
    public ObjDistance(NpcObjectInfo? info)
    {
        id = 0;
        rep = info!.rep.@object;
        system = info.system;
        nickname = info.nickname;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void cancel_comm(uint comm)
    {
        for (int index = 0; index < comms.Count; index++)
        {
            ObjDistance.Comm entry = comms[index];
            if (entry.id == comm)
            {
                system!.send_comm(id, entry.receiver, entry.voice, 0, 0, null, 0.5f);
                comms.RemoveAt(index);
                return;
            }
        }
    }

    public void set_comms(List<ObjDistance.Comm> list)
    {
        comms.Clear();
        foreach (ObjDistance.Comm entry in list)
        {
            comms.Add(entry.Clone());
        }
    }

    public uint get_affiliation()
    {
        if (rep != null)
        {
            return rep.get_affiliation();
        }
        return unchecked((uint)-1);
    }

    public int get_rep()
    {
        if (rep != null)
        {
            return rep.get_rep();
        }
        return -1;
    }

    public void set_system(SystemInfo? sys)
    {
        system = sys;
    }

    public SystemInfo? get_system()
    {
        return system;
    }

    public Transform get_transform()
    {
        Vector position = default;
        Matrix3 orientation = new Matrix3();
        Pub.SpaceObj.GetLocation(id, ref position, ref orientation);
        return new Transform(orientation, position);
    }

    public Vector get_position()
    {
        Vector position = default;
        Matrix3 orientation = new Matrix3();
        Pub.SpaceObj.GetLocation(id, ref position, ref orientation);
        return position;
    }

    public Matrix3 get_orientation()
    {
        Vector position = default;
        Matrix3 orientation = new Matrix3();
        Pub.SpaceObj.GetLocation(id, ref position, ref orientation);
        return orientation;
    }

    public void get_motion(ref Vector velocity, ref Vector angular)
    {
        Pub.SpaceObj.GetMotion(id, ref velocity, ref angular);
    }

    public bool get_attacker(uint ship, ref ObjDistance.Attacker? attacker)
    {
        float oldest_time = float.MaxValue;
        int oldest = -1;
        int free = -1;

        for (int i = 0; i < 8; i++)
        {
            ObjDistance.Attacker a = attackers[i];
            if (a.ship == ship)
            {
                attacker = a;
                return true;
            }
            if (a.ship == 0)
            {
                free = i;
            }
            if (oldest_time > a.last_time)
            {
                oldest = i;
                oldest_time = a.last_time;
            }
        }

        attacker = attackers[free != -1 ? free : oldest];
        attacker.clear();
        return true;
    }
}
