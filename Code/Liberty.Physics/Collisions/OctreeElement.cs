using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class OctreeElement : HullListener
{
	public OctreeNode? Node;

	public HullManager? HullManager;

	public FloatPoint Center;

	public float Radius;

	public RealObject RealObject;

	public IndexedVectorList<Collision> ObjectPairCollisions;

	public void Delete() => Destruct();

	public OctreeElement(RealObject realObject)
	{
		ObjectPairCollisions = new IndexedVectorList<Collision>(16);
		this.Node = null;
		this.Center.SetToZero();
		this.Radius = -1.0f;
		this.RealObject = realObject;
		this.HullManager = null;
		return;
	}

	protected virtual void Destruct()
	{
		if (HullManager != null)
		{
			HullManager.RemoveSynapse(this);
			HullManager = null;
		}
		this.RealObject.GetEnvironment().FireObjectIsRemovedFromCollisionDetection(RealObject);
		this.RealObject.GetEnvironment().GetOctreeManager().RemoveOctreeElement(this);
	}

	public void AddToHullManager(HullManager hullManager, float hullTime)
	{
		PhysicsTime currentTime = RealObject.GetEnvironment().GetCurrentTime();
		if (HullManager != null)
		{
			HullManager.UpdateSynapse(this, currentTime, hullTime);
			return;
		}
		HullManager = hullManager;
		hullManager.InsertSynapse(this, currentTime, hullTime);
	}

	public override HullElementType GetHullElementType() { return HullElementType.ObjectPairConnector; }

	public override void HullManagerIsGoingToBeDeletedEvent()
	{
		Delete();
	}

	public override void HullLimitExceededEvent(float hullIntrusionValue)
	{
		RealObject.GetEnvironment().GetMinDistanceManager().RecheckOctreeElement(RealObject);
	}

	public void AddObjectPairCollision(Collision collision)
	{
		ObjectPairCollisions.Add(collision);
	}

	public void RemoveObjectPairCollision(Collision collision)
	{
		ObjectPairCollisions.RemoveAndAllowResort(collision);
	}
}
