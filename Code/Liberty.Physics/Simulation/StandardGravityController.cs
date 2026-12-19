using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal class StandardGravityController : IIndependentController
{
	public FloatPoint Gravity;

	public virtual ControllerPriority GetControllerPriority() => ControllerPriority.Gravity;
	public virtual void CoreIsGoingToBeDeletedEvent(Core core) { }

	public void SetStandardGravity(ref FloatPoint gravity) => Gravity.Set(in gravity);

	public virtual void DoSimulationController(SimulationEvent simulationEvent, List<Core> coreList)
	{
		int coreIndex;
		for (coreIndex = coreList.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = coreList[coreIndex];

			core.GlobalDampCore(simulationEvent.DeltaTime);
			core.CommitAllAsyncPushes();
			core.Speed.AddMultiple(in this.Gravity, simulationEvent.DeltaTime);
		}
	}
}
