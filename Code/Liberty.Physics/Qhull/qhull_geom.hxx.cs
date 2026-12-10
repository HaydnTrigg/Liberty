global using static Liberty.Physics.qhull_geom;

namespace Liberty.Physics;

public static partial class qhull_geom
{
	public static realT fabs_(realT a) => (((a) < 0) ? -(a) : (a));
	public static int fabs_(int a) => (((a) < 0) ? -(a) : (a));

	public static realT fmax_(realT a, realT b) => ((a) < (b) ? (b) : (a));
	public static int fmax_(int a, int b) => ((a) < (b) ? (b) : (a));

	public static realT fmin_(realT a, realT b) => ((a) > (b) ? (b) : (a));
	public static int fmin_(int a, int b) => ((a) > (b) ? (b) : (a));

	public static realT det2_(realT a1, realT a2, realT b1, realT b2) => ((a1) * (b2) - (a2) * (b1));

	public static realT det3_(realT a1, realT a2, realT a3, realT b1, realT b2, realT b3, realT c1, realT c2, realT c3) =>
		((a1) * det2_(b2, b3, c2, c3)
		- (b1) * det2_(a2, a3, c2, c3) + (c1) * det2_(a2, a3, b2, b3));
}
