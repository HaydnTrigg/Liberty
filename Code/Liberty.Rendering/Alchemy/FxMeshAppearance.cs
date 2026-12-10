using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class MeshParticle : FxParticle<MeshParticle>
{
    public FxMeshAppearance Owner = null!;

    public IFxMesh? Mesh;
}

internal sealed class FxMeshAppearanceProperties : FxAppearanceProperties
{
    public readonly FxAnimatedTransform ParticleTransform = new();

    public int MeshId;

    public string? MeshName = "";

    public bool UseParticleTransform;

    public override bool SetBool(uint key, bool value)
    {
        if (key != FxPropertyKeys.MeshAppUseParticleTransform)
        {
            return false;
        }
        UseParticleTransform = value;
        return true;
    }

    public override bool SetInt(uint key, int value)
    {
        if (key != FxPropertyKeys.MeshAppMeshId)
        {
            return false;
        }
        MeshId = value;
        return true;
    }

    public override bool SetString(uint key, string? value)
    {
        if (key != FxPropertyKeys.MeshAppMeshName)
        {
            return base.SetString(key, value);
        }
        MeshName = value;
        return true;
    }

    public override FxAnimatedTransform? GetTransform(uint key) => key == FxPropertyKeys.MeshAppParticleTransform ? ParticleTransform : base.GetTransform(key);
}

internal sealed class FxMeshAppearance : FxPooledAppearance<MeshParticle>
{
    internal FxMeshAppearanceProperties MeshProperties => (FxMeshAppearanceProperties)Properties;

    internal override FxPool<MeshParticle> Pool => renderer.MeshPool;

    internal override FxNodeProperties CreateProperties() => new FxMeshAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FxMeshAppearance());

    internal override FxPooledAppearance<MeshParticle> OwnerOf(MeshParticle particle) => particle.Owner;

    internal override void SetOwner(MeshParticle particle) => particle.Owner = this;

    private Transform ParticleTransform(in Vector position, float t) =>
        world * new Transform(position) * MeshProperties.ParticleTransform.Sample(parameter, t);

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
        IFxMeshFactory? factory = renderer.Runtime.MeshFactory;
        if (factory == null)
        {
            return;
        }
        FxMeshAppearanceProperties properties = MeshProperties;
        IFxMesh? mesh = factory.Create(properties.MeshId, properties.MeshName, world.RotateTranslate(motion.Position));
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

    public override void UpdateTransform(float seconds, in Transform parentTransform)
    {
        base.UpdateTransform(seconds, parentTransform);
        bool useParticleTransform = MeshProperties.UseParticleTransform;
        for (MeshParticle? particle = particles.Head; particle != null; particle = particle.Next)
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
                transform.Translation = world.RotateTranslate(particle.Motion.Position);
                mesh.Transform = transform;
            }
        }
    }

    public override void Update(float seconds)
    {
        StartUpdate(seconds, particles.Head != null);
        ApplyFields(particles.Head);
        MeshParticle? particle = particles.Head;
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
        for (MeshParticle? particle = particles.Head; particle != null; particle = particle.Next)
        {
            particle.Mesh!.Render(renderer.Camera!);
        }
    }
}
