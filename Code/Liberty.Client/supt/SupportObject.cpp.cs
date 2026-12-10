
namespace Liberty.Client;
using static Liberty.Client.SupportObject_cpp;

public partial class SupportObject
{
    public static void clear_all()
    {
        Objects().clear();
    }

    public static StdList<SupportObject?>? all()
    {
        return Objects();
    }

    public SupportObject(RoomObject? room)
    {
        this.room = room;
        Objects().push_back(this);
    }

    protected virtual void Destruct()
    {
        foreach (ref MaterialLibEntry? material in materials)
        {
            MaterialLib_Release(ref material);
        }
        materials.clear();
        Objects().remove(this);
    }

    public void Delete() => Destruct();

    public ref global::Liberty.Engine.Thorn.LightRgb get_ambient_color()
    {
        if (scene != null)
        {
            return ref scene.ambient;
        }
        return ref global::System.Runtime.CompilerServices.Unsafe.NullRef<global::Liberty.Engine.Thorn.LightRgb>();
    }

    public static void apply_lods(Archetype_Client.CliRoot? root, int instance)
    {
        if (instance != -1)
        {
            root!.ApplyLodsTo(instance, null, false);
        }
    }
}

internal static partial class SupportObject_cpp
{
    internal static StdList<SupportObject?>? Objects_objects;

    internal static StdList<SupportObject?> Objects()
    {
        Objects_objects ??= new StdList<SupportObject?>();
        return Objects_objects;
    }
}
