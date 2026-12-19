using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Controllers;

internal interface IController
{
	void CoreIsGoingToBeDeletedEvent(Core core) { }

	List<Core> GetAssociatedControlledCores();

	void DoSimulationController(SimulationEvent simulationEvent, List<Core> coreList);

	ControllerPriority GetControllerPriority();
}
