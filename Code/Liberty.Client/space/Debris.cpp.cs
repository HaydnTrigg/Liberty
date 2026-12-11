
using System.Collections.Generic;
using System;
namespace Liberty.Client;
using static Liberty.Client.Debris_cpp;

public partial class Debris : GameObject
{
    public Debris() : base((uint)OBJDB_OBJECT)
    {
        debrisExplosion = null;
        lifetime = 0.0f;
        visible = true;
    }

    protected override void Destruct()
    {
        if (debrisExplosion != null)
        {
            Explosion_Release(debrisExplosion);
        }
        base.Destruct();
    }

    public override int get_type(ref ObjectType type)
    {
        type = OBJ_DEBRIS;
        return 0;
    }

    public override void make_cobject(Archetype.Root? arch)
    {
        create_cobject(CObject.Class.COBJECT_MASK, arch);
        CBase_state.cobj.open(arch);
    }

    public override bool find_cobject(uint id)
    {
        return false;
    }

    public override ObjectLod get_lod(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod? forced)
    {
        ObjectLod lod = base.get_lod(camera, forced);
        if (lod.visibility < (int)global::Liberty.Engine.Cameras.Visibility.PartiallyVisible || lod.level >= 2)
        {
            visible = false;
        }
        return lod;
    }

    public override void explode(Vector? position)
    {
        if (debrisExplosion != null)
        {
            Vector pos = position ?? get_position();
            actions.add(Explosion_CreateAction(debrisExplosion, this, pos));
        }
        else
        {
            base.explode(position);
        }
    }

    public int deathMethod;
    public float lifetimeMin;
    public float lifetimeMax;
    public Archetype.Explosion? debrisExplosion;
    public float lifetime;
    public bool visible;
}

public partial class Debris
{
    public void init(DebrisArch? type)
    {
        base.on_created();

        deathMethod = type.deathMethod;
        lifetimeMin = type.lifetimeMin;
        lifetimeMax = type.lifetimeMax;

        debrisExplosion = null;
        if (!type.explosion.IsEmpty())
        {
            debrisExplosion = Archetype.GetExplosion(type.explosion);
            if (debrisExplosion != null)
            {
                Explosion_AddRef(debrisExplosion);
            }
        }

        lifetime = RandRange(lifetimeMin, lifetimeMax);

        if (!type.trail.IsEmpty())
        {
            Vector center = CBase_state.cobj.physical != null ? CBase_state.cobj.get_center_of_mass() : get_position();
            Transform transform = new Transform(LookMatrix(get_velocity()), center);
            transform = get_transform().Inverse() * transform;
            basicEffectFactory.create(type.trail, this, get_index(), transform, null);
        }

        if (CBase_state.cobj.physical != null)
        {
            float linear = type.linearDrag / CBase_state.cobj.get_mass();
            Vector inertia = CBase_state.cobj.get_moment_of_inertia();
            PhySys.SetDamping(CBase_state.cobj, linear, new Vector(type.angularDrag.X / inertia.X, type.angularDrag.Y / inertia.Y,
                type.angularDrag.Z / inertia.Z));
        }

        zone = StarSys_FindZone(get_position(), out zoneImmersion, null);
    }

    public override void update(float dt)
    {
        CBase_state.cobj.update(dt, UpdateFlags.DEFAULT);
        base.update(dt);

        if (lifetime > 0.0f)
        {
            lifetime -= dt;
            if (deathMethod == DebrisArch.VANISHING && !visible && lifetimeMax - lifetime > lifetimeMin)
            {
                lifetime = 0.0f;
            }
            if (lifetime <= 0.0f)
            {
                if (deathMethod == DebrisArch.EXPLODING)
                {
                    explode(null);
                }
                else if (deathMethod == DebrisArch.VANISHING)
                {
                    set_vanished(true);
                }
            }
        }
    }
}

public static partial class Globals
{
    public static GameObject? Debris_Create(CObject? part, DebrisArch? type)
    {
        Debris debris = new Debris();
        ((CBase)debris).cobject(part);
        debris.init(type);
        ObjDB_Add(debris, false);
        return debris;
    }

