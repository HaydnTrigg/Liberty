
namespace Liberty.Game.Server;
using static Liberty.Game.Server.ServerFuse_cpp;

public partial class ServerFuse
{
    public bool Read(INI_Reader ini)
    {
        if (!ReadFuseValues(ini))
        {
            return false;
        }

        while (ini.read_header())
        {
            ServerFuseAction? action;
            if (ini.is_header("ignite_fuse"))
            {
                action = new IgniteFuseAction();
            }
            else if (ini.is_header("destroy_root"))
            {
                destroyRoot = true;
                action = new DestroyRootAction();
            }
            else if (ini.is_header("damage_root"))
            {
                action = new DamageRootAction();
            }
            else if (ini.is_header("destroy_group"))
            {
                action = new DestroyGroupAction();
            }
            else if (ini.is_header("damage_group"))
            {
                action = new DamageGroupAction();
            }
            else if (ini.is_header("destroy_hp_attachment"))
            {
                action = new DestroyHardpointAttachmentAction();
            }
            else if (ini.is_header("damage_hp_attachment"))
            {
                action = new DamageHardpointAttachmentAction();
            }
            else if (ini.is_header("impulse"))
            {
                action = new ImpulseAction();
            }
            else if (ini.is_header("tumble"))
            {
                action = new TumbleAction();
            }
            else if (ini.is_header("make_invincible"))
            {
                action = new MakeInvincibleAction();
            }
            else if (ini.is_header("dump_cargo"))
            {
                action = new DumpCargoAction();
            }
            else if (ini.is_header("fuse"))
            {
                break;
            }
            else
            {
                continue;
            }

            if (action.Read(ini))
            {
                actions.insert(new StdPair<float, FuseAction?>(action.GetTriggerTime(), action));
                if (action.ShouldRandomize())
                {
                    randomize = true;
                }
            }
        }
        return true;
    }

    public void SetOwner(EqObj? @object)
    {
        owner = @object;
        foreach (ref StdPair<float, FuseAction?> entry in actions)
        {
            ((ServerFuseAction)entry.second).owner = @object;
        }
    }
}

public partial class ServerFuseDB
{
    public static StdMap<uint, ServerFuse?> GetFuses()
    {
        return db.fuses;
    }

    public static void Load()
    {
        foreach (string file in m_FuseINIFiles)
        {
            db.LoadFile(file);
        }
    }

    public new static void Shutdown()
    {
        foreach (ref StdPair<uint, ServerFuse?> entry in db.fuses)
        {
            entry.second?.Delete();
        }
        db.fuses.clear();
    }

    internal void LoadFile(string? file)
    {
        using INI_Reader ini = new INI_Reader();
        if (!ini.open(file, false))
        {
            return;
        }

        ini.read_header();
        while (!ini.is_end())
        {
            if (!ini.is_header("fuse"))
            {
                ini.read_header();
                continue;
            }

            ServerFuse fuse = new ServerFuse();
            if (fuse.Read(ini) && fuses.find(fuse.Name().id) == fuses.end())
            {
                fuses[fuse.Name().id] = fuse;
            }
            else
            {
                fuse.Delete();
            }
        }
    }
}

internal static partial class ServerFuse_cpp
{
}
