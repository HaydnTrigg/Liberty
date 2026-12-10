global using static Liberty.Physics.ivp_betterdebugmanager;
global using static Liberty.Physics.IVP_DEBUG_CLASS;

namespace Liberty.Physics;

public enum IVP_DEBUG_CLASS
{
	IVP_DM_DUMMY,
	IVP_DM_SURBUILD_POINTSOUP,
	IVP_DM_SURBUILD_HALFSPACESOUP,
	IVP_DM_SURBUILD_LEDGESOUP,
	IVP_DM_SURBUILD_Q12,
	IVP_DM_CONVEX_DECOMPOSITOR,
	IVP_DM_QHULL,
	IVP_DM_GEOMPACK_LEVEL1,
	IVP_DM_GEOMPACK_LEVEL2,
	IVP_DM_GEOMPACK_LEVEL3,
	IVP_DM_CLUSTERING_SHORTRANGE_VISUALIZER,
	IVP_DEBUG_IPION_ERROR_MSG = 1024,
	IVP_DEBUG_MAX_N_CLASSES = 2048,
}

public partial class IVP_BetterDebugmanager
{
	internal int initialized;
	internal int[] flag_list = new int[(int)IVP_DEBUG_MAX_N_CLASSES];
}
