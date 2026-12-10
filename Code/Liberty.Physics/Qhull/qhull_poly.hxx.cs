global using static Liberty.Physics.qhull_poly;

namespace Liberty.Physics;

public static partial class qhull_poly
{
	public const int qh_ALGORITHMfault = 0;

	public const int qh_DATAfault = 1;

	public static readonly facetT qh_DUPLICATEridge = new();

	public static readonly facetT qh_MERGEridge = new();
}
