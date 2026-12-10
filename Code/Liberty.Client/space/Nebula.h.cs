
namespace Liberty.Client;

public abstract partial class INebula
{
    public abstract void load(string? file, string? zone);

    public abstract void unload();

    public abstract void update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt);

    public abstract void draw_fog(global::Liberty.Engine.Cameras.IRenderCamera? camera);

    public abstract void draw_exterior(global::Liberty.Engine.Cameras.IRenderCamera? camera);

    public abstract void draw_interior(global::Liberty.Engine.Cameras.IRenderCamera? camera);

    public abstract void draw_zone_shell(global::Liberty.Engine.Cameras.IRenderCamera? camera);

    public abstract void draw_clouds(global::Liberty.Engine.Cameras.IRenderCamera? camera);

    public abstract float get_immersion(in Vector position);

    public abstract float get_fog_amount();

    public abstract float get_sun_burnthrough_intensity();

    public abstract float get_sun_burnthrough_scaler();

    public abstract Vector get_color();

    public abstract Vector get_fog_color();

    public abstract float get_fog_start();

    public abstract float get_fog_end(in Vector position);

    public abstract float get_fade_distance();

    public abstract float get_far_clip(float farClip);

    public abstract global::Liberty.Client.RGB? get_ambient();

    public abstract Universe.IZone? get_zone();

    public abstract float get_sphere(ref Vector center);

    public abstract void set_detail(float detail);

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}
