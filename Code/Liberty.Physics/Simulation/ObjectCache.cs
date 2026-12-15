using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class ObjectCache
{
	internal int _validUntilTimeCode;
	internal int _referenceCount;
	internal RealObject? _realObject;

	internal RealObject RealObject => _realObject ?? throw new InvalidOperationException("The object cache has no object.");

	public void RemoveReference()
	{
		_referenceCount--;
	}

	public FloatQuaternion RotationWorldFromObject;
	public TransformMatrix WorldFromObject;
	public FloatPoint CorePosition;

	public void UpdateCacheObject()
	{
		RealObject realObject = RealObject;
		PhysicsEnvironment environment = realObject.GetEnvironment();

		PhysicsTime currentTime = environment.GetCurrentTime();
		_validUntilTimeCode = environment.GetCurrentTimeCode();

		Core core = realObject.GetCore();
		if (currentTime - core.TimeOfLastPsi == 0.0f)
		{
			RotationWorldFromObject = core.RotationWorldFromCoreLastPsi;
			WorldFromObject.Translation.Set(in core.PositionWorldFromCoreLastPsi);
			CorePosition.Set(in core.PositionWorldFromCoreLastPsi);
		}
		else
		{
			realObject.GetCore().CalculateRotationAt(currentTime, ref RotationWorldFromObject);
			realObject.GetCore().CalculatePositionAt(currentTime, ref WorldFromObject.Translation);
			CorePosition.Set(in WorldFromObject.Translation);
		}
		RotationWorldFromObject.GetRotationMatrix(ref WorldFromObject);

		if (!realObject.Flags.ShiftCoreFromObjectIsZero)
		{
			WorldFromObject.TransformPoint(in realObject._shiftCoreFromObject, ref WorldFromObject.Translation);
		}

		if (realObject._rotationCoreFromObject is { } rotationCoreFromObject)
		{
			RotationWorldFromObject.SetProduct(in RotationWorldFromObject, in rotationCoreFromObject);
			RotationWorldFromObject.GetRotationMatrix(ref WorldFromObject);
		}
	}

	public void TransformPositionToObjectCoords(in FloatPoint worldPosition, ref FloatPoint objectPosition)
	{
		this.WorldFromObject.InverseTransformPoint(in worldPosition, ref objectPosition);
	}

	public void TransformPositionToWorldCoords(in FloatPoint objectPosition, ref FloatPoint worldPosition)
	{
		this.WorldFromObject.TransformPoint(in objectPosition, ref worldPosition);
	}

	public void TransformVectorToObjectCoords(in FloatPoint worldVector, ref FloatPoint objectVector)
	{
		this.WorldFromObject.InverseTransformVector(in worldVector, ref objectVector);
	}

	public void TransformVectorToWorldCoords(in FloatPoint objectVector, ref FloatPoint worldVector)
	{
		this.WorldFromObject.TransformVector(in objectVector, ref worldVector);
	}
}
