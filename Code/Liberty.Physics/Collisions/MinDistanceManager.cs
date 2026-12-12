using System.Runtime.CompilerServices;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class MinDistanceManager
{
	public PhysicsEnvironment Environment;
	public MinDistance ExactMinDistances;
	public MinDistance InvalidMinDistances;

	public void Delete() => Destruct();

	internal sealed class LedgePairKey
	{
		public FixedArray2<CompactLedge> Ledges;
	}

	internal struct LedgePairComparer : IDiffHashComparer<Collision, LedgePairKey>
	{
		private static int HashLedgePair(CompactLedge firstLedge, CompactLedge secondLedge)
		{
			int hash = RuntimeHelpers.GetHashCode(firstLedge) ^ (RuntimeHelpers.GetHashCode(secondLedge) * 75);
			return hash + 1023 * (hash >> 8);
		}

		public static int CalculateHashIndex(LedgePairKey key)
		{
			return HashLedgePair(key.Ledges[0], key.Ledges[1]);
		}

		public static int CalculateHashIndex(Collision collision, LedgePairKey key)
		{
			FixedArray2<CompactLedge> ledges = default;
			collision.GetLedges(ledges);
			return HashLedgePair(ledges[0], ledges[1]);
		}

		public static bool AreEqual(Collision collision, LedgePairKey search)
		{
			FixedArray2<CompactLedge> ledges = default;
			collision.GetLedges(ledges);
			if (ledges[0] == search.Ledges[0] && ledges[1] == search.Ledges[1])
			{
				return true;
			}

			return false;
		}
	}

	internal sealed class CollisionList128 : VectorList<Collision>
	{
		public CollisionList128() : base(128, true) { }
	}

	internal struct ObjectPairComparer : IDiffHashComparer<Collision, RealObject>
	{
		public static int CalculateHashIndex(RealObject realObject)
		{
			int hash = realObject.SerialNumber;
			return hash + 1023 * (hash >> 8);
		}

		public static int CalculateHashIndex(Collision collision, RealObject referenceObject)
		{
			FixedArray2<RealObject> objects = default;
			collision.GetObjects(objects);
			int hash = objects[0].SerialNumber ^ objects[1].SerialNumber ^ referenceObject.SerialNumber;
			return hash + 1023 * (hash >> 8);
		}

		public static bool AreEqual(Collision collision, RealObject search)
		{
			FixedArray2<RealObject> objects = default;
			collision.GetObjects(objects);
			if (objects[0] == search) return true;
			if (objects[1] == search) return true;
			return false;
		}
	}

	internal sealed class OctreeElementList128 : VectorList<OctreeElement>
	{
		public OctreeElementList128() : base(128, true) { }
	}

	public static void CreateExactMinDistances(RealObject firstObject, RealObject secondObject,
		float scanRadius,
		IndexedVectorList<Collision> minDistances,
		CompactLedge firstSingleLedge, CompactLedge secondSingleLedge,
		CompactLedge firstRootLedge, CompactLedge secondRootLedge,
		ICollisionDelegator delegator)
	{
		PhysicsEnvironment environment = firstObject.GetEnvironment();
		LedgeList256 firstLedges = new LedgeList256();
		LedgeList256 secondLedges = new LedgeList256();

		if (firstSingleLedge == null)
		{
			float firstSearchRadius;
			FloatPoint secondCenterInFirstObjectSpace = default;
			Core secondCore = secondObject.GetCore();
			FloatPoint secondCenter = default; secondCore.CalculatePositionAt(environment.GetCurrentTime(), ref secondCenter);
			firstSearchRadius = secondCore.UpperLimitRadius + firstObject.GetExtraRadius() + scanRadius;
			ObjectCache firstObjectCache = firstObject.GetCacheObjectNoLock();
			firstObjectCache.WorldFromObject.InverseTransformPoint(in secondCenter, ref secondCenterInFirstObjectSpace);
			firstObject.GetSurfaceManager().GetAllLedgesWithinRadius(in secondCenterInFirstObjectSpace, firstSearchRadius, firstRootLedge, secondSingleLedge, firstLedges);
		}
		else
		{
			firstLedges.Add(firstSingleLedge);
		}

		if (secondSingleLedge == null)
		{
			float secondSearchRadius;
			FloatPoint firstCenterInSecondObjectSpace = default;
			Core firstCore = firstObject.GetCore();
			FloatPoint firstCenter = default; firstCore.CalculatePositionAt(environment.GetCurrentTime(), ref firstCenter);
			secondSearchRadius = firstCore.UpperLimitRadius + secondObject.GetExtraRadius() + scanRadius;
			ObjectCache secondObjectCache = secondObject.GetCacheObjectNoLock();
			secondObjectCache.WorldFromObject.InverseTransformPoint(in firstCenter, ref firstCenterInSecondObjectSpace);
			secondObject.GetSurfaceManager().GetAllLedgesWithinRadius(in firstCenterInSecondObjectSpace, secondSearchRadius, secondRootLedge, firstSingleLedge, secondLedges);
		}
		else
		{
			secondLedges.Add(secondSingleLedge);
		}

		int bufferSize = 1024;

		{
			int requiredSize = firstLedges.Count() * secondLedges.Count() + minDistances.Count() + 1;
			requiredSize <<= 1;
			while (bufferSize > requiredSize) bufferSize >>= 1;
		}
		short[] hashBuffer = new short[bufferSize];

		DiffHash<MinDistanceManager.LedgePairComparer, Collision, MinDistanceManager.LedgePairKey> diffHash =
			new DiffHash<MinDistanceManager.LedgePairComparer, Collision, MinDistanceManager.LedgePairKey>(minDistances, hashBuffer, bufferSize, null);
		MinDistanceManager.CollisionList128 newCollisions = new MinDistanceManager.CollisionList128();

		for (int firstLedgeIndex = firstLedges.Count() - 1; firstLedgeIndex >= 0; firstLedgeIndex--)
		{
			CompactLedge firstLedge = firstLedges.ElementAt(firstLedgeIndex);
			CompactTriangle firstTriangle = firstLedge.GetFirstTriangle();
			MinDistanceManager.LedgePairKey key = new MinDistanceManager.LedgePairKey(); key.Ledges[0] = firstLedge;

			for (int secondLedgeIndex = secondLedges.Count() - 1; secondLedgeIndex >= 0; secondLedgeIndex--)
			{
				CompactLedge secondLedge = secondLedges.ElementAt(secondLedgeIndex);
				key.Ledges[1] = secondLedge;

				if (diffHash.FindAndMoveToFront(key, null) != null)
				{
					continue;
				}

				MinDistance newMinDistance;
				if (!firstLedge.IsTerminal() || !secondLedge.IsTerminal())
				{
					newMinDistance = new RecursiveMinDistance(environment, delegator);
				}
				else
				{
					newMinDistance = new MinDistance(environment, delegator);
				}
				CompactTriangle secondTriangle = secondLedge.GetFirstTriangle();
				newMinDistance.InitializeMinDistance(firstObject, secondObject, firstTriangle.GetFirstEdge(), secondTriangle.GetFirstEdge());
				newCollisions.Add(newMinDistance);
			}
		}
		{
			for (int collisionIndex = minDistances.Count() - 1; collisionIndex >= diffHash.FoundCount; collisionIndex--)
			{
				Collision collision = minDistances.ElementAt(collisionIndex);
				collision.Delete();
			}
		}
		{
			for (int collisionIndex = newCollisions.Count() - 1; collisionIndex >= 0; collisionIndex--)
			{
				Collision collision = newCollisions.ElementAt(collisionIndex);
				minDistances.Add(collision);
			}
		}
	}

	public void InsertExactMinDistance(MinDistance newMinDistance)
	{
		newMinDistance.Status = MinDistanceStatus.Exact;

		newMinDistance.Next = this.ExactMinDistances;
		newMinDistance.Previous = null;

		if (newMinDistance.Next != null)
		{
			newMinDistance.Next.Previous = newMinDistance;
		}
		this.ExactMinDistances = newMinDistance;

		RealSynapse firstSynapse = newMinDistance.GetSynapse(0);
		RealSynapse secondSynapse = newMinDistance.GetSynapse(1);

		firstSynapse.InsertExactSynapseInObject();
		secondSynapse.InsertExactSynapseInObject();
	}

	public void InsertInvalidMinDistance(MinDistance newMinDistance)
	{
		newMinDistance.Status = MinDistanceStatus.Invalid;

		newMinDistance.Next = this.InvalidMinDistances;
		newMinDistance.Previous = null;

		if (newMinDistance.Next != null)
		{
			newMinDistance.Next.Previous = newMinDistance;
		}
		this.InvalidMinDistances = newMinDistance;
		newMinDistance.GetSynapse(0).InsertInvalidSynapseInObject();
		newMinDistance.GetSynapse(1).InsertInvalidSynapseInObject();
	}

	public void InsertAndRecalculateExactMinDistance(MinDistance newMinDistance)
	{
		newMinDistance.Status = MinDistanceStatus.Exact;

		newMinDistance.Next = this.ExactMinDistances;
		newMinDistance.Previous = null;

		if (newMinDistance.Next != null)
		{
			newMinDistance.Next.Previous = newMinDistance;
		}

		RealSynapse firstSynapse = newMinDistance.GetSynapse(0);
		RealSynapse secondSynapse = newMinDistance.GetSynapse(1);

		firstSynapse.InsertExactSynapseInObject();
		secondSynapse.InsertExactSynapseInObject();

		this.ExactMinDistances = newMinDistance;
		newMinDistance.RecalculateMinDistance();

		if (newMinDistance.RecalculationResult == MinDistanceRecalculationResult.Success)
		{
			Core firstCore = newMinDistance.GetSynapse(0).LinkedObject.PhysicalCore;
			Core secondCore = newMinDistance.GetSynapse(1).LinkedObject.PhysicalCore;
			MovementType combinedMovementState;
			combinedMovementState = (MovementType)((firstCore.MovementState) | (secondCore.MovementState));
			bool allowHullConversion;
			if (combinedMovementState >= MovementType.GetMinDistances)
			{
				allowHullConversion = false;
			}
			else
			{
				allowHullConversion = true;
			}
			newMinDistance.UpdateExactMinDistanceEvents(allowHullConversion, MinDistanceEventHint.Now);
		}
		else
		{
			newMinDistance.ExactMinDistanceWentInvalid(this);
		}
	}

	public void InsertAndRecalculatePhantomMinDistance(MinDistance newMinDistance)
	{
		newMinDistance.RecalculateInvalidMinDistance();

		float uncertainty;
		if (newMinDistance.RecalculationResult == MinDistanceRecalculationResult.Success)
		{
			if (newMinDistance.GetLength() > 0.0f)
			{
				if (newMinDistance.IsInPhantomSet)
				{
					MinDistanceLeftPhantom(newMinDistance);
				}
				InsertExactMinDistance(newMinDistance);
				newMinDistance.UpdateExactMinDistanceEvents(true, MinDistanceEventHint.BigDelay);

				return;
			}
			uncertainty = -newMinDistance.GetLength();
		}
		else
		{
			uncertainty = newMinDistance.SumExtraRadius;
		}

		bool fullCollision = false;
		{
			RealSynapse firstSynapse = newMinDistance.GetSynapse(0);
			RealObject firstObject = firstSynapse.LinkedObject;
			PhantomController firstPhantomController = firstObject.GetControllerPhantom();
			if (firstPhantomController != null)
			{
				uncertainty += firstPhantomController._exitPolicyExtraRadius;
				fullCollision = firstPhantomController.FullCollision;
			}
			else
			{
				RealSynapse secondSynapse = newMinDistance.GetSynapse(1);
				RealObject secondObject = secondSynapse.LinkedObject;
				PhantomController secondPhantomController = secondObject.GetControllerPhantom();
				if (secondPhantomController != null)
				{
					uncertainty += secondPhantomController._exitPolicyExtraRadius;
					fullCollision = secondPhantomController.FullCollision;
				}
			}
		}
		InsertLazyHullMinDistance(newMinDistance, uncertainty);
		if (fullCollision)
		{
			if (newMinDistance.IsRecursive())
			{
				((RecursiveMinDistance)newMinDistance).ExactPhantomMinDistanceWentInvalid();
				return;
			}
		}
		else if (newMinDistance.IsInPhantomSet)
		{
			return;
		}
		MinDistanceEnteredPhantom(newMinDistance);
	}

	public void RecheckOctreeElement(RealObject realObject)
	{
		MinDistanceManager.OctreeElementList128 collidingElements = new MinDistanceManager.OctreeElementList128();

		OctreeElement element = realObject.GetOctreeElement();

		if (element == null)
			return;

		Core core = realObject.GetCore();
		ref readonly FloatPoint objectPosition = ref core.GetPositionPsi();

		Environment._octreeManager.RemoveOctreeElement(element);

		element.Center.Set(in objectPosition);

		float radius;

		HullManager hullManager = realObject.GetHullManager();

		{
			float collisionRange = Environment._rangeManager.GetCollisionRangeInWorld(realObject);
			float checkRadius = collisionRange + core.UpperLimitRadius;

			radius = Environment._octreeManager.InsertOctreeElement(element, checkRadius, checkRadius, collidingElements);

			float realHullTime = radius - core.UpperLimitRadius;
			element.AddToHullManager(hullManager, realHullTime);
		}

		ICollisionFilter collisionFilter = Environment.GetCollisionFilter();

		int bufferSize = 1024;
		{
			int requiredSize = element.ObjectPairCollisions.Count() + collidingElements.Count() + 1;
			requiredSize <<= 2;
			while (bufferSize > requiredSize) bufferSize >>= 1;
		}
		short[] hashBuffer = new short[bufferSize];
		DiffHash<MinDistanceManager.ObjectPairComparer, Collision, RealObject> diffHash =
			new DiffHash<MinDistanceManager.ObjectPairComparer, Collision, RealObject>(element.ObjectPairCollisions, hashBuffer, bufferSize, realObject);

		ObjectList128 newObjects = new ObjectList128();

		{
			for (int elementIndex = collidingElements.Count() - 1; elementIndex >= 0; elementIndex--)
			{
				OctreeElement collidingElement = collidingElements.ElementAt(elementIndex);

				RealObject firstObject = realObject;
				RealObject secondObject = collidingElement.RealObject;
				if (!firstObject.GetMovementState().CanCollide() && !secondObject.GetMovementState().CanCollide())
				{
					continue;
				}
				if (firstObject.FrictionCore == secondObject.FrictionCore)
					continue;

				if (!collisionFilter.CheckObjectsForCollisionDetection(firstObject, secondObject)) continue;
				if (diffHash.FindAndMoveToFront(secondObject, firstObject) != null)
				{
					continue;
				}
				newObjects.Add(secondObject);
			}
		}
		{
			for (int collisionIndex = element.ObjectPairCollisions.Count() - 1; collisionIndex >= diffHash.FoundCount; collisionIndex--)
			{
				Collision collision = element.ObjectPairCollisions.ElementAt(collisionIndex);
				if (MinDistance.HoldsImpactMinDistance(collision))
				{
					MinDistance.s_deleteAfterImpact = collision;
					continue;
				}
				collision.Delete();
			}
		}
		{
			for (int objectIndex = newObjects.Count() - 1; objectIndex >= 0; objectIndex--)
			{
				RealObject secondObject = newObjects.ElementAt(objectIndex);
				for (int delegatorRootIndex = Environment.CollisionDelegatorRoots.Count() - 1; delegatorRootIndex >= 0; delegatorRootIndex--)
				{
					ICollisionDelegatorRoot delegatorRoot = Environment.CollisionDelegatorRoots.ElementAt(delegatorRootIndex);
					Collision collision = delegatorRoot.DelegateCollisionsForObject(realObject, secondObject);
					if (collision != null) break;
				}
			}
		}
	}

	public void EnableCollisionDetectionForObject(RealObject realObject)
	{
		if (realObject.OctreeEntry != null) realObject.OctreeEntry.Delete();
		realObject.OctreeEntry = null;
		realObject.OctreeEntry = new OctreeElement(realObject);
		RecheckOctreeElement(realObject);
	}

	public void RecalculateAllExactMinDistanceEvents()
	{
		MinDistance minDistance, nextMinDistance;

		for (minDistance = this.ExactMinDistances; minDistance != null; minDistance = nextMinDistance)
		{
			nextMinDistance = minDistance.Next;
			minDistance.UpdateExactMinDistanceEvents(true, MinDistanceEventHint.SmallDelay);
		}
	}

	public void RecalculateAllExactMinDistances()
	{
		MinDistance minDistance, nextMinDistance;
		for (minDistance = this.ExactMinDistances; minDistance != null; minDistance = nextMinDistance)
		{
			nextMinDistance = minDistance.Next;
			this.RecalculateExactMinDistance(minDistance);
		}
	}

	public void RemoveExactMinDistance(MinDistance minDistance)
	{
		if (minDistance.MinListIndex != MinList.Unused)
		{
			TimeManager timeManager = Environment.GetTimeManager();
			timeManager.RemoveEvent(minDistance);
			minDistance.MinListIndex = MinList.Unused;
		}

		if (minDistance.Next != null)
		{
			minDistance.Next.Previous = minDistance.Previous;
		}
		if (minDistance.Previous != null)
		{
			minDistance.Previous.Next = minDistance.Next;
		}
		else
		{
			this.ExactMinDistances = minDistance.Next;
		}

		minDistance.GetSynapse(0).RemoveExactSynapseFromObject();
		minDistance.GetSynapse(1).RemoveExactSynapseFromObject();
	}

	public void RemoveInvalidMinDistance(MinDistance minDistance)
	{
		if (minDistance.Next != null)
		{
			minDistance.Next.Previous = minDistance.Previous;
		}
		if (minDistance.Previous != null)
		{
			minDistance.Previous.Next = minDistance.Next;
		}
		else
		{
			this.InvalidMinDistances = minDistance.Next;
		}
		minDistance.GetSynapse(0).RemoveInvalidSynapseFromObject();
		minDistance.GetSynapse(1).RemoveInvalidSynapseFromObject();
	}

	public void RemoveHullMinDistance(MinDistance minDistance)
	{
		RealSynapse firstSynapse = minDistance.GetSynapse(0);
		RealSynapse secondSynapse = minDistance.GetSynapse(1);
		firstSynapse.GetHullManager().RemoveSynapse(firstSynapse);
		secondSynapse.GetHullManager().RemoveSynapse(secondSynapse);
	}

	public static void InsertHullMinDistance(MinDistance minDistance, float firstHullTime, float secondHullTime)
	{
		minDistance.Status = MinDistanceStatus.Hull;

		RealSynapse firstSynapse = minDistance.GetSynapse(0);
		RealSynapse secondSynapse = minDistance.GetSynapse(1);

		float firstCenterHullTime = firstSynapse.InsertInHullManager(firstHullTime);
		float secondCenterHullTime = secondSynapse.InsertInHullManager(secondHullTime);
		minDistance.SumAngularHullTime = firstCenterHullTime + secondCenterHullTime;
	}

	public static void InsertHullMinDistance(MinDistance minDistance, float hullTime)
	{
		RealObject firstObject = minDistance.GetSynapse(0).LinkedObject;
		RealObject secondObject = minDistance.GetSynapse(1).LinkedObject;

		if (!firstObject.GetMovementState().IsMoving())
		{
			InsertHullMinDistance(minDistance, 0.0f, hullTime);
		}
		else if (!secondObject.GetMovementState().IsMoving())
		{
			InsertHullMinDistance(minDistance, hullTime, 0.0f);
		}
		else
		{
			Core firstCore = firstObject.GetCore();
			Core secondCore = secondObject.GetCore();

			float firstSpeed = firstCore.MaxSurfaceRotationSpeed + firstCore.CurrentSpeed + NumericLimits.FloatEpsilon;
			float secondSpeed = secondCore.MaxSurfaceRotationSpeed + secondCore.CurrentSpeed + NumericLimits.FloatEpsilon;
			float firstCorrectedSpeed = firstSpeed + 0.1f * secondSpeed;
			float secondCorrectedSpeed = secondSpeed + 0.1f * firstSpeed;
			float sumSpeed = firstCorrectedSpeed + secondCorrectedSpeed;
			float factor = hullTime / sumSpeed;
			InsertHullMinDistance(minDistance, factor * firstCorrectedSpeed, factor * secondCorrectedSpeed);
		}
	}

	public static void InsertLazyHullMinDistance(MinDistance minDistance, float firstHullTime, float secondHullTime)
	{
		minDistance.Status = MinDistanceStatus.Hull;

		minDistance.GetSynapse(0).InsertLazyInHullManager(firstHullTime);
		minDistance.GetSynapse(1).InsertLazyInHullManager(secondHullTime);
	}

	public static void InsertLazyHullMinDistance(MinDistance minDistance, float hullTime)
	{
		RealObject firstObject = minDistance.GetSynapse(0).LinkedObject;
		RealObject secondObject = minDistance.GetSynapse(1).LinkedObject;

		if (!firstObject.GetMovementState().IsMoving())
		{
			InsertLazyHullMinDistance(minDistance, NumericLimits.FloatEpsilon, hullTime);
		}
		else if (!secondObject.GetMovementState().IsMoving())
		{
			InsertLazyHullMinDistance(minDistance, hullTime, NumericLimits.FloatEpsilon);
		}
		else
		{
			Core firstCore = firstObject.GetCore();
			Core secondCore = secondObject.GetCore();

			float firstSpeed = firstCore.MaxSurfaceRotationSpeed + firstCore.CurrentSpeed + NumericLimits.FloatEpsilon;
			float secondSpeed = secondCore.MaxSurfaceRotationSpeed + secondCore.CurrentSpeed + NumericLimits.FloatEpsilon;
			float firstCorrectedSpeed = firstSpeed + 0.1f * secondSpeed;
			float secondCorrectedSpeed = secondSpeed + 0.1f * firstSpeed;
			float sumSpeed = firstCorrectedSpeed + secondCorrectedSpeed;
			float factor = hullTime / sumSpeed;
			InsertLazyHullMinDistance(minDistance, factor * firstCorrectedSpeed, factor * secondCorrectedSpeed);
		}
	}

	public static void MinDistanceEnteredPhantom(MinDistance minDistance)
	{
		if (!minDistance.IsInPhantomSet)
		{
			minDistance.IsInPhantomSet = true;
			minDistance.DisableHalfspaceOptimization = true;
			{
				RealObject firstObject = minDistance.GetSynapse(0).GetObject();
				{
					PhantomController firstPhantomController = firstObject.GetControllerPhantom();
					if (firstPhantomController != null) firstPhantomController.MinDistanceEnteredVolume(minDistance);
				}
			}
			{
				RealObject secondObject = minDistance.GetSynapse(1).GetObject();
				{
					PhantomController secondPhantomController = secondObject.GetControllerPhantom();
					if (secondPhantomController != null) secondPhantomController.MinDistanceEnteredVolume(minDistance);
				}
			}
		}
	}

	public static void MinDistanceLeftPhantom(MinDistance minDistance)
	{
		if (minDistance.IsInPhantomSet)
		{
			minDistance.DisableHalfspaceOptimization = false;
			minDistance.IsInPhantomSet = false;
			{
				RealSynapse firstSynapse = minDistance.GetSynapse(0);
				PhantomController firstPhantomController = firstSynapse.GetObject().GetControllerPhantom();
				if (firstPhantomController != null) firstPhantomController.MinDistanceLeftVolume(minDistance);
			}
			{
				RealSynapse secondSynapse = minDistance.GetSynapse(1);
				PhantomController secondPhantomController = secondSynapse.GetObject().GetControllerPhantom();
				if (secondPhantomController != null) secondPhantomController.MinDistanceLeftVolume(minDistance);
			}
		}
	}

	public MinDistanceManager(PhysicsEnvironment environment)
	{
		Environment = null;
		ExactMinDistances = null;
		InvalidMinDistances = null;
		this.Environment = environment;
	}

	protected virtual void Destruct()
	{
		MinDistance minDistance, nextMinDistance;

		for (minDistance = this.ExactMinDistances; minDistance != null; minDistance = nextMinDistance)
		{
			nextMinDistance = minDistance.Next;
			minDistance.Delete();
		}

		for (minDistance = this.InvalidMinDistances; minDistance != null; minDistance = nextMinDistance)
		{
			nextMinDistance = minDistance.Next;
			minDistance.Delete();
		}
	}

	public void RecalculateExactMinDistance(MinDistance minDistance)
	{
		minDistance.RecalculateMinDistance();
		if (minDistance.Function == MinDistanceFunction.Collision)
		{
			if (minDistance.RecalculationResult == MinDistanceRecalculationResult.Success)
			{
				return;
			}
			minDistance.ExactMinDistanceWentInvalid(this);
			return;
		}

		float uncertainty;

		if (minDistance.RecalculationResult == MinDistanceRecalculationResult.Success)
		{
			if (minDistance.GetLength() > 0.0f)
			{
				if (minDistance.IsInPhantomSet)
				{
					MinDistanceLeftPhantom(minDistance);
				}
				return;
			}
			uncertainty = -minDistance.GetLength();
		}
		else
		{
			uncertainty = minDistance.SumExtraRadius;
		}

		RealObject firstObject = minDistance.GetSynapse(0).GetObject();
		RealObject secondObject = minDistance.GetSynapse(1).GetObject();

		if (firstObject.GetControllerPhantom() != null && secondObject.GetControllerPhantom() != null)
		{
			return;
		}

		bool fullCollision;
		if (firstObject.GetControllerPhantom() != null)
		{
			uncertainty += firstObject.GetControllerPhantom()._exitPolicyExtraRadius;
			fullCollision = firstObject.GetControllerPhantom().FullCollision;
		}
		else
		{
			uncertainty += secondObject.GetControllerPhantom()._exitPolicyExtraRadius;
			fullCollision = secondObject.GetControllerPhantom().FullCollision;
		}

		if (!minDistance.IsRecursive())
		{
			if (!minDistance.IsInPhantomSet)
			{
				MinDistanceEnteredPhantom(minDistance);
				this.RemoveExactMinDistance(minDistance);
				InsertLazyHullMinDistance(minDistance, uncertainty);
			}
		}
		else if (fullCollision)
		{
			minDistance.ExactMinDistanceWentInvalid(this);
		}
		else
		{
			if (!minDistance.IsInPhantomSet)
			{
				MinDistanceEnteredPhantom(minDistance);
				this.RemoveExactMinDistance(minDistance);
				InsertLazyHullMinDistance(minDistance, uncertainty);
			}
		}
	}
}
