namespace Liberty.Game.Server.Space;

public class ServerFuse : Fuse
{
    public ServerFuse(in IdString name, float lifetime = -1.0f) : base(name, lifetime)
    {
        DestroyRoot = false;
    }

    public ServerFuse() : this(new IdString(""), -1.0f)
    {
    }

    public new ServerFuse Clone()
    {
        return new ServerFuse(this);
    }

    protected ServerFuse(ServerFuse other) : base(other)
    {
        DestroyRoot = other.DestroyRoot;
    }

    public bool DestroysRoot()
    {
        return DestroyRoot;
    }

    public bool DestroyRoot;

    public bool Read(IniFileReader ini)
    {
        if (!ReadFuseValues(ini))
        {
            return false;
        }

        while (ini.ReadHeader())
        {
            ServerFuseAction? action;
            if (ini.IsHeader("ignite_fuse"))
            {
                action = new IgniteFuseAction();
            }
            else if (ini.IsHeader("destroy_root"))
            {
                DestroyRoot = true;
                action = new DestroyRootAction();
            }
            else if (ini.IsHeader("damage_root"))
            {
                action = new DamageRootAction();
            }
            else if (ini.IsHeader("destroy_group"))
            {
                action = new DestroyGroupAction();
            }
            else if (ini.IsHeader("damage_group"))
            {
                action = new DamageGroupAction();
            }
            else if (ini.IsHeader("destroy_hp_attachment"))
            {
                action = new DestroyHardpointAttachmentAction();
            }
            else if (ini.IsHeader("damage_hp_attachment"))
            {
                action = new DamageHardpointAttachmentAction();
            }
            else if (ini.IsHeader("impulse"))
            {
                action = new ImpulseAction();
            }
            else if (ini.IsHeader("tumble"))
            {
                action = new TumbleAction();
            }
            else if (ini.IsHeader("make_invincible"))
            {
                action = new MakeInvincibleAction();
            }
            else if (ini.IsHeader("dump_cargo"))
            {
                action = new DumpCargoAction();
            }
            else if (ini.IsHeader("fuse"))
            {
                break;
            }
            else
            {
                continue;
            }

            if (action.Read(ini))
            {
                AddAction(action.GetTriggerTime(), action);
                if (action.ShouldRandomize())
                {
                    Randomize = true;
                }
            }
        }
        return true;
    }

    public void SetOwner(ServerEquippedObject? @object)
    {
        foreach ((float _, FuseAction action) in Actions)
        {
            ((ServerFuseAction)action).Owner = @object;
        }
    }
}
