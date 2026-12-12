namespace Liberty.Client.Flight;

public class ClientIgniteFuseAction : ClientFuseAction
{
    public ClientIgniteFuseAction()
    {
        Loaded = false;
    }

    public override FuseAction? Clone()
    {
        ClientIgniteFuseAction action = new ClientIgniteFuseAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    protected IdString Fuse = new();
    protected bool Loaded;

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (!ReadFuseActionValue(ini) && ini.IsValue("fuse"))
            {
                Fuse = new IdString(ini.GetValueString());
            }
        }
        return true;
    }

    protected virtual void CopyArchetypeProperties(ClientIgniteFuseAction source)
    {
        base.CopyArchetypeProperties(source);
        Fuse = source.Fuse;
    }

    public override int Load()
    {
        if (!Loaded)
        {
            Loaded = true;
            if (ClientFuseDatabase.GetFuses().TryGetValue(Fuse.Id, out ClientFuse? found))
            {
                found.Load();
            }
        }
        return base.Load();
    }

    public override int Unload()
    {
        if (Loaded)
        {
            Loaded = false;
            if (ClientFuseDatabase.GetFuses().TryGetValue(Fuse.Id, out ClientFuse? found))
            {
                found.UnLoad();
            }
        }
        return base.Unload();
    }
}
