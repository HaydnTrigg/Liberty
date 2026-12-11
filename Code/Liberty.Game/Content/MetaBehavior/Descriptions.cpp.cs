
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System;

public partial class MetaBehavior
{
    public MetaBehavior(MetaBehaviorInfo? info)
    {
        owner = info.owner;
        type = info.type;
        done = false;
    }
}

public partial class MetaBehaviorParams
{
    public MetaBehaviorParams() : base(MB_NONE, null)
    {
        zone = null;
        good = 0;
        wanted_good = 0;
        home = 0;
        destination = 0;
        home_base = null;
        destination_base = null;
    }

    public MetaBehaviorParams(int type, NpcShip? owner) : base(type, owner)
    {
        zone = null;
        good = 0;
        wanted_good = 0;
        home = 0;
        destination = 0;
        home_base = null;
        destination_base = null;
    }

    public void set_route(uint home, uint destination, int rep)
    {
        this.home = home;
        this.destination = destination;
        home_base = find_base(home, rep);
        destination_base = find_base(destination, rep);
    }

    public void get_route(ref uint home, ref uint destination, ref BaseInfo? home_base, ref BaseInfo? destination_base)
    {
        home = this.home;
        destination = this.destination;
        home_base = this.home_base;
        destination_base = this.destination_base;
    }

    public BaseInfo? find_base(uint @object, int rep)
    {
        uint @base = 0;
        ObjectType type = OBJ_NONE;

        Pub.SpaceObj.GetType(@object, ref type);
        if ((type & OBJ_JUMP_GATE) != 0)
        {
            uint system = 0;
            uint gate = 0;
            Pub.SpaceObj.GetJumpTarget(@object, ref system, ref gate);

            global::System.Span<uint> ids = stackalloc uint[20];
            uint count = 0;
            Pub.GetBases(system, ids, 20, ref count);

            List<uint> candidates = new(ids.Slice(0, (int)count).ToArray());
            while (candidates.Count > 0 && @base == 0)
            {
                int pick = GameRandom.Next(candidates.Count);
                if (BaseHasFaction(rep, candidates[pick]))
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
            Pub.SpaceObj.GetDockingTarget(@object, ref @base);
        }

        return FindBaseInfo(@base);
    }
}

public partial class MetaBehaviorDef
{
    public MetaBehaviorDef(int type, NpcShip? owner) : base(type, owner)
    {
    }
}

public partial class GotoGuideDef
{
    public GotoGuideDef() : base(MB_GOTO_GUIDE, null)
    {
        priority = 0;
        offset = new Vector(0.0f, 0.0f, 0.0f);
        destination = new Vector(0.0f, 0.0f, 0.0f);
        radius = 0;
        lead = true;
    }

    public override void read(INI_Reader ini)
    {
        target = ini.get_value_string(0);
        float offset_z = ini.get_value_float(3);
        float offset_y = ini.get_value_float(2);
        float offset_x = ini.get_value_float(1);
        offset = new Vector(offset_x, offset_y, offset_z);
        float destination_z = ini.get_value_float(6);
        float destination_y = ini.get_value_float(5);
        float destination_x = ini.get_value_float(4);
        destination = new Vector(destination_x, destination_y, destination_z);
        radius = (float)ini.get_value_int(7);
        if (!ini.is_value_empty(8))
        {
            lead = ini.get_value_bool(8);
        }
        if (!ini.is_value_empty(9))
        {
            if (string.Equals(ini.get_value_string(9), "NORMAL", StringComparison.OrdinalIgnoreCase))
            {
                priority = 1;
            }
            else if (string.Equals(ini.get_value_string(9), "ALWAYS_EXECUTE", StringComparison.OrdinalIgnoreCase))
            {
                priority = 0;
            }
        }
    }
}

public partial class DockGuideDef
{
    public override void read(INI_Reader ini)
    {
        target = ini.get_value_string(0);
        float offset_z = (float)ini.value_num(3);
        float offset_y = (float)ini.value_num(2);
        float offset_x = (float)ini.value_num(1);
        offset = new Vector(offset_x, offset_y, offset_z);
        dock_target = Pub.GetNicknameId(ini.get_value_string(4));
        radius = ini.get_value_float(5);
    }
}

public static partial class Globals
{
    public static int GetMetaBehaviorType(string? name)
    {
        if (string.CompareOrdinal(name, "trade") == 0)
        {
            return MB_TRADE;
        }
        if (string.CompareOrdinal(name, "patrol_path") == 0)
        {
            return MB_PATROL_PATH;
        }
        if (string.CompareOrdinal(name, "nothing") == 0)
        {
            return MB_NOTHING;
        }
        if (string.CompareOrdinal(name, "wander") == 0)
        {
            return MB_WANDER;
        }
        if (string.CompareOrdinal(name, "goto_guide") == 0)
        {
            return MB_GOTO_GUIDE;
        }
        if (string.CompareOrdinal(name, "dock_guide") == 0)
        {
            return MB_DOCK_GUIDE;
        }
        if (string.CompareOrdinal(name, "patrol_guide") == 0)
        {
            return MB_PATROL_GUIDE;
        }
        if (string.CompareOrdinal(name, "") == 0)
        {
            return MB_NONE;
        }
        return MB_NOTHING;
    }

    public static void CreateMetaBehavior(MetaBehaviorInfo? info, RefPtr<MetaBehavior> behavior)
    {
        MetaBehavior? created = null;

        switch (info.type)
        {
            case MB_NOTHING:
                created = new NothingBehavior((MetaBehaviorParams?)info);
                break;

            case MB_TRADE:
                created = new TradeBehavior((MetaBehaviorParams?)info);
                break;

            case MB_PATROL_PATH:
                created = new PatrolBehavior((MetaBehaviorParams?)info);
                break;

            case MB_WANDER:
                created = new WanderBehavior((MetaBehaviorParams?)info);
                break;

            case MB_GOTO_GUIDE:
                created = new GotoGuideBehavior((GotoGuideDef?)info);
                break;

            case MB_DOCK_GUIDE:
                created = new DockGuideBehavior((DockGuideDef?)info);
                break;
        }

        behavior.CopyFrom(created);
        if (behavior.@object != null)
        {
            ((RefCounted)behavior.@object).Release();
        }
    }

    public static void ReadMetaBehaviorDefs(INI_Reader ini, List<MetaBehaviorDef> defs, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname = ini.get_value_string();
            }
            else if (!ini.is_value("system"))
            {
                MetaBehaviorDef def;
                if (string.Equals(ini.get_name_ptr(), "MB_GOTOGUIDE", StringComparison.OrdinalIgnoreCase))
                {
                    def = new GotoGuideDef();
                    def.type = MB_GOTO_GUIDE;
                }
                else if (string.Equals(ini.get_name_ptr(), "MB_DOCKGUIDE", StringComparison.OrdinalIgnoreCase))
                {
                    def = new DockGuideDef();
                    def.type = MB_DOCK_GUIDE;
                }
                else
                {
                    continue;
                }

                def.read_section(ini);
                defs.Add(def);
            }
        }
    }
}
