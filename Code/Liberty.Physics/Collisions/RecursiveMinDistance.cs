using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class RecursiveMinDistance : MinDistance, ICollisionDelegator
{
	public RecursiveMinDistanceType RecursiveStatus;
	public IndexedVectorList<Collision> ChildMinDistances = new IndexedVectorList<Collision>();
	public int SpawnedMinDistanceCount;
	public override bool IsRecursive() { return true; }

	protected internal override void MinDistanceRescuePush()
	{
	}

	public override void DoImpact()
	{
		PhysicsEnvironment environment = GetEnvironment();

		RealSynapse firstSynapse = this.GetSynapse(0);
		RealSynapse secondSynapse = this.GetSynapse(1);

		if (this.GetSpawnedMinDistanceCount() > MinDistanceSettings.Instance.MaxSpawnedMinDistanceCount
			|| !FindRecursiveSynapse(firstSynapse, secondSynapse))
		{
			base.DoImpact();
			return;
		}
		{
			MinDistanceManager manager = environment.GetMinDistanceManager();
			manager.RemoveExactMinDistance(this);

			float firstRange = 0, secondRange = 0;
			environment.GetRangeManager().GetCollisionRangeBetweenObjects(firstSynapse.GetObject(), secondSynapse.GetObject(), ref firstRange, ref secondRange);
			MinDistanceManager.InsertLazyHullMinDistance(this, firstRange + secondRange);
			this.Status = MinDistanceStatus.HullRecursive;
			this.RecheckRecursiveChildren(firstRange + secondRange);
		}
	}

	private bool FindRecursiveSynapse(RealSynapse firstSynapse, RealSynapse secondSynapse)
	{
		switch (firstSynapse.GetStatus())
		{
			case SynapsePolygonStatus.Ball:
			case SynapsePolygonStatus.Point:
				switch (secondSynapse.GetStatus())
				{
					case SynapsePolygonStatus.Ball:
					case SynapsePolygonStatus.Point:
						return false;
					case SynapsePolygonStatus.Edge:
						if (!secondSynapse.GetEdge().GetIsVirtual()) return false;
						RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
						return true;
					case SynapsePolygonStatus.Triangle:
						if (!secondSynapse.GetEdge().GetTriangle().GetIsVirtual()) return false;
						RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
						return true;
					default: throw PhysicsLog.FatalError();
				}

			case SynapsePolygonStatus.Edge:
				switch (secondSynapse.GetStatus())
				{
					case SynapsePolygonStatus.Ball:
					case SynapsePolygonStatus.Point:
						if (!firstSynapse.GetEdge().GetTriangle().GetIsVirtual()) return false;
						RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
						return true;
					case SynapsePolygonStatus.Edge:
						if (!secondSynapse.GetEdge().GetIsVirtual())
						{
							if (!firstSynapse.GetEdge().GetIsVirtual())
							{
								return false;
							}
							RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
							return true;
						}
						if (!firstSynapse.GetEdge().GetIsVirtual())
						{
							RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
							return true;
						}
						{
							CompactLedge firstLedge = firstSynapse.GetEdge().GetTriangle().GetCompactLedge();
							CompactLedge secondLedge = secondSynapse.GetEdge().GetTriangle().GetCompactLedge();

							CompactLedgeTreeNode firstNode = firstLedge.GetLedgeTreeNode();
							CompactLedgeTreeNode secondNode = secondLedge.GetLedgeTreeNode();
							if (firstNode.Radius > secondNode.Radius)
							{
								RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
							}
							else
							{
								RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
							}
						}
						return true;
					default: throw PhysicsLog.FatalError();
				}
			case SynapsePolygonStatus.Triangle:
				if (!firstSynapse.GetEdge().GetTriangle().GetIsVirtual()) return false;
				RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
				return true;
			default:
				throw PhysicsLog.FatalError();
		}
	}

	public void ExactPhantomMinDistanceWentInvalid()
	{
		RealSynapse firstSynapse = this.GetSynapse(0);
		RealSynapse secondSynapse = this.GetSynapse(1);

		if (this.GetSpawnedMinDistanceCount() > MinDistanceSettings.Instance.MaxSpawnedMinDistanceCount)
		{
			return;
		}

		CompactLedge firstLedge = firstSynapse.GetEdge().GetCompactLedge();
		CompactLedge secondLedge = secondSynapse.GetEdge().GetCompactLedge();

		if (firstLedge.IsTerminal())
		{
			RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
		}
		else if (secondLedge.IsTerminal())
		{
			RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
		}
		else
		{
			CompactLedgeTreeNode firstNode = firstLedge.GetLedgeTreeNode();
			CompactLedgeTreeNode secondNode = secondLedge.GetLedgeTreeNode();
			if (firstNode.Radius > secondNode.Radius)
			{
				RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
			}
			else
			{
				RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
			}
		}

		float firstRange = 0, secondRange = 0;
		PhysicsEnvironment environment = firstSynapse.GetObject().GetEnvironment();
		environment.GetRangeManager().GetCollisionRangeBetweenObjects(firstSynapse.GetObject(), secondSynapse.GetObject(), ref firstRange, ref secondRange);

		this.Status = MinDistanceStatus.HullRecursive;

		this.RecheckRecursiveChildren(firstRange + secondRange);
	}

	public override void ExactMinDistanceWentInvalid(MinDistanceManager manager)
	{
		RealSynapse firstSynapse = this.GetSynapse(0);
		RealSynapse secondSynapse = this.GetSynapse(1);

		if (this.GetSpawnedMinDistanceCount() > MinDistanceSettings.Instance.MaxSpawnedMinDistanceCount)
		{
			manager.RemoveExactMinDistance(this);
			manager.InsertInvalidMinDistance(this);
			return;
		}

		CompactLedge firstLedge = firstSynapse.GetEdge().GetCompactLedge();
		CompactLedge secondLedge = secondSynapse.GetEdge().GetCompactLedge();

		if (firstLedge.IsTerminal())
		{
			RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
		}
		else if (secondLedge.IsTerminal())
		{
			RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
		}
		else
		{
			CompactLedgeTreeNode firstNode = firstLedge.GetLedgeTreeNode();
			CompactLedgeTreeNode secondNode = secondLedge.GetLedgeTreeNode();
			if (firstNode.Radius > secondNode.Radius)
			{
				RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
			}
			else
			{
				RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
			}
		}
		manager.RemoveExactMinDistance(this);

		float firstRange = 0, secondRange = 0;
		PhysicsEnvironment environment = firstSynapse.GetObject().GetEnvironment();
		environment.GetRangeManager().GetCollisionRangeBetweenObjects(firstSynapse.GetObject(), secondSynapse.GetObject(), ref firstRange, ref secondRange);
		MinDistanceManager.InsertLazyHullMinDistance(this, firstRange + secondRange);

		this.Status = MinDistanceStatus.HullRecursive;

		this.RecheckRecursiveChildren(firstRange + secondRange);
	}

	private void DeleteAllChildren()
	{
		int childCount = ChildMinDistances.Count();
		for (int childIndex = ChildMinDistances.Count() - 1; childIndex >= 0; childIndex--)
		{
			Collision child = ChildMinDistances.ElementAt(childIndex);
			child.Delete();
		}
		this.ChangeSpawnedMinDistanceCount(-childCount);
		ChildMinDistances.Clear();
	}

	public RecursiveMinDistance(PhysicsEnvironment environment, ICollisionDelegator delegator) : base(environment, delegator)
	{
		RecursiveStatus = RecursiveMinDistanceType.Normal;
	}

	protected override void Destruct()
	{
		DeleteAllChildren();
		base.Destruct();
	}

	public void CollisionIsGoingToBeDeletedEvent(Collision collision)
	{
		ChildMinDistances.RemoveAndAllowResort(collision);
	}

	private void RecheckRecursiveChildren(float scanRadius)
	{
		RealObject firstObject = GetSynapse(0).GetObject();
		RealObject secondObject = GetSynapse(1).GetObject();

		if (this.GetSpawnedMinDistanceCount() > MinDistanceSettings.Instance.MaxSpawnedMinDistanceCount)
			return;

		FixedArray2<CompactLedge> singleLedges = default;
		singleLedges[0] = null; singleLedges[1] = null;
		FixedArray2<CompactLedge> rootLedges = default;
		rootLedges[0] = null; rootLedges[1] = null;
		singleLedges[1 - (int)RecursiveStatus] = GetSynapse(1 - (int)RecursiveStatus).GetEdge().GetTriangle().GetCompactLedge();
		rootLedges[(int)RecursiveStatus] = GetSynapse((int)RecursiveStatus).GetEdge().GetTriangle().GetCompactLedge();

		int spawnedCount = ChildMinDistances.Count();
		MinDistanceManager.CreateExactMinDistances(firstObject, secondObject, scanRadius, ChildMinDistances, singleLedges[0], singleLedges[1], rootLedges[0], rootLedges[1], this);
		spawnedCount = ChildMinDistances.Count() - spawnedCount;
		this.ChangeSpawnedMinDistanceCount(spawnedCount);
	}

	private void InvalidMinDistanceWentExact()
	{
		DeleteAllChildren();

		RealObject firstObject = GetSynapse(0).GetObject();

		PhysicsEnvironment environment = firstObject.GetEnvironment();

		MinDistanceManager manager = environment.GetMinDistanceManager();

		manager.RemoveHullMinDistance(this);
		manager.InsertExactMinDistance(this);

		Function = MinDistanceFunction.Collision;
	}

	public void RecursiveHullLimitExceededEvent()
	{
		this.RecalculateInvalidMinDistance();
		if (this.RecalculationResult == MinDistanceRecalculationResult.Success)
		{
			if (this.GetLength() > MinDistanceSettings.Instance.FrictionDistance)
			{
				InvalidMinDistanceWentExact();
				return;
			}
		}

		RealObject firstObject = GetSynapse(0).GetObject();
		RealObject secondObject = GetSynapse(1).GetObject();
		float firstRange = 0, secondRange = 0;
		PhysicsEnvironment environment = firstObject.GetEnvironment();
		environment.GetRangeManager().GetCollisionRangeBetweenObjects(firstObject, secondObject, ref firstRange, ref secondRange);

		this.RecheckRecursiveChildren(firstRange + secondRange);

		PhysicsTime currentTime = environment.GetCurrentTime();
		firstObject.GetHullManager().UpdateSynapse(GetSynapse(0), currentTime, firstRange);
		secondObject.GetHullManager().UpdateSynapse(GetSynapse(1), currentTime, secondRange);
	}

	public void ChangeSpawnedMinDistanceCount(int change)
	{
		this.SpawnedMinDistanceCount += change;
		this.Delegator.ChangeSpawnedMinDistanceCount(change);
	}

	public int GetSpawnedMinDistanceCount()
	{
		if (this.Delegator.GetSpawnedMinDistanceCount() > 0)
			return this.Delegator.GetSpawnedMinDistanceCount();
		else
			return this.SpawnedMinDistanceCount;
	}
}
