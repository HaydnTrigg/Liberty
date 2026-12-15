namespace Liberty.Physics.Simulation;

internal static class MovementTypeExtensions
{
	public static bool IsSimulated(this MovementType movementType) => movementType < MovementType.NotSimulated;
	public static bool CanCollide(this MovementType movementType) => movementType is MovementType.Moving or
		MovementType.Slow or MovementType.Calm or MovementType.StaticPhantom or MovementType.GetMinDistances;
	public static bool IsMoving(this MovementType movementType) => movementType.CanCollide();
}
