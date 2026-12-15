using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class SimulationUnitControllerCoreList
{
	public required IController Controller;
	public CoreList2 CoresControlledBy = new CoreList2();
}
