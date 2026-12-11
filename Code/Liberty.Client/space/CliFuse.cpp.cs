
using System.Collections.Generic;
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

            AddAction(action.GetTriggerTime(), action);
            if (action.ShouldRandomize())
            {
                randomize = true;
            }
        }
        return true;
    }

    public void SetOwner(EquippedObj? @object)
    {
        foreach ((float _, FuseAction action) in actions)
        {
            ((ClientFuseAction)action).owner = @object;
        }
    }
}

public partial class ClientFuseDB
{
    public static Dictionary<uint, ClientFuse> GetFuses()
    {
        return db.fuses;
    }

    public new static void Shutdown()
    {
        foreach (ClientFuse fuse in db.fuses.Values)
        {
            fuse.Delete();
        }
        db.fuses.Clear();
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
        INI_Reader ini = new INI_Reader();
        if (!ini.open(file))
        {
            return;
        }

        ini.read_header();
        while (!ini.is_end())
        {
            if (ini.is_header("fuse"))
            {
                ClientFuse fuse = new ClientFuse();
                if (fuse.Read(ini) && !fuses.ContainsKey(fuse.Name().id))
                {
                    fuses.Add(fuse.Name().id, fuse);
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
