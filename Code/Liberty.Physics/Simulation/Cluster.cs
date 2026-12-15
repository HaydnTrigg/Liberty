namespace Liberty.Physics.Simulation;

internal class Cluster : PhysicsObject
{
	internal PhysicsObject? _firstChild;

	internal Cluster(PhysicsEnvironment environment) : base(environment)
	{
		_firstChild = null;
		this.SetType(ObjectType.Cluster);
	}

	protected override void Destruct()
	{
		while (_firstChild != null)
		{
			_firstChild.Delete();
		}
		base.Destruct();
	}

	internal void AddObject(PhysicsObject physicsObject)
	{
		physicsObject._nextInCluster = _firstChild;
		physicsObject._previousInCluster = null;
		if (_firstChild != null)
		{
			_firstChild._previousInCluster = physicsObject;
		}
		_firstChild = physicsObject;
		physicsObject._fatherCluster = this;
	}

	internal void RemoveObject(PhysicsObject physicsObject)
	{
		if (physicsObject._previousInCluster == null)
		{
			_firstChild = physicsObject._nextInCluster;
		}
		else
		{
			physicsObject._previousInCluster._nextInCluster = physicsObject._nextInCluster;
		}

		if (physicsObject._nextInCluster != null)
		{
			physicsObject._nextInCluster._previousInCluster = physicsObject._previousInCluster;
		}
	}
}