    public static GameObject? Debris_Create(Archetype.Root? arch, DebrisArch? type, in Vector position)
    {
        Debris debris = new Debris();
        arch.load();
        arch.cliObj.load();
        debris.make_cobject(arch);
        arch.Release();

        CObject? cobj = CObject.cast(debris);
        cobj.set_position(position);

        PhySys.CreateParms parms = new PhySys.CreateParms();
        parms.mass = 1.0f;
        parms.system = StarSys_GetSystem();
        PhySys.BuildIVP_Real(cobj, parms);

        debris.init(type);
        ObjDB_Add(debris, false);
        return debris;
    }

    public static DebrisArch? Debris_FindArch(uint id)
    {
        return debrisArchs.GetValueOrDefault(id);
    }

    public static DebrisArch? Debris_DefaultArch()
    {
        return defaultArch;
    }

    public static void Debris_Load(string? file, bool quiet)
    {
        INI_Reader ini = new INI_Reader();
        if (ini.open(file))
        {
            while (ini.read_header())
            {
                if (ini.is_header("Debris"))
                {
                    ReadArch(ini, quiet);
                }
            }
        }
        else
        {
            GameLog.Warning($"Lancer/space/Debris.cpp(318) : *** WARNING: Failed to open debris file[{file}].");
        }

    }

    public static void Debris_Shutdown()
    {
        debrisArchs.Clear();
    }

    public static void CensusDebris(CensusWriter census)
    {
        census.section("client.debris");
        foreach ((uint id, DebrisArch arch) in debrisArchs)
        {
            using CensusScope scope = new CensusScope(census, $"debris 0x{id:x8}");
            census.real("lifetime_min", arch.lifetimeMin);
            census.real("lifetime_max", arch.lifetimeMax);
            census.integer("death_method", arch.deathMethod);
            census.hex("explosion", arch.explosion.id);
            census.hex("trail", arch.trail.id);
            census.real("linear_drag", arch.linearDrag);
            census.vector("angular_drag", arch.angularDrag);
        }
        using CensusScope scope2 = new CensusScope(census, "debris");
        census.integer("count", debrisArchs.Count);
    }
}

internal static partial class Debris_cpp
{
    internal static SortedDictionary<uint, DebrisArch> debrisArchs = [];
    internal static DebrisArch defaultArch = new();

    internal static void ReadArch(INI_Reader ini, bool quiet)
    {
        DebrisArch arch = new DebrisArch();
        ID_String nickname = new ID_String();

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("trail"))
            {
                arch.trail = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("lifetime"))
            {
                arch.lifetimeMin = ini.get_value_float(0);
                if (!ini.is_value_empty(1))
                {
                    float lifetimeMax = ini.get_value_float(1);
                    arch.lifetimeMax = arch.lifetimeMin < lifetimeMax ? lifetimeMax : arch.lifetimeMin;
                }
                else
                {
                    arch.lifetimeMax = arch.lifetimeMin;
                }
            }
            else if (ini.is_value("explosion"))
            {
                arch.explosion = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("death_method"))
            {
                string method = ini.get_value_string() ?? "";
                if (string.Equals(method, "exploding", StringComparison.OrdinalIgnoreCase))
                {
                    arch.deathMethod = DebrisArch.EXPLODING;
                }
                else if (string.Equals(method, "vanishing", StringComparison.OrdinalIgnoreCase))
                {
                    arch.deathMethod = DebrisArch.VANISHING;
                }
            }
            else if (ini.is_value("linear_drag"))
            {
                arch.linearDrag = ini.get_value_float(0);
            }
            else if (ini.is_value("angular_drag"))
            {
                float z = ini.get_value_float(2);
                float y = ini.get_value_float(1);
                float x = ini.get_value_float(0);
                arch.angularDrag = new Vector(x, y, z);
            }
        }

        if (nickname.IsEmpty())
        {
            return;
        }

        if (!debrisArchs.TryAdd(nickname.id, arch))
        {
            if (!quiet)
            {
                GameLog.Warning($"Lancer/space/Debris.cpp(294) : *** WARNING: Duplicate [Debris] name({nickname.get_string()}).  First kept, second ignored!");
            }
        }
    }
}
