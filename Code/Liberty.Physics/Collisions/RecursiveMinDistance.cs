using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using System.Diagnostics;

namespace Liberty.Physics.Collisions;

internal class RecursiveMinDistance : MinDistance, ICollisionDelegator
{
	public RecursiveMinDistanceType RecursiveStatus;
	public IndexedVectorList<Collision> ChildMinDistances = new IndexedVectorList<Collision>();
	public int SpawnedMinDistanceCount;
	public override bool IsRecursive() => true;

	protected internal override void MinDistanceRescuePush()
	{
	}

	public override void DoImpact()
	{
		PhysicsEnvironment environment = Environment;

		RealSynapse firstSynapse = this.GetSynapse(0);
		RealSynapse secondSynapse = this.GetSynapse(1);

		if (this.GetSpawnedMinDistanceCount() > MinDistanceSettings.Instance.MaxSpawnedMinDistanceCount
			|| !FindRecursiveSynapse(firstSynapse, secondSynapse))
		{
			base.DoImpact();
			return;
		}
		MinDistanceManager manager = environment.MinDistanceManager;
		manager.RemoveExactMinDistance(this);

		float firstRange = 0, secondRange = 0;
		environment.RangeManager.GetCollisionRangeBetweenObjects(firstSynapse.LinkedObject, secondSynapse.LinkedObject, ref firstRange, ref secondRange);
		MinDistanceManager.InsertLazyHullMinDistance(this, firstRange + secondRange);
		this.Status = MinDistanceStatus.HullRecursive;
		this.RecheckRecursiveChildren(firstRange + secondRange);
	}

