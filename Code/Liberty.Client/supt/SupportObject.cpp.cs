using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Liberty.Client;
using static Liberty.Client.SupportObject_cpp;

public partial class SupportObject
{
    public static void clear_all()
    {
        Objects().Clear();
    }

    public static LinkedList<SupportObject?>? all()
    {
        return Objects();
    }

    public SupportObject(RoomObject? room)
    {
        this.room = room;
        Objects().AddLast(this);
    }

    protected virtual void Destruct()
    {
        foreach (ref MaterialLibEntry? material in CollectionsMarshal.AsSpan(materials))
        {
            MaterialLib_Release(ref material);
        }
        materials.Clear();
        Objects().Remove(this);
    }

    public void Delete() => Destruct();

    public global::Liberty.Engine.Thorn.LightRgb? get_ambient_color()
    {
        return scene?.ambient;
    }

    public static void apply_lods(Archetype_Client.CliRoot? root, int instance)
    {
        if (instance != -1)
        {
            root!.ApplyLodsTo(instance, null);
        }
    }
}

internal static partial class SupportObject_cpp
{
    internal static LinkedList<SupportObject?>? Objects_objects;

    internal static LinkedList<SupportObject?> Objects()
    {
        Objects_objects ??= new LinkedList<SupportObject?>();
        return Objects_objects;
    }
}
