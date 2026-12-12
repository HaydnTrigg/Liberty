namespace Liberty.Physics.Controllers;

internal enum ControllerPriority
{
	StaticFriction = 0,

	Motion = 500,

	DynamicFriction = 600,

	Gravity = 1000,

	Actuator = 1500,

	EnergyFriction = 2000,
}
