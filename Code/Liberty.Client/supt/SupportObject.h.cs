
namespace Liberty.Client;

public abstract partial class SupportObject
{
    public virtual bool unknown04()
    {
        return false;
    }

    public virtual bool is_ambient_lit()
    {
        return ambient_lit;
    }

    public virtual void set_floor_height(float height)
    {
        floor_height = height;
    }

    public virtual float get_floor_height()
    {
        return floor_height;
    }

    public abstract void update(double dt);

    public virtual int get_instance()
    {
        return -1;
    }

    public virtual void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
    }

    public virtual void draw_lights(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
    }

    public virtual void draw_effects(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
    }

    public virtual void on_hotspot_enter(int id, global::Liberty.Platform.Interop.Point? point)
    {
    }

    public virtual void on_hotspot_leave(int id, global::Liberty.Platform.Interop.Point? point)
    {
    }

    public virtual void on_hotspot_click(int id, global::Liberty.Platform.Interop.Point? point)
    {
    }

    public void set_ambient_lit(bool value)
    {
        ambient_lit = value;
    }

    public void set_lit(bool value)
    {
        lit = value;
    }

    public void set_fog(bool value)
    {
        fog = value;
    }

    public void set_render_type(uint type)
    {
        render_type = type;
    }

    public void set_light_group(byte group)
    {
        light_group = group;
    }

    public void set_sort_group(sbyte group)
    {
        sort_group = group;
    }

    public void set_envmap(bool value)
    {
        envmap = value;
    }

    public void set_running_lights(bool value)
    {
        running_lights = value;
    }

    public uint get_render_type()
    {
        return render_type;
    }

    public sbyte get_sort_group()
    {
        return sort_group;
    }

    public bool skip_update = false;
    public RoomObject? room;
    public Thorn_Scene? scene;
    public bool ambient_lit = true;
    public bool lit = true;
    public bool fog = true;
    public bool envmap = false;
    public bool running_lights = false;
    public byte light_group = 0;
    public sbyte sort_group = 0;
    public uint render_type = 0;
    public float floor_height = 0.0f;
    public StdVector<MaterialLibEntry?> materials = new();
}
