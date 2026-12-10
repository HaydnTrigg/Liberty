namespace Liberty.Physics;

public unsafe partial class IVP_SurfaceManager_Polygon : IVP_SurfaceManager
{
	protected IVP_Compact_Surface* compact_surface;

	public IVP_Compact_Surface* get_compact_surface() { return this.compact_surface; }
	public IVP_SurfaceManager_Polygon(IVP_Compact_Surface* compact_surface_in) { this.compact_surface = compact_surface_in; }
}
