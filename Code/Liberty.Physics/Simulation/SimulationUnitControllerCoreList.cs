using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal class SimulationUnitControllerCoreList
{
	public required IController Controller;
	public List<Core> CoresControlledBy = new(2);
}
