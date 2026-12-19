using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class MinDistanceDelegatorRoot : ICollisionDelegator
{
	public void ObjectIsRemovedFromCollisionDetection(RealObject realObject)
	{
		OctreeElement octreeElement = realObject.RequiredOctreeEntry;
		for (int collisionIndex = octreeElement.ObjectPairCollisions.Count - 1; collisionIndex >= 0; collisionIndex--)
		{
			Collision collision = octreeElement.ObjectPairCollisions[collisionIndex];
			collision.DelegatorIsGoingToBeDeletedEvent();
		}
	}

	public void CollisionIsGoingToBeDeletedEvent(Collision collision)
	{
		FixedArray2<RealObject> objects = default;
		collision.GetObjects(objects);
		OctreeElement firstOctreeElement = objects[0].RequiredOctreeEntry;
		OctreeElement secondOctreeElement = objects[1].RequiredOctreeEntry;
		firstOctreeElement.RemoveObjectPairCollision(collision);
		secondOctreeElement.RemoveObjectPairCollision(collision);
	}

	public Collision DelegateCollisionsForObject(RealObject baseObject, RealObject collidingObject)
	{
		Collision collision;
		CompactLedge? baseLedge = baseObject.SurfaceManager.GetSingleConvex();
		CompactLedge? collidingLedge = collidingObject.SurfaceManager.GetSingleConvex();

		if (baseLedge != null && collidingLedge != null)
		{
			CompactTriangle baseTriangle = baseLedge.FirstTriangle;
			CompactTriangle collidingTriangle = collidingLedge.FirstTriangle;

			PhysicsEnvironment environment = baseObject.Environment;

			MinDistance minDistance;
			if (!baseLedge.IsTerminal() || !collidingLedge.IsTerminal())
			{
				minDistance = new RecursiveMinDistance(environment, this);
			}
			else
			{
				minDistance = new MinDistance(environment, this);
			}
			minDistance.InitializeMinDistance(baseObject, collidingObject, baseTriangle.FirstEdge, collidingTriangle.FirstEdge);
			collision = minDistance;
		}
		else
		{
			collision = new ObjectPairWatcher(this, baseObject, collidingObject);
		}

		OctreeElement baseOctreeElement = baseObject.RequiredOctreeEntry;
		OctreeElement collidingOctreeElement = collidingObject.RequiredOctreeEntry;
		baseOctreeElement.AddObjectPairCollision(collision);
		collidingOctreeElement.AddObjectPairCollision(collision);
		return collision;
	}
}
