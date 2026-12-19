using System.Diagnostics.CodeAnalysis;

namespace Liberty.Physics.Simulation;

internal class PhysicsObject
{
	public ObjectType Type;

	internal PhysicsObject? _nextInCluster;
	internal PhysicsObject? _previousInCluster;
	internal Cluster? _fatherCluster;

	public PhysicsEnvironment Environment;
	public Polygon ToPolygon() => (Polygon)this;
	public RealObject ToReal() => (RealObject)this;
	public Ball ToBall() => (Ball)this;

	protected PhysicsObject(Cluster parentCluster)
	{
		this.Initialize(parentCluster.Environment);
		parentCluster.AddObject(this);
	}

	protected PhysicsObject(PhysicsEnvironment environment) => this.Initialize(environment);

	[MemberNotNull(nameof(Environment))]
	private void Initialize(PhysicsEnvironment environment)
	{
		_nextInCluster = _previousInCluster = null; _fatherCluster = null;
		Environment = environment;
		Type = ObjectType.None;
	}

	public virtual void Delete()
	{
		if (_fatherCluster != null)
		{
			_fatherCluster.RemoveObject(this);
		}
	}
}
