using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Controllers;

internal interface IIndependentController : IController
{
	public static readonly List<Core> EmptyList = new List<Core>();

	List<Core> IController.GetAssociatedControlledCores() { return EmptyList; }
}
