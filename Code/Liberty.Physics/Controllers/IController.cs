using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Controllers;

internal interface IController
{
	void CoreIsGoingToBeDeletedEvent(Core core) { }

	VectorList<Core> GetAssociatedControlledCores();

	void DoSimulationController(SimulationEvent simulationEvent, VectorList<Core> coreList);

	ControllerPriority GetControllerPriority();
}
