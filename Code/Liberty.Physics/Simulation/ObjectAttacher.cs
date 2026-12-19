using System;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal static class ObjectAttacher
{
	public static void AttachObject(RealObject parent, RealObject attachedObject,
		float maxDistanceToParent)
	{
		if (maxDistanceToParent < 0.0f)
		{
			PhysicsTime time = parent.Environment.CurrentTime;
			FloatPoint parentsMassCenter = default;
			parent.PhysicalCore.CalculatePositionAt(time, ref parentsMassCenter);

			FloatPoint attachedMassCenter = default;
			attachedObject.PhysicalCore.CalculatePositionAt(time, ref attachedMassCenter);

			maxDistanceToParent = MathF.Sqrt(parentsMassCenter.SquaredDistanceTo(in attachedMassCenter));
		}

		if (parent.Flags.ObjectMovementState.IsSimulated())
		{
			if (!attachedObject.Flags.ObjectMovementState.IsSimulated())
			{
				attachedObject.ReviveObjectForSimulation();
			}
		}
		else
		{
			if (attachedObject.Flags.ObjectMovementState.IsSimulated())
			{
				parent.ReviveObjectForSimulation();
			}
		}

		Core oldCore = attachedObject.PhysicalCore;

		ObjectCache objectCache = attachedObject.GetCacheObjectNoLock();
		FloatQuaternion worldFromObjectRotation = objectCache.RotationWorldFromObject;
		FloatPoint worldFromObjectShift = default; worldFromObjectShift.Set(in objectCache.WorldFromObject.Translation);

		Core newCore = parent.PhysicalCore;

		float radius = maxDistanceToParent + oldCore.UpperLimitRadius;
		if (radius > newCore.UpperLimitRadius)
		{
			newCore.UpperLimitRadius = radius;
		}

		float maxSurfaceDeviation = maxDistanceToParent + oldCore.MaxSurfaceDeviation;
		if (maxSurfaceDeviation > newCore.MaxSurfaceDeviation)
		{
			newCore.MaxSurfaceDeviation = maxSurfaceDeviation;
		}

		attachedObject.UnlinkContactPoints(true);
		oldCore.UnlinkObjectAndMaybeDestroy(attachedObject);
		attachedObject.PhysicalCore = newCore;
		attachedObject.FrictionCore = newCore;
		attachedObject.OriginalCore = newCore;
		newCore.LinkObject(attachedObject);
		attachedObject.Flags.ObjectMovementState = parent.Flags.ObjectMovementState;

		RepositionObjectInParentSpace(null, attachedObject, in worldFromObjectRotation, in worldFromObjectShift);

		newCore.ValuesChangedRecalculateRedundants();
	}

	public static void DetachObject(RealObject attachedObject, RealObjectTemplate realObjectTemplate)
	{
		attachedObject.UnlinkContactPoints(true);

		PhysicsEnvironment environment = attachedObject.Environment;
		Core? oldCore = attachedObject.PhysicalCore;

		FloatQuaternion worldFromObjectRotation = default;
		FloatPoint positionWorld = default;

		ObjectCache objectCache = attachedObject.GetCacheObjectNoLock();
		worldFromObjectRotation = objectCache.RotationWorldFromObject;
		positionWorld.Set(in objectCache.WorldFromObject.Translation);

		FloatPoint speedWorld = default;
		oldCore.GetSurfaceSpeedWorld(in positionWorld, ref speedWorld);

		FloatPoint rotationSpeedCore = default;
		rotationSpeedCore.Set(in oldCore.RotationSpeed);

		float coreShiftLength = attachedObject.ShiftCoreFromObject.Length();

		if (realObjectTemplate.NoCollisionGroupIdentifier.Length != 0)
		{
			attachedObject.NoCollisionGroupIdentifier = realObjectTemplate.NoCollisionGroupIdentifier;
		}
		bool oldCoreSimulated = oldCore.MovementState.IsSimulated();
		int oldObjectCount = oldCore.Objects.Count;
		oldCore.UnlinkObjectAndMaybeDestroy(attachedObject);
		if (oldObjectCount <= 1) oldCore = null;
		if (oldCore != null)
		{
			oldCore.ValuesChangedRecalculateRedundants();
		}
		attachedObject.Flags.ObjectMovementState = MovementType.NotSimulated;
		attachedObject.PhysicalCore = new Core(attachedObject, in worldFromObjectRotation, in positionWorld, physicallyUnmovable: false);

		attachedObject.FrictionCore = attachedObject.PhysicalCore;
		attachedObject.OriginalCore = attachedObject.PhysicalCore;

		if (realObjectTemplate.DefaultMaterial != null)
		{
			attachedObject.DefaultMaterial = realObjectTemplate.DefaultMaterial;
		}

		attachedObject.ExtraRadius = realObjectTemplate.ExtraRadius;
		attachedObject.InitializeObjectCore(environment, realObjectTemplate);

		if (oldCoreSimulated)
		{
			attachedObject.PhysicalCore.FireEventObjectFrozen();
			attachedObject.EnsureInSimulationNow();

			attachedObject.PhysicalCore.Speed.Set(in speedWorld);
			attachedObject.PhysicalCore.RotationSpeed.Set(in rotationSpeedCore);

			float deltaTimeTillNextPsi = environment.TimeOfNextPsi - environment.CurrentTime;
			List<HullManagerBase> activeHullManagers = new(128);
			Core newCore = attachedObject.PhysicalCore;
			if (!newCore.PhysicallyUnmovable)
			{
				HullManager hullManager = attachedObject.HullManager;
				hullManager.JumpAddHull(coreShiftLength, 0.0f);

				SimulationEvent simulationEvent = new SimulationEvent(environment, deltaTimeTillNextPsi);
				NextPsiSolver solver = new NextPsiSolver(newCore);
				solver.CalculateNextPsiMatrix(simulationEvent, activeHullManagers);
				newCore.OldSyncInfo = null;
				NextPsiSolver.CommitAllHullManagers(activeHullManagers);
				attachedObject.RecalculateExactMinDistancesOfObject();
				attachedObject.UpdateExactMinDistanceEventsOfObject();
			}
		}
	}

	public static ResultCode RepositionObjectInParentSpace(RealObject? parent, RealObject attachedObject,
		in FloatQuaternion parentFromAttachedRotation,
		in FloatPoint parentFromAttachedShift)
	{
		TransformMatrix worldFromParent = default;
		if (parent != null)
		{
			ObjectCache objectCache = parent.GetCacheObjectNoLock();
			worldFromParent = objectCache.WorldFromObject;
		}
		else
		{
			worldFromParent.SetIdentity();
		}

		TransformMatrix parentFromAttached = default;
		parentFromAttachedRotation.GetRotationMatrix(ref parentFromAttached);
		parentFromAttached.Translation.Set(in parentFromAttachedShift);

		TransformMatrix worldFromAttached = default;
		worldFromParent.MultiplyTransform(in parentFromAttached, ref worldFromAttached);

		TransformMatrix worldFromCore = default;
		PhysicsTime currentTime = attachedObject.Environment.CurrentTime;
		FloatQuaternion worldFromCoreRotation = default;
		attachedObject.PhysicalCore.CalculateRotationAt(currentTime, ref worldFromCoreRotation);
		worldFromCoreRotation.GetRotationMatrix(ref worldFromCore);
		attachedObject.PhysicalCore.CalculatePositionAt(currentTime, ref worldFromCore.Translation);

		TransformMatrix attachedFromCore = default; worldFromAttached.InverseMultiplyTransform(in worldFromCore, ref attachedFromCore);

		attachedObject.SetNewObjectFromCore(in attachedFromCore);

		float hullJump = 0.01f;
		float centerMovement = 0.0f;

		HullManager hullManager = attachedObject.HullManager;
		hullManager.JumpAddHull(hullJump, centerMovement);

		ObjectCacheManager.InvalidCacheObject(attachedObject);
		attachedObject.RecalculateExactMinDistancesOfObject();
		attachedObject.RecalculateInvalidMinDistancesOfObject();

		hullManager.CheckHullSynapses();
		hullManager.CheckForReset();

		return ResultCode.Success;
	}
}
