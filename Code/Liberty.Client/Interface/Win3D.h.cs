global using static Liberty.Client.Win3D_h;

namespace Liberty.Client;

public partial class LinkTree<T> where T : LinkTree<T>
{
    public LinkTree()
    {
        parent = null;
        next = null;
        child = null;
    }

    public void link(T? item)
    {
        T? last = null;
        T? node = child;
        while (node != null)
        {
            last = node;
            node = node.next;
        }
        if (last != null)
        {
            last.next = item;
            item!.next = node;
        }
        else
        {
            item!.next = child;
            child = item;
        }
    }

    public void unlink(T? item)
    {
        T? last = null;
        for (T? node = child; node != null; node = node.next)
        {
            if (node == item)
            {
                if (last != null)
                {
                    last.next = node.next;
                }
                else
                {
                    child = node.next;
                }
                return;
            }
            last = node;
        }
    }

    public T? parent;
    public T? next;
    public T? child;
}

public partial class WinEvent
{
    public int key;
    public int type;
}

public partial struct WinKey
{
    public WinKey()
    {
        up = false;
        down = false;
    }

    public bool up;
    public bool down;
}

public partial class Win3D : LinkTree<Win3D>
{
    public Win3D()
    {
        type = null;
        nextCapture = null;
        active = false;
        visible = false;
        closed = false;
        pickable = true;
        zOrder = 0;
        pickOrder = 0;
        layer = 0;
    }

    protected virtual void Destruct()
    {
        on_close_Own();
    }

    public void Delete() => Destruct();

    public virtual WinControl? as_control()
    {
        return null;
    }

    public virtual bool is_descendant_of(Win3D? window)
    {
        if (parent == window)
        {
            return true;
        }
        if (parent != null)
        {
            return parent.is_descendant_of(window);
        }
        return false;
    }

    public virtual bool hit_test(in Vector mouse)
    {
        return false;
    }

    public virtual void move_to(in Vector position)
    {
        move_to_Own(position);
    }

    public void move_to_Own(in Vector position)
    {
        transform.Translation = position;
    }

    public virtual void turn_to(in Matrix3 orientation)
    {
        transform.Orientation = orientation;
    }

    public virtual void place(in Transform transform)
    {
        turn_to(transform.Orientation);
        move_to(transform.Translation);
    }

    public virtual bool setup(Win3D? parent, object? param)
    {
        return setup_Own(parent);
    }

    public bool setup_Own(Win3D? parent)
    {
        Win3D_SetParent(this, parent);
        Win3D_Open(this);
        closed = false;
        active = true;
        visible = true;
        return true;
    }

    public virtual void on_close()
    {
        on_close_Own();
    }

    public void on_close_Own()
    {
        active = false;
        visible = false;
        for (Win3D? window = child; window != null; window = window.next)
        {
            window.on_close();
        }
        Win3D_Close(this);
    }

    public virtual void update()
    {
        update_Own();
    }

    public void update_Own()
    {
        Win3D? window = child;
        while (window != null)
        {
            Win3D? next = window.next;
            if (window.active)
            {
                window.update();
            }
            else
            {
                window.update_disabled();
            }
            window = next;
        }
    }

    public virtual void update_disabled()
    {
        for (Win3D? window = child; window != null; window = window.next)
        {
            if (!window.active)
            {
                window.update_disabled();
            }
        }
    }

    public virtual void on_mouse_over(in Vector mouse)
    {
    }

    public virtual void on_mouse_enter(in Vector mouse)
    {
    }

    public virtual void on_mouse_leave(in Vector mouse)
    {
    }

    public virtual bool on_mouse_wheel()
    {
        return false;
    }

    public virtual bool on_mouse_button(WinEvent? @event)
    {
        if (parent != null)
        {
            return parent.on_mouse_button(@event);
        }
        return false;
    }

    public virtual bool on_key(int key, in WinKey state)
    {
        return false;
    }

    public virtual bool on_char()
    {
        return false;
    }

    public virtual bool handle_command(int command, WinControl? sender, int value)
    {
        return false;
    }

    public virtual int get_pick_order()
    {
        return (int)pickOrder;
    }

    public void show()
    {
        active = true;
        visible = true;
    }

    public void hide()
    {
        active = false;
        visible = false;
    }

    public void set_shown(bool shown)
    {
        if (shown)
        {
            show();
        }
        else
        {
            hide();
        }
    }

    public string? type;
    public string name = "";
    public Win3D? nextCapture;
    public Transform transform = Transform.Identity;
    public bool active;
    public bool visible;
    public bool closed;
    public bool pickable;
    public uint zOrder;
    public uint pickOrder;
    public uint layer;
}

public static partial class Globals
{
    public static int win3DModalCount = 0;
    public static bool neuroNetDialogOpen = false;
    public static EngineCamera interfaceCamera = new();

    public static void Win3D_Destroy(Win3D? window)
    {
        if (window != null)
        {
            Win3D? child = window.child;
            while (child != null)
            {
                Win3D? next = child.next;
                Win3D_Destroy(child);
                child = next;
            }
            window.on_close();
            window.Delete();
        }
    }
}

public static partial class Win3D_h
{
    public const int WINEVENT_RELEASED = 1;
    public const int WINEVENT_PRESSED = 2;
    public const int WINEVENT_DOUBLE_CLICKED = 3;
    public const int WIN_COMMAND_SHOW = 0xEF01;
    public const int WIN_COMMAND_HIDE = 0xEF02;
}
