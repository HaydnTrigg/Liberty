using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxParticleAppearance : FxPooledAppearance<EffectParticle>
{
    internal FxParticleAppearanceProperties ParticleProperties => (FxParticleAppearanceProperties)Properties;

    public override int ParticleCount => 0;

    internal override FxPool<EffectParticle> Pool => _renderer.EffectParticlePool;

    internal override FxNodeProperties CreateProperties() => new FxParticleAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FxParticleAppearance());

    internal override FxPooledAppearance<EffectParticle> OwnerOf(EffectParticle particle) => particle.Owner;

    internal override void SetOwner(EffectParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan)
    {
        FxPool<EffectParticle> pool = Pool;
        if (pool.FreeCount == 0)
        {
            EffectParticle? oldest = pool.Oldest;
            if (oldest == null)
            {
                return;
            }
            oldest.Owner.EraseParticle(oldest);
        }
        string? lifeName = ParticleProperties.LifeName;
        FxRuntime runtime = _renderer.Runtime;
        if (string.IsNullOrEmpty(lifeName) || runtime.EffectLibrary == null || runtime.NodeLibrary == null)
        {
            return;
        }
        uint id = runtime.NodeLibrary.NameHash(lifeName);
        bool created = runtime.EffectLibrary.CreateEffect(this, id, out FxEffect? effect);
        if (!created)
        {
            effect?.Release();
            return;
        }
        EffectParticle particle = NewParticle(motion, particleAge, particleLifeSpan)!;
        particle.Rotation = Quaternion.Identity;
        particle.LifeEffect = effect!;
        particle.DeathEffect = null;
        PlaceParticle(particle, 0.0f);
        if (_parameter != 0.0f)
        {
            effect!.SetParameter(_parameter);
        }
        if (_intensity != 1.0f)
        {
            effect!.SetLod(_intensity);
        }
    }

    internal override EffectParticle? EraseParticle(EffectParticle particle)
    {
        EffectParticle? following = _particles.Unlink(particle);
        _particleCount--;
        particle.LifeEffect.RemoveNodes(FxNodeKinds.All);
        particle.DeathEffect?.RemoveNodes(FxNodeKinds.All);
        particle.DeathEffect?.Release();
        particle.LifeEffect.Release();
        particle.DeathEffect = null;
        particle.LifeEffect = null!;
        Pool.Free(particle);
        return following;
    }

    public override void SetParameter(float value)
    {
        _parameter = value;
        for (EffectParticle? particle = _particles.Head; particle != null; particle = particle.Next)
        {
            particle.LifeEffect.SetParameter(value);
            particle.DeathEffect?.SetParameter(value);
        }
    }

    public override void SetIntensity(float value)
    {
        _intensity = value;
        for (EffectParticle? particle = _particles.Head; particle != null; particle = particle.Next)
        {
            particle.LifeEffect.SetLod(value);
            particle.DeathEffect?.SetLod(value);
        }
    }

    public override bool GetBoundingSphere(out FxSphere sphere)
    {
        sphere = default;
        int count = 0;
        for (EffectParticle? particle = _particles.Head; particle != null; particle = particle.Next)
        {
            foreach (FxEffect? effect in (ReadOnlySpan<FxEffect?>)[particle.LifeEffect, particle.DeathEffect])
            {
                if (effect == null || !effect.GetBounds(out FxSphere next))
                {
                    continue;
                }
                if (count == 0)
                {
                    sphere = next;
                }
                else
                {
                    FxMath.GrowSphere(ref sphere, next);
                }
                count++;
            }
        }
        return count != 0;
    }

    public override void UpdateTransform(in Transform parentTransform)
    {
        string? deathName = ParticleProperties.DeathName;
        if (!string.IsNullOrEmpty(deathName))
        {
            FxRuntime runtime = _renderer.Runtime;
            for (EffectParticle? particle = _particles.Head; particle != null; particle = particle.Next)
            {
                if (particle.DeathEffect != null || !(particle.Age > particle.LifeSpan) || runtime.EffectLibrary == null || runtime.NodeLibrary == null)
                {
                    continue;
                }
                uint id = runtime.NodeLibrary.NameHash(deathName);
                if (runtime.EffectLibrary.CreateEffect(this, id, out particle.DeathEffect))
                {
                    particle.DeathEffect!.SetTransform(FxTransformSelector.Local, new Transform(particle.Motion.Position));
                    if (_parameter != 0.0f)
                    {
                        particle.DeathEffect.SetParameter(_parameter);
                    }
                    if (_intensity != 1.0f)
                    {
                        particle.DeathEffect.SetLod(_intensity);
                    }
                }
            }
        }
        base.UpdateTransform(parentTransform);
    }

    private void PlaceParticle(EffectParticle particle, float seconds)
    {
        particle.Motion.Position = particle.Motion.Position + particle.Motion.Velocity * seconds;
        Transform local = new(particle.Motion.Position);
        if (ParticleProperties.UseDynamicRotation)
        {
            Vector velocity = particle.Motion.Velocity;
            float inverse = FastMath.InverseSquareRoot(velocity.Y * velocity.Y + velocity.X * velocity.X + velocity.Z * velocity.Z);
            Vector direction = new(velocity.X * inverse, velocity.Y * inverse, velocity.Z * inverse);
            float speed = FastMath.Length(velocity);
            Quaternion target;
            if (Math.Abs(direction.Y) < 0.99f)
            {
                target = new Quaternion(new Vector(direction.Z, 0.0f, -direction.X), (float)Math.Acos(direction.Y));
            }
            else
            {
                Quaternion turn = new(new Vector(0.0f, -direction.Z, direction.Y), (float)Math.Acos(direction.X));
                Quaternion quarter = new(new Vector(0.0f, 0.0f, 1.0f), -90.0f * MathConstants.DegreesToRadians);
                target = turn * quarter;
            }
            if (ParticleProperties.SmoothRotation)
            {
                float step;
                if (speed < 0.5f)
                {
                    target = Quaternion.Identity;
                    step = seconds + 0.01f;
                }
                else
                {
                    step = speed * seconds;
                }
                if (step > 1.0f)
                {
                    step = 1.0f;
                }
                particle.Rotation = Quaternion.Slerp(particle.Rotation, target, step);
                local.Orientation = new Matrix3(particle.Rotation);
            }
            else
            {
                local.Orientation = new Matrix3(target);
            }
        }
        particle.LifeEffect.SetTransform(FxTransformSelector.Local, local);
    }

    public override void Update(float seconds)
    {
        StartUpdate(seconds, _particles.Head != null);
        ApplyFields(_particles.Head, particle => particle.Age < particle.LifeSpan);
        EffectParticle? particle = _particles.Head;
        while (particle != null)
        {
            if (particle.Age <= particle.LifeSpan)
            {
                particle.Age += seconds;
                if (particle.Age > particle.LifeSpan)
                {
                    if (!particle.LifeEffect.LacksNodes(FxNodeKinds.All))
                    {
                        particle.LifeEffect.RemoveNodes(FxNodeKinds.Emitter);
                    }
                }
                else
                {
                    PlaceParticle(particle, seconds);
                }
            }
            else if (particle.LifeEffect.LacksNodes(FxNodeKinds.All) && (particle.DeathEffect == null || particle.DeathEffect.LacksNodes(FxNodeKinds.All)))
            {
                particle = EraseParticle(particle);
                continue;
            }
            particle = particle.Next;
        }
    }
}
