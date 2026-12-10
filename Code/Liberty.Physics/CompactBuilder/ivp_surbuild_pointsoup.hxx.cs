namespace Liberty.Physics;

public unsafe partial class IVP_SurMan_PS_Plane
{
	public IVP_U_Point base_point;
	public IVP_U_Vector_Ptr<IVP_U_Point> points = new IVP_U_Vector_Ptr<IVP_U_Point>();
}

public static unsafe partial class IVP_SurfaceBuilder_Pointsoup
{
	internal static IVP_Compact_Ledge* single_tri_ledge;

}
