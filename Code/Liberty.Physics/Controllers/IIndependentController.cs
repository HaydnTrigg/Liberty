using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Controllers;

internal interface IIndependentController : IController
{
	public static readonly VectorList<Core> EmptyList = new VectorList<Core>();

	VectorList<Core> IController.GetAssociatedControlledCores() { return EmptyList; }
}
