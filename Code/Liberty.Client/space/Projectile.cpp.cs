
namespace Liberty.Client;
using static Liberty.Client.Projectile_cpp;

public partial class Projectile
{
    public Projectile(uint kind) : base(kind)
    {
        constEffectDelay = -1.0f;
    }

    protected override void Destruct()
    {
        constEffect.release();

        constEffect.Delete();
        base.Destruct();
    }

    public override void on_created()
    {
        base.on_created();

        Archetype_Client.CliProj? cli = (Archetype_Client.CliProj?)CProjectile.cast(((CBase)this).cobject())!.archetype!.cliObj;
        if (!cli!.constEffect.IsEmpty())
        {
            if (cli.constEffectDelay == 0.0f)
            {
                start_const_effect(cli);
            }
            else
            {
                constEffectDelay = cli.constEffectDelay;
            }
        }
    }

    public override void update(float dt)
    {
        if (is_vanished())
        {
            return;
        }

        base.update(dt);
        if (constEffectDelay >= 0.0f)
        {
            constEffectDelay -= dt;
            if (constEffectDelay <= 0.0f)
            {
                constEffectDelay = -1.0f;
                start_const_effect((Archetype_Client.CliProj?)CProjectile.cast(((CBase)this).cobject())!.archetype!.cliObj);
            }
        }
    }

    public override void explode(in Vector position)
    {
        effects.remove(constEffect);
        base.explode(in position);
    }

    public virtual Transform get_const_effect_transform()
    {
        return Transform.Identity;
    }

    public void update_cobject(float dt)
    {
        if (owner_player() == Space_GetClientID())
        {
            ((CBase)this).cobject()!.update(dt, CObject.UPDATE_DEFAULT);
        }
        else if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            ((CBase)this).cobject()!.update(dt, CObject.UPDATE_DUMB);
        }
    }

    public void find_zone_once()
    {
        if (zoneTimer == 0.0f)
        {
            zone = StarSys_FindZone(get_position(), ref zoneImmersion, null);
            zoneTimer = 1.0f;
        }
    }
}

internal static partial class Projectile_cpp
{
}
