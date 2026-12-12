using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxMeshAppearance : FxPooledAppearance<MeshParticle>
{
    internal FxMeshAppearanceProperties MeshProperties => (FxMeshAppearanceProperties)Properties;

    internal override FxPool<MeshParticle> Pool => _renderer.MeshPool;

    internal override FxNodeProperties CreateProperties() => new FxMeshAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FxMeshAppearance());

    internal override FxPooledAppearance<MeshParticle> OwnerOf(MeshParticle particle) => particle.Owner;

    internal override void SetOwner(MeshParticle particle) => particle.Owner = this;

    private Transform ParticleTransform(in Vector position, float ageFraction) =>
        _world * new Transform(position) * MeshProperties.ParticleTransform.Sample(_parameter, ageFraction);

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan)
    {
        FxPool<MeshParticle> pool = Pool;
        if (pool.FreeCount == 0)
        {
            MeshParticle? oldest = pool.Oldest;
            if (oldest == null)
            {
                return;
            }
            oldest.Owner.EraseParticle(oldest);
        }
        IFxMeshFactory? factory = _renderer.Runtime.MeshFactory;
        if (factory == null)
        {
            return;
        }
        FxMeshAppearanceProperties properties = MeshProperties;
        IFxMesh? mesh = factory.Create(properties.MeshName, _world.RotateTranslate(motion.Position));
        if (mesh == null)
        {
            return;
        }
        if (properties.UseParticleTransform)
        {
            mesh.Transform = ParticleTransform(motion.Position, particleAge / particleLifeSpan);
        }
        MeshParticle particle = NewParticle(motion, particleAge, particleLifeSpan)!;
        particle.Mesh = mesh;
    }

    internal override MeshParticle? EraseParticle(MeshParticle particle)
    {
        MeshParticle? following = base.EraseParticle(particle);
        particle.Mesh?.Destroy();
        particle.Mesh = null;
        return following;
    }

    public override bool GetBoundingSphere(out FxSphere sphere) => BoundParticles(out sphere, _ => 0.0f, lastFirst: false);

    public override void UpdateTransform(in Transform parentTransform)
    {
        base.UpdateTransform(parentTransform);
        bool useParticleTransform = MeshProperties.UseParticleTransform;
        for (MeshParticle? particle = _particles.Head; particle != null; particle = particle.Next)
        {
            IFxMesh? mesh = particle.Mesh;
            if (mesh == null)
            {
                continue;
            }
            if (useParticleTransform)
            {
                mesh.Transform = ParticleTransform(particle.Motion.Position, particle.Age / particle.LifeSpan);
            }
            else
            {
                Transform transform = mesh.Transform;
                transform.Translation = _world.RotateTranslate(particle.Motion.Position);
                mesh.Transform = transform;
            }
        }
    }

    public override void Update(float seconds)
    {
        StartUpdate(seconds, _particles.Head != null);
        ApplyFields(_particles.Head);
        MeshParticle? particle = _particles.Head;
        while (particle != null)
        {
            particle.Age += seconds;
            if (particle.Age > particle.LifeSpan)
            {
                particle = EraseParticle(particle);
            }
            else
            {
                particle.Motion.Position = particle.Motion.Position + particle.Motion.Velocity * seconds;
                particle.Mesh!.Update(seconds);
                particle = particle.Next;
            }
        }
    }

    public override void Draw()
    {
        for (MeshParticle? particle = _particles.Head; particle != null; particle = particle.Next)
        {
            particle.Mesh!.Render(_renderer.Camera!);
        }
    }
}
