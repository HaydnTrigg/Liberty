global using static Liberty.Physics.qhull_merge;
global using static Liberty.Physics.mergeType;

namespace Liberty.Physics;

public enum mergeType
{
	MRGcoplanar,
	MRGanglecoplanar,
	MRGconcave,
	MRGflip,
	MRGridge,
	MRGdegen,
	MRGredundant,
}

public sealed class mergeT
{
	public realT angle;
	public facetT? facet1;
	public facetT? facet2;
	public mergeType type;
}

public static partial class qhull_merge
{
	public const double qh_ANGLEdegen = 5.0;

	public const double qh_ANGLEconcave = 1.5;

	public const boolT qh_MERGEapex = True;

}
