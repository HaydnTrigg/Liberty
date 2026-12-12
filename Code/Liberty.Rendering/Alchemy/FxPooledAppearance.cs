using System;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxPooledAppearance<TParticle> : FxAppearance where TParticle : FxParticle<TParticle>, new()
{
    internal readonly FxParticleChain<TParticle> _particles = new();
    internal int _particleCount;

    public override int ParticleCount => _particleCount;

    internal abstract FxPool<TParticle> Pool { get; }

    internal TParticle? NewParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan, bool atFront = false)
    {
        FxPool<TParticle> pool = Pool;
        if (pool.FreeCount == 0)
        {
            TParticle? oldest = pool.Oldest;
            if (oldest == null)
            {
                return null;
            }
            OwnerOf(oldest).EraseParticle(oldest);
        }
        TParticle particle = pool.Allocate();
        SetOwner(particle);
        particle.Motion = motion;
        particle.Age = particleAge;
        particle.LifeSpan = particleLifeSpan;
        particle.InverseLifeSpan = 1.0f / particleLifeSpan;
        _particleCount++;
        if (atFront)
        {
            _particles.PushFront(particle);
        }
        else
        {
            _particles.PushBack(particle);
        }
        return particle;
    }

    internal abstract FxPooledAppearance<TParticle> OwnerOf(TParticle particle);

    internal abstract void SetOwner(TParticle particle);

    internal virtual TParticle? EraseParticle(TParticle particle)
    {
        TParticle? following = _particles.Unlink(particle);
        _particleCount--;
        Pool.Free(particle);
        return following;
    }

    internal void AdvanceParticles(float seconds)
    {
        TParticle? particle = _particles.Head;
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
                particle = particle.Next;
            }
        }
    }

    internal override void Destroy()
    {
        TParticle? particle = _particles.Head;
        while (particle != null)
        {
            particle = EraseParticle(particle);
        }
        base.Destroy();
    }

    internal bool BoundParticles(out FxSphere sphere, Func<TParticle, float> radius, bool lastFirst = true)
    {
        sphere = default;
        TParticle? first = _particles.Head;
        if (first == null)
        {
            return false;
        }
        sphere = new FxSphere(first.Motion.Position, radius(first));
        TParticle last = _particles.Tail!;
        if (!lastFirst)
        {
            for (TParticle? particle = first.Next; particle != null; particle = particle.Next)
            {
                FxMath.GrowSphere(ref sphere, new FxSphere(particle.Motion.Position, radius(particle)));
            }
        }
        else if (first != last)
        {
            FxMath.GrowSphere(ref sphere, new FxSphere(last.Motion.Position, radius(last)));
            for (TParticle? particle = first.Next; particle != last; particle = particle!.Next)
            {
                FxMath.GrowSphere(ref sphere, new FxSphere(particle!.Motion.Position, radius(particle)));
            }
        }
        sphere.Center = _world.RotateTranslate(sphere.Center);
        return true;
    }
}
