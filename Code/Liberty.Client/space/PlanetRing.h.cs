
namespace Liberty.Client;

public abstract partial class IPlanetRing : Universe.IZoneImmersion
{
    public abstract void load(string? file, string? zone);

    public abstract void unload();

    public abstract void update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt);

    public abstract void draw_piece(global::Liberty.Engine.Cameras.IRenderCamera? camera, int piece);

    public abstract void draw_clouds(global::Liberty.Engine.Cameras.IRenderCamera? camera);

    public abstract int get_piece_count();

    public abstract ref Vector get_piece_position(int piece);

    public abstract float get_piece_radius(int piece);

    public abstract float get_fade();

    public abstract Universe.IZone? get_zone();

    public abstract float get_sphere(ref Vector center);

    public abstract void set_intensity(float intensity);

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}
