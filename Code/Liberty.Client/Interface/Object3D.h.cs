
namespace Liberty.Client;

public partial class ObjectColor : global::Liberty.Rendering.Materials.IAppearanceColor
{
    public global::Liberty.Rendering.Materials.AppearanceColor AppearanceColor =>
        new(new global::System.Numerics.Vector4(r, g, b, unknown0C), alpha);

    public ObjectColor()
    {
        r = 1.0f;
        g = 1.0f;
        b = 1.0f;
        unknown0C = 1.0f;
        alpha = 1.0f;
    }

    public float r;
    public float g;
    public float b;
    public float unknown0C;
    public float alpha;
}

public partial class Object3D : ObjectHandle
{
    public Object3D()
    {
        anim = null;
    }

    public int get_instance()
    {
        return instance;
    }

    public void create_colored(int archetype)
    {
        if (create(archetype))
            CompoundInstanceAnalyze(instance, set_part_color, color);
    }

    public void destroy()
    {
        if (instance != -1)
            release();
        Delete();
        return;
    }

    public void set_color(in RGBA c)
    {
        color.r = c.r * (1.0f / 255.0f);
        color.g = c.g * (1.0f / 255.0f);
        color.b = c.b * (1.0f / 255.0f);
        color.alpha = c.a * (1.0f / 255.0f);
    }

    public Liberty.Engine.Scene.Animation.ScriptSet? anim;
    public ObjectColor color = new();
}