	private bool FindRecursiveSynapse(RealSynapse firstSynapse, RealSynapse secondSynapse)
	{
		switch (firstSynapse.Status)
		{
			case SynapsePolygonStatus.Ball:
			case SynapsePolygonStatus.Point:
				switch (secondSynapse.Status)
				{
					case SynapsePolygonStatus.Ball:
					case SynapsePolygonStatus.Point:
						return false;
					case SynapsePolygonStatus.Edge:
						if (!secondSynapse.Edge.IsVirtual) return false;
						RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
						return true;
					case SynapsePolygonStatus.Triangle:
						if (!secondSynapse.Edge.Triangle.IsVirtual) return false;
						RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
						return true;
					default: throw new UnreachableException();
				}

			case SynapsePolygonStatus.Edge:
				switch (secondSynapse.Status)
				{
					case SynapsePolygonStatus.Ball:
					case SynapsePolygonStatus.Point:
						if (!firstSynapse.Edge.Triangle.IsVirtual) return false;
						RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
						return true;
					case SynapsePolygonStatus.Edge:
						if (!secondSynapse.Edge.IsVirtual)
						{
							if (!firstSynapse.Edge.IsVirtual)
							{
								return false;
							}
							RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
							return true;
						}
						if (!firstSynapse.Edge.IsVirtual)
						{
							RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
							return true;
						}
						CompactLedge firstLedge = firstSynapse.Edge.Triangle.CompactLedge;
						CompactLedge secondLedge = secondSynapse.Edge.Triangle.CompactLedge;

						CompactLedgeTreeNode firstNode = firstLedge.LedgeTreeNode;
						CompactLedgeTreeNode secondNode = secondLedge.LedgeTreeNode;
						if (firstNode.Radius > secondNode.Radius)
						{
							RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
						}
						else
						{
							RecursiveStatus = RecursiveMinDistanceType.SecondSynapseRecursive;
						}
						return true;
					default: throw new UnreachableException();
				}
			case SynapsePolygonStatus.Triangle:
				if (!firstSynapse.Edge.Triangle.IsVirtual) return false;
				RecursiveStatus = RecursiveMinDistanceType.FirstSynapseRecursive;
				return true;
			default:
				throw new UnreachableException();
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

		CompactLedge firstLedge = firstSynapse.Edge.CompactLedge;
		CompactLedge secondLedge = secondSynapse.Edge.CompactLedge;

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
			CompactLedgeTreeNode firstNode = firstLedge.LedgeTreeNode;
			CompactLedgeTreeNode secondNode = secondLedge.LedgeTreeNode;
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
		PhysicsEnvironment environment = firstSynapse.LinkedObject.Environment;
		environment.RangeManager.GetCollisionRangeBetweenObjects(firstSynapse.LinkedObject, secondSynapse.LinkedObject, ref firstRange, ref secondRange);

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

		CompactLedge firstLedge = firstSynapse.Edge.CompactLedge;
		CompactLedge secondLedge = secondSynapse.Edge.CompactLedge;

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
			CompactLedgeTreeNode firstNode = firstLedge.LedgeTreeNode;
			CompactLedgeTreeNode secondNode = secondLedge.LedgeTreeNode;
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
		PhysicsEnvironment environment = firstSynapse.LinkedObject.Environment;
		environment.RangeManager.GetCollisionRangeBetweenObjects(firstSynapse.LinkedObject, secondSynapse.LinkedObject, ref firstRange, ref secondRange);
		MinDistanceManager.InsertLazyHullMinDistance(this, firstRange + secondRange);

		this.Status = MinDistanceStatus.HullRecursive;

		this.RecheckRecursiveChildren(firstRange + secondRange);
	}

	private void DeleteAllChildren()
	{
		int childCount = ChildMinDistances.Count;
		for (int childIndex = ChildMinDistances.Count - 1; childIndex >= 0; childIndex--)
		{
			Collision child = ChildMinDistances[childIndex];
			child.Delete();
		}
		this.ChangeSpawnedMinDistanceCount(-childCount);
		ChildMinDistances.Clear();
	}

	public RecursiveMinDistance(PhysicsEnvironment environment, ICollisionDelegator delegator) : base(environment, delegator) =>
		RecursiveStatus = RecursiveMinDistanceType.Normal;

	public override void Delete()
	{
		DeleteAllChildren();
		base.Delete();
	}

	public void CollisionIsGoingToBeDeletedEvent(Collision collision) => ChildMinDistances.RemoveAndAllowResort(collision);

	private void RecheckRecursiveChildren(float scanRadius)
	{
		RealObject firstObject = GetSynapse(0).LinkedObject;
		RealObject secondObject = GetSynapse(1).LinkedObject;

		if (this.GetSpawnedMinDistanceCount() > MinDistanceSettings.Instance.MaxSpawnedMinDistanceCount)
			return;

		FixedArray2<CompactLedge?> singleLedges = default;
		FixedArray2<CompactLedge?> rootLedges = default;
		singleLedges[1 - (int)RecursiveStatus] = GetSynapse(1 - (int)RecursiveStatus).Edge.Triangle.CompactLedge;
		rootLedges[(int)RecursiveStatus] = GetSynapse((int)RecursiveStatus).Edge.Triangle.CompactLedge;

		int spawnedCount = ChildMinDistances.Count;
		MinDistanceManager.CreateExactMinDistances(firstObject, secondObject, scanRadius, ChildMinDistances, singleLedges[0], singleLedges[1], rootLedges[0], rootLedges[1], this);
		spawnedCount = ChildMinDistances.Count - spawnedCount;
		this.ChangeSpawnedMinDistanceCount(spawnedCount);
	}

	private void InvalidMinDistanceWentExact()
	{
		DeleteAllChildren();

		RealObject firstObject = GetSynapse(0).LinkedObject;

		PhysicsEnvironment environment = firstObject.Environment;

		MinDistanceManager manager = environment.MinDistanceManager;

		manager.RemoveHullMinDistance(this);
		manager.InsertExactMinDistance(this);

		Function = MinDistanceFunction.Collision;
	}

	public void RecursiveHullLimitExceededEvent()
	{
		this.RecalculateInvalidMinDistance();
		if (this.RecalculationResult == MinDistanceRecalculationResult.Success)
		{
			if (this.Length > MinDistanceSettings.Instance.FrictionDistance)
			{
				InvalidMinDistanceWentExact();
				return;
			}
		}

		RealObject firstObject = GetSynapse(0).LinkedObject;
		RealObject secondObject = GetSynapse(1).LinkedObject;
		float firstRange = 0, secondRange = 0;
		PhysicsEnvironment environment = firstObject.Environment;
		environment.RangeManager.GetCollisionRangeBetweenObjects(firstObject, secondObject, ref firstRange, ref secondRange);

		this.RecheckRecursiveChildren(firstRange + secondRange);

		PhysicsTime currentTime = environment.CurrentTime;
		firstObject.HullManager.UpdateSynapse(GetSynapse(0), currentTime, firstRange);
		secondObject.HullManager.UpdateSynapse(GetSynapse(1), currentTime, secondRange);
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
