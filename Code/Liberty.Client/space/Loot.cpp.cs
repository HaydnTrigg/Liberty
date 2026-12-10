
namespace Liberty.Client;
using static Liberty.Client.Loot_cpp;

public partial class Loot
{
    public Loot() : base((uint)OBJDB_LOOT)
    {
        tractoredExplosion = null;
    }

    protected override void Destruct()
    {
        if (tractoredExplosion != null)
        {
            Explosion_Release(tractoredExplosion);
        }

        base.Destruct();
    }

    public override void make_cobject(Archetype.Root? arch)
    {
        create_cobject(CObject.Class.CLOOT_OBJECT, arch);
        CLoot.cast(((CBase)this).cobject())!.open(arch);
    }

    public override bool find_cobject(uint id)
    {
        ((CBase)this).cobject(CObject.Find(id, CObject.Class.CLOOT_OBJECT));
        ((CBase)this).advise(true);
        return ((CBase)this).cobject() != null;
    }

    public override void on_created()
    {
        base.on_created();

        Archetype.Equipment? arch = (Archetype.Equipment?)CLoot.cast(((CBase)this).cobject())!.get_archetype();
        ref readonly ID_String name = ref arch!.tractoredExplosion;
        if (!name.IsEmpty())
        {
            tractoredExplosion = Archetype.GetExplosion(name);
            if (tractoredExplosion != null)
            {
                Explosion_AddRef(tractoredExplosion);
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Archtype(%s) tractored_explosion(%s) not found.",
                    "Lancer/space/Loot.cpp", 66, CBase_state.cobj!.get_archetype()!.archID.get_string(), name.get_string());
            }
        }

        zone = StarSys_FindZone(get_position(), ref zoneImmersion, null);
    }

    public override void update(float dt)
    {
        base.update(dt);

        if (owner_player() == Space_GetClientID())
        {
            CLoot.cast(((CBase)this).cobject())!.update(dt, CObject.UPDATE_DEFAULT);
        }
        else if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            CLoot.cast(((CBase)this).cobject())!.update(dt, CObject.UPDATE_DUMB);
        }
    }

    public override void apply_damage(DamageList? damage)
    {
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            return;
        }

        CLoot? loot = CLoot.cast(((CBase)this).cobject());
        foreach (ref DamageEntry entry in damage!.damageEntries)
        {
            if (entry.subObj == SUBOBJ_ID_ROOT)
            {
                loot!.set_hit_pts(entry.health);
            }
            else if (entry.health > 0.0f)
            {
                loot!.set_contents_hit_pts(entry.health);
            }
            else
            {
                loot!.set_units(loot.get_units() - 1);
                loot.set_contents_hit_pts(loot.contents_arch()!.hitPoints);
            }
        }
    }

    public override void destroy(DestroyType type)
    {
        if (type != DestroyType.TRACTORED)
        {
            base.destroy(type);
        }
        else if (tractoredExplosion != null)
        {
            actions.add(Explosion_CreateAction(tractoredExplosion, this, get_position()));
        }
        else
        {
            set_vanished(true);
        }
    }
}

internal static partial class Loot_cpp
{
}
