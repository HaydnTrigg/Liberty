namespace Liberty.Physics.Simulation;

internal static class MovementTypeExtensions
{
	public static bool IsSimulated(this MovementType movementType) => movementType < MovementType.NotSimulated;
	public static bool CanCollide(this MovementType movementType) => ((int)movementType & 0x07) != 0;
	public static bool IsMoving(this MovementType movementType) => ((int)movementType & 0x07) != 0;
	public static bool IsStatic(this MovementType movementType) => ((int)movementType & 0x10) != 0;
}
