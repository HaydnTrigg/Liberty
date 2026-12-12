namespace Liberty.Physics.Simulation;

internal abstract class HullListener
{
	public abstract HullElementType GetHullElementType();
	public abstract void HullLimitExceededEvent(float hullIntrusionValue);
	public abstract void HullManagerIsGoingToBeDeletedEvent();

	internal uint _minListIndex;

	public virtual void HullManagerIsReset(float valueShift, float centerValueShift)
	{
	}
}
