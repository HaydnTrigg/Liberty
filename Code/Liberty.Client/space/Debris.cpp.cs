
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

    public override int get_type(ref uint type)
    {
        type = OBJ_DEBRIS;
        return 0;
    }

    public override void make_cobject(Archetype.Root? arch)
    {
        create_cobject(CObject.Class.COBJECT_MASK, arch);
        CBase_state.cobj.open(arch);
    }

    public override bool find_cobject(uint arg0)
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

    public override void explode(in Vector position)
    {
        if (debrisExplosion != null)
        {
            Vector pos = !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in position) ? position : get_position();
            actions.add(Explosion_CreateAction(debrisExplosion, this, pos));
        }
        else
        {
            base.explode(in position);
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

        zone = StarSys_FindZone(get_position(), ref zoneImmersion, null);
    }

    public override void update(float dt)
    {
        CBase_state.cobj.update(dt, CObject.UPDATE_DEFAULT);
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
                    explode(in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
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
        ((CBase)debris).advise(true);
        debris.init(type);
        ObjDB_Add(debris, false);
        return debris;
    }

    public static GameObject? Debris_Create(Archetype.Root? arch, DebrisArch? type, in Vector position)
    {
        Debris debris = new Debris();
        arch.load();
        arch.cliObj.load(true);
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
        StdMap<uint, DebrisArch>.Iterator it = debrisArchs.find(id);
        return it != debrisArchs.end() ? it.Value.second : null;
    }

    public static DebrisArch? Debris_DefaultArch()
    {
        return defaultArch;
    }

    public static int Debris_Load(string? file, bool quiet)
    {
        int count = debrisArchs.size();

        using INI_Reader ini = new INI_Reader();
        if (ini.open(file, false))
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
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Failed to open debris file[%s].",
                "Lancer/space/Debris.cpp", 318, file);
        }

        return debrisArchs.size() - count;
    }

    public static void Debris_Shutdown()
    {
        debrisArchs.clear();
    }

    public static void CensusDebris(CensusWriter census)
    {
        census.section("client.debris");
        foreach (ref var e in debrisArchs)
        {
            var id = e.first;
            var arch = e.second;
            using CensusScope scope = new CensusScope(census, "debris 0x%08x", id);
            census.real("lifetime_min", arch.lifetimeMin);
            census.real("lifetime_max", arch.lifetimeMax);
            census.integer("death_method", arch.deathMethod);
            census.hex("explosion", arch.explosion.id);
            census.hex("trail", arch.trail.id);
            census.real("linear_drag", arch.linearDrag);
            census.vector("angular_drag", arch.angularDrag);
        }
        using CensusScope scope2 = new CensusScope(census, "debris");
        census.integer("count", (long)debrisArchs.size());
    }
}

internal static partial class Debris_cpp
{
    internal static StdMap<uint, DebrisArch> debrisArchs = new(() => new DebrisArch());
    internal static DebrisArch defaultArch = new();

    internal static bool ReadArch(INI_Reader ini, bool quiet)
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
                string method = Text.Fit(ini.get_value_string() ?? "", 15);
                if (CRuntime.StrICmp(method, "exploding") == 0)
                {
                    arch.deathMethod = DebrisArch.EXPLODING;
                }
                else if (CRuntime.StrICmp(method, "vanishing") == 0)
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
            return false;
        }

        if (!debrisArchs.emplace(nickname.id, arch).second)
        {
            if (!quiet)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Duplicate [Debris] name(%s).  First kept, second ignored!",
                    "Lancer/space/Debris.cpp", 294, nickname.get_string());
            }
            return false;
        }
        return true;
    }
}
