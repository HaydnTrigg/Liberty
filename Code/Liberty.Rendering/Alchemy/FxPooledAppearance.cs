using System;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxPooledAppearance<TParticle> : FxAppearance where TParticle : FxParticle<TParticle>, new()
{
    internal readonly FxParticleChain<TParticle> _particles = new();
    internal int _particleCount;

    public override int ParticleCount => _particleCount;

    internal abstract FxPool<TParticle> Pool { get; }

    internal bool MakeRoom()
    {
        if (Pool.FreeCount == 0)
        {
            TParticle? oldest = Pool.Oldest;
            if (oldest == null)
            {
                return false;
            }
            oldest.Owner.EraseParticle(oldest);
        }
        return true;
    }

    internal TParticle? NewParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan, bool atFront = false) =>
        MakeRoom() ? AddParticle(motion, particleAge, particleLifeSpan, atFront) : null;

    internal TParticle AddParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan, bool atFront = false)
    {
        TParticle particle = Pool.Allocate();
        particle.Owner = this;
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
        TParticle? last = _particles.Tail;
        if (first == null || last == null)
        {
            return false;
        }
        sphere = new FxSphere(first.Motion.Position, radius(first));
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
            for (TParticle? particle = first.Next; particle != null && particle != last; particle = particle.Next)
            {
                FxMath.GrowSphere(ref sphere, new FxSphere(particle.Motion.Position, radius(particle)));
            }
        }
        sphere.Center = _world.RotateTranslate(sphere.Center);
        return true;
    }
}
