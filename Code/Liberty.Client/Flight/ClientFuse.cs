namespace Liberty.Client.Flight;

public class ClientFuse : Fuse
{
    public ClientFuse(in IdString name, float lifetime = -1.0f) : base(name, lifetime)
    {
    }

    public ClientFuse() : this(new IdString(""), -1.0f)
    {
    }

    public new ClientFuse Clone()
    {
        return new ClientFuse(this);
    }

    protected ClientFuse(ClientFuse other) : base(other)
    {
    }

    public bool Read(IniFileReader ini)
    {
        if (!ReadFuseValues(ini))
        {
            return false;
        }

        while (ini.ReadHeader())
        {
            ClientFuseAction? action;
            if (ini.IsHeader("start_explosion"))
            {
                action = new StartExplosionAction();
            }
            else if (ini.IsHeader("start_cam_particles"))
            {
                action = new StartCameraParticlesAction();
            }
            else if (ini.IsHeader("start_effect"))
            {
                action = new StartEffectAction();
            }
            else if (ini.IsHeader("impulse"))
            {
                action = new ClientImpulseAction();
            }
            else if (ini.IsHeader("ignite_fuse"))
            {
                action = new ClientIgniteFuseAction();
            }
            else if (ini.IsHeader("fuse"))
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
                Randomize = true;
            }
        }
        return true;
    }

    public void SetOwner(ClientEquippedObject? owner)
    {
        foreach ((float _, FuseAction action) in Actions)
        {
            ((ClientFuseAction)action).Owner = owner;
        }
    }
}
