using System;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class ObjectAttacher
{
	public static void AttachObject(RealObject parent, RealObject attachedObject,
		float maxDistanceToParent)
	{
		if (maxDistanceToParent < 0.0f)
		{
			PhysicsTime time = parent.GetEnvironment().GetCurrentTime();
			FloatPoint parentsMassCenter = default;
			parent.GetCore().CalculatePositionAt(time, ref parentsMassCenter);

			FloatPoint attachedMassCenter = default;
			attachedObject.GetCore().CalculatePositionAt(time, ref attachedMassCenter);

			maxDistanceToParent = MathF.Sqrt(parentsMassCenter.SquaredDistanceTo(in attachedMassCenter));
		}

		if (parent.GetMovementState().IsSimulated())
		{
			if (!attachedObject.GetMovementState().IsSimulated())
			{
				attachedObject.ReviveObjectForSimulation();
			}
		}
		else
		{
			if (attachedObject.GetMovementState().IsSimulated())
			{
				parent.ReviveObjectForSimulation();
			}
		}

		Core oldCore = attachedObject.GetCore();

		ObjectCache objectCache = attachedObject.GetCacheObjectNoLock();
		FloatQuaternion worldFromObjectRotation = objectCache.RotationWorldFromObject;
		FloatPoint worldFromObjectShift = default; worldFromObjectShift.Set(in objectCache.WorldFromObject.GetPosition());

		Core newCore = parent.GetCore();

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

		{
			attachedObject.UnlinkContactPoints(true);
			oldCore.UnlinkObjectAndMaybeDestroy(attachedObject);
			attachedObject.PhysicalCore = newCore;
			attachedObject.FrictionCore = newCore;
			attachedObject.OriginalCore = newCore;
			newCore.LinkObject(attachedObject);
		}
		{
			attachedObject.Flags.ObjectMovementState = parent.GetMovementState();
		}

		RepositionObjectInParentSpace(null, attachedObject, in worldFromObjectRotation, in worldFromObjectShift);

		newCore.ValuesChangedRecalculateRedundants();
	}

	public static void DetachObject(RealObject attachedObject, RealObjectTemplate realObjectTemplate)
	{
		attachedObject.UnlinkContactPoints(true);

		PhysicsEnvironment environment = attachedObject.GetEnvironment();
		Core? oldCore = attachedObject.GetCore();

		FloatQuaternion worldFromObjectRotation = default;
		FloatPoint positionWorld = default;

		{
			ObjectCache objectCache = attachedObject.GetCacheObjectNoLock();
			worldFromObjectRotation = objectCache.RotationWorldFromObject;
			positionWorld.Set(in objectCache.WorldFromObject.GetPosition());
		}

		FloatPoint speedWorld = default;
		oldCore.GetSurfaceSpeedWorld(in positionWorld, ref speedWorld);

		FloatPoint rotationSpeedCore = default;
		rotationSpeedCore.Set(in oldCore.RotationSpeed);

		float coreShiftLength = attachedObject.GetShiftCoreFromObject().Length();

		if (realObjectTemplate.GetNoCollisionGroupIdentifier().Length != 0)
		{
			attachedObject.NoCollisionGroupIdentifier = realObjectTemplate.GetNoCollisionGroupIdentifier();
		}
		bool oldCoreSimulated = oldCore.MovementState.IsSimulated();
		{
			int oldObjectCount = oldCore.Objects.Count();
			oldCore.UnlinkObjectAndMaybeDestroy(attachedObject);
			if (oldObjectCount <= 1) oldCore = null;
			if (oldCore != null)
			{
				oldCore.ValuesChangedRecalculateRedundants();
			}
		}
		{
			attachedObject.Flags.ObjectMovementState = MovementType.NotSimulated;
			attachedObject.PhysicalCore = new Core(attachedObject, in worldFromObjectRotation, in positionWorld, physicallyUnmovable: false);

			attachedObject.FrictionCore = attachedObject.PhysicalCore;
			attachedObject.OriginalCore = attachedObject.PhysicalCore;

			if (realObjectTemplate.DefaultMaterial != null)
			{
				attachedObject.DefaultMaterial = realObjectTemplate.DefaultMaterial;
			}

			if (realObjectTemplate.ClientData != null)
			{
				attachedObject.ClientData = realObjectTemplate.ClientData;
			}

			attachedObject.ExtraRadius = realObjectTemplate.ExtraRadius;
			attachedObject.InitializeObjectCore(environment, realObjectTemplate);
		}

		if (oldCoreSimulated)
		{
			attachedObject.GetCore().FireEventObjectFrozen();
			attachedObject.EnsureInSimulationNow();

			attachedObject.GetCore().Speed.Set(in speedWorld);
			attachedObject.GetCore().RotationSpeed.Set(in rotationSpeedCore);

			float deltaTimeTillNextPsi = environment.GetNextPsiTime() - environment.GetCurrentTime();
			HullList128 activeHullManagers = new HullList128();
			Core newCore = attachedObject.GetCore();
			if (!newCore.PhysicallyUnmovable)
			{
				HullManager hullManager = attachedObject.GetHullManager();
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
		{
			PhysicsTime currentTime = attachedObject.GetEnvironment().GetCurrentTime();
			FloatQuaternion worldFromCoreRotation = default;
			attachedObject.GetCore().CalculateRotationAt(currentTime, ref worldFromCoreRotation);
			worldFromCoreRotation.GetRotationMatrix(ref worldFromCore);
			attachedObject.GetCore().CalculatePositionAt(currentTime, ref worldFromCore.Translation);
		}

		TransformMatrix attachedFromCore = default; worldFromAttached.InverseMultiplyTransform(in worldFromCore, ref attachedFromCore);

		attachedObject.SetNewObjectFromCore(in attachedFromCore);

		float hullJump = 0.01f;
		float centerMovement = 0.0f;

		HullManager hullManager = attachedObject.GetHullManager();
		hullManager.JumpAddHull(hullJump, centerMovement);

		ObjectCacheManager.InvalidCacheObject(attachedObject);
		attachedObject.RecalculateExactMinDistancesOfObject();
		attachedObject.RecalculateInvalidMinDistancesOfObject();

		hullManager.CheckHullSynapses();
		hullManager.CheckForReset();

		return ResultCode.Success;
	}
}
