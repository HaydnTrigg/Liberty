
using System.Collections.Generic;
namespace Liberty.Client;

public partial class ScriptHandle
{
    public ScriptHandle()
    {
        handle = -1;
    }

    protected virtual void Destruct()
    {
        release();
    }

    public void Delete() => Destruct();

    public void create(Liberty.Engine.Scene.Animation.ScriptSet? scripts, int root, string? name)
    {
        handle = EngineHost.Anim.CreateScriptInstance(scripts, root, name);
    }

    public void release()
    {
        if (handle != -1)
        {
            EngineHost.Anim.ScriptStop(handle);
            EngineHost.Anim.ReleaseScriptInstance(handle);
            handle = -1;
        }
    }

    public int handle;
}

public partial class CliLauncher : ClientEquip
{
    public CELauncher? launcher()
    {
        return (CELauncher?)equip;
    }

    public Archetype_Client.CliEQLauncher? cliarch()
    {
        if (equip != null && equip.EquipArch() != null)
        {
            return (Archetype_Client.CliEQLauncher?)equip.EquipArch()!.cliObj;
        }
        return null;
    }

    public Archetype.Projectile? projarch()
    {
        return equip != null ? launcher()!.ProjectileArch() : null;
    }

    public Archetype_Client.CliProj? cliproj()
    {
        Archetype.Projectile? arch = projarch();
        return arch != null ? (Archetype_Client.CliProj?)arch.cliObj : null;
    }

    public ScriptHandle script = new();
    public Archetype_Client.ISound? dryFireSound;
    public Archetype_Client.ISound? oneShotSound;
    public Sound.Source? source;
    public EffectArch? constEffect;
    public new Archetype.Explosion? explosion;
    public List<ParticleEffect> flashes = [];
    public EffectArch? sparksArch;
    public EffectInstance sparks = new();
}

public partial class CliMineDropper : CliLauncher
{
}

public partial class CliCounterMeasureDropper : CliLauncher
{
}

public partial class CliGun : CliLauncher
{
    public CEGun? gun()
    {
        return (CEGun?)equip;
    }

    public new Archetype_Client.CliEQGun? cliarch()
    {
        return (Archetype_Client.CliEQGun?)equip!.EquipArch()!.cliObj;
    }

    public Archetype.Munition? munition()
    {
        return equip != null ? gun()!.MunitionArch() : null;
    }

    public Sound.Source? turretSound;
}
