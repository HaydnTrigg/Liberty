namespace Liberty.Physics.Simulation;

internal enum MovementType
{
	Moving = 0x01,
	Slow = 0x02,
	Calm = 0x03,
	NotSimulated = 0x08,
	StaticPhantom = 0x09,
	Static = 0x10,
	GetMinDistances = 0x21,
}
