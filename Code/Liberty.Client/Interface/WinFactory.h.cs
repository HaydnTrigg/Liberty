
namespace Liberty.Client;

public abstract partial class WinFactory
{
    public WinFactory(string? type)
    {
        next = null;
        name = type!;
        Win3D_AddFactory(this);
    }

    protected virtual void Destruct()
    {
        Win3D_RemoveFactory(this);
    }

    public void Delete() => Destruct();

    public abstract Win3D? create(Win3D? parent, MsgArg param);

    public WinFactory? next;
    public string name { get; set => field = Text.Fit(value, 31); } = "";
}

public partial class WINFACTORY<T> : WinFactory where T : Win3D, new()
{
    public WINFACTORY(string? name) : base(name)
    {
    }

    public override Win3D? create(Win3D? parent, MsgArg param)
    {
        T window = new T();
        window.type = name;
        if (!window.setup(parent, param))
        {
            window.Delete();
            return null;
        }
        return window;
    }
}
