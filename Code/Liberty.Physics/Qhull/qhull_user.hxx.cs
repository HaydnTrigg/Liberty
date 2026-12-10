global using realT = double;
global using coordT = double;
global using pointT = double;
global using flagT = uint;
global using boolT = uint;
global using static Liberty.Physics.qhull_user;

namespace Liberty.Physics;

public static partial class qhull_user
{
	public const double REALmax = double.MaxValue;
	public const double REALmin = 2.2250738585072014e-308;
	public const double REALepsilon = 2.2204460492503131e-016;

	public const int qh_CPUclock = 1;

	public const realT qh_RANDOMmax = (realT)2147483646U;
	public static int qh_RANDOMint => qhull_geom.qh_rand();
	public static void qh_RANDOMseed_(int seed) { qhull_geom.qh_srand(seed); }

	public const int qh_ORIENTclock = 0;
	public const int qh_HASHfactor = 2;
	public static int qh_MEMalign => sizeof(realT) < System.IntPtr.Size ? System.IntPtr.Size : sizeof(realT);
	public const int qh_MEMbufsize = 0x10000;
	public const int qh_MEMinitbuf = 0x20000;
	public const int qh_MAXoutside = 1;
	public const int qh_DIM = 3;
	public const int qh_BESTcentrum = 20;
	public const int qh_BESTcentrum2 = 2;
	public const int qh_BESTnonconvex = 15;
	public const int qh_MAXnewcentrum = 5;
	public static realT qh_DISToutside => qhull_geom.fmax_(4 * qhull.qh.MINoutside, 2 * qhull.qh.max_outside);
	public const int qh_RATIOnearinside = 5;
	public const int qh_USEfindbestnew = 50;
	public const int qh_WIDEcoplanar = 6;
	public const double qh_MAXnarrow = -0.98;
}
