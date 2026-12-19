using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class HullManagerBase : HullManagerBaseGradient
{
	internal MinList SortedSynapses;

	public HullManagerBase()
	{
		SortedSynapses = new MinList(8);
		Gradient = CenterGradient = 0.0f;
		HullValueAtLastUpdate = 0.0f;
		HullCenterValueAtLastUpdate = 0.0f;
		HullValueNextPsi = 0.0f;
		TimeOfNextReset = 0;
	}
}
