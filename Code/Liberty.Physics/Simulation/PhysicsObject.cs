using System.Diagnostics.CodeAnalysis;

namespace Liberty.Physics.Simulation;

internal class PhysicsObject
{
	internal ObjectType _objectType;

	internal PhysicsObject? _nextInCluster;
	internal PhysicsObject? _previousInCluster;
	internal Cluster? _fatherCluster;

	protected void SetType(ObjectType objectType) { _objectType = objectType; }

	public PhysicsEnvironment Environment;
	public ObjectType GetObjectType() { return _objectType; }
	public PhysicsEnvironment GetEnvironment() { return Environment; }
	public Polygon ToPolygon() { return (Polygon)this; }
	public RealObject ToReal() { return (RealObject)this; }
	public Ball ToBall() { return (Ball)this; }

	protected PhysicsObject(Cluster parentCluster)
	{
		this.Initialize(parentCluster.Environment);
		parentCluster.AddObject(this);
	}

	protected PhysicsObject(PhysicsEnvironment environment)
	{
		this.Initialize(environment);
	}

	[MemberNotNull(nameof(Environment))]
	private void Initialize(PhysicsEnvironment environment)
	{
		_nextInCluster = _previousInCluster = null; _fatherCluster = null;
		Environment = environment;
		this.SetType(ObjectType.None);
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		if (_fatherCluster != null)
		{
			_fatherCluster.RemoveObject(this);
		}
	}
}
