
namespace Liberty.Client;
using static Liberty.Client.CliFuse_cpp;

public partial class ClientFuse
{
    public bool Read(INI_Reader ini)
    {
        if (!ReadFuseValues(ini))
        {
            return false;
        }

        while (ini.read_header())
        {
            ClientFuseAction? action;
            if (ini.is_header("start_explosion"))
            {
                action = new StartExplosionAction();
            }
            else if (ini.is_header("start_cam_particles"))
            {
                action = new StartCameraParticlesAction();
            }
            else if (ini.is_header("start_effect"))
            {
                action = new StartEffectAction();
            }
            else if (ini.is_header("impulse"))
            {
                action = new ClientImpulseAction();
            }
            else if (ini.is_header("ignite_fuse"))
            {
                action = new ClientIgniteFuseAction();
            }
            else if (ini.is_header("fuse"))
            {
                break;
            }
            else
            {
                continue;
            }

            if (!action.Read(ini))
            {
                action.Delete();
                return false;
            }

            actions.insert(new StdPair<float, FuseAction?>(action.GetTriggerTime(), action));
            if (action.ShouldRandomize())
            {
                randomize = true;
            }
        }
        return true;
    }

    public void SetOwner(EquippedObj? @object)
    {
        owner = @object;
        foreach (ref StdPair<float, FuseAction?> entry in actions)
        {
            ((ClientFuseAction)entry.second!).owner = @object;
        }
    }
}

public partial class ClientFuseDB
{
    public static StdMap<uint, ClientFuse?> GetFuses()
    {
        return db.fuses;
    }

    public new static void Shutdown()
    {
        foreach (ref StdPair<uint, ClientFuse?> entry in db.fuses)
        {
            entry.second?.Delete();
        }
        db.fuses.clear();
    }

    public static void Load()
    {
        foreach (string file in m_FuseINIFiles)
        {
            db.LoadFile(file);
        }
    }

    protected void LoadFile(string? file)
    {
        using INI_Reader ini = new INI_Reader();
        if (!ini.open(file, false))
        {
            return;
        }

        ini.read_header();
        while (!ini.is_end())
        {
            if (ini.is_header("fuse"))
            {
                ClientFuse fuse = new ClientFuse();
                if (fuse.Read(ini) && fuses.find(fuse.Name().id) == fuses.end())
                {
                    fuses.insert(new StdPair<uint, ClientFuse?>(fuse.Name().id, fuse));
                }
                else
                {
                    fuse.Delete();
                }
            }
            else
            {
                ini.read_header();
            }
        }
    }
}

internal static partial class CliFuse_cpp
{
}
