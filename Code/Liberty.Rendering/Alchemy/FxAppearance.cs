using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Rendering.Interop;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxAppearance : FxNode
{
    internal readonly List<FxField> fields = [];
    private int emitters;

    internal FxAppearance? batchNext;

    public override int ClassId => 100;

    public abstract int ParticleCount { get; }

    internal virtual int VertexCount => 0;

    internal virtual int IndexCount => 0;

    internal TAppearance CloneAppearance<TAppearance>(TAppearance node) where TAppearance : FxAppearance
    {
        CloneInto(node);
        foreach (FxField field in fields)
        {
            field.AddReference();
            node.fields.Add(field);
        }
        return node;
    }

    internal virtual bool BeginBatch(int vertexCount, int indexCount) => true;

    internal virtual void SubmitBatch()
    {
    }

    internal virtual void AppendToBatch()
    {
    }

    internal void AttachField(FxField field)
    {
        field.AddReference();
        fields.Add(field);
    }

    internal void BeginEmission()
    {
        foreach (FxField field in fields)
        {
            field.Prepare(this);
        }
    }

    internal bool AdmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan)
    {
        if (particleLifeSpan < 0.01)
        {
            return false;
        }
        FxParticleMotion particle = motion;
        float fieldAge = particleAge;
        foreach (FxField field in fields)
        {
            field.Affect(ref particle, ref fieldAge);
            if (fieldAge != particleAge && fieldAge > particleLifeSpan)
            {
                return false;
            }
        }
        return true;
    }

    internal abstract void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan);

    internal void EndEmission()
    {
        foreach (FxField field in fields)
        {
            field.EndPass();
        }
    }

    internal void AddEmitter() => emitters++;

    internal void RemoveEmitter() => emitters--;

    internal void StartUpdate(float seconds, bool hasParticles)
    {
        age += seconds;
        if (emitters == 0 && !hasParticles)
        {
            flags |= FxNodeFlags.Expired;
        }
    }

    internal void ApplyFields<TParticle>(TParticle? first, Func<TParticle, bool>? admit = null) where TParticle : FxParticle<TParticle>
    {
        int index = 0;
        while (index < fields.Count)
        {
            FxField field = fields[index];
            if (field.IsDetached)
            {
                fields.RemoveAt(index);
                field.Release();
                continue;
            }
            field.Prepare(this);
            for (TParticle? particle = first; particle != null; particle = particle.Next)
            {
                if (admit == null || admit(particle))
                {
                    field.Affect(ref particle.Motion, ref particle.Age);
                }
            }
            field.EndPass();
            index++;
        }
    }

    internal override void Destroy()
    {
        foreach (FxField field in fields)
        {
            field.Release();
        }
        fields.Clear();
    }

    internal static void FlipFrame(ref TextureFrame frame, uint flags)
    {
        if ((flags & FxAppearanceFlags.FlipTexU) != 0)
        {
            (frame.U0, frame.U1) = (frame.U1, frame.U0);
        }
        if ((flags & FxAppearanceFlags.FlipTexV) != 0)
        {
            (frame.V0, frame.V1) = (frame.V1, frame.V0);
        }
    }

    internal void SetBatchState(FxBlendPair blend, in TextureFrame frame, in Transform modelView)
    {
        RenderPipeline pipeline = renderer.Pipeline;
        pipeline.SetRenderState(RenderState.SourceBlend, blend.Source);
        pipeline.SetRenderState(RenderState.DestinationBlend, blend.Destination);
        pipeline.SetTexture(0, frame.Texture);
        PipelineAccess.SetModelView(pipeline, modelView);
    }

    internal void DrawBatched(int queue)
    {
        if (renderer.Batching)
        {
            renderer.AddToBatch(queue, this);
            return;
        }
        if (BeginBatch(VertexCount, IndexCount))
        {
            AppendToBatch();
            SubmitBatch();
        }
    }
}

internal abstract class FxPooledAppearance<TParticle> : FxAppearance where TParticle : FxParticle<TParticle>, new()
{
    internal readonly FxParticleChain<TParticle> particles = new();
    internal int particleCount;

    public override int ParticleCount => particleCount;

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
        particleCount++;
        if (atFront)
        {
            particles.PushFront(particle);
        }
        else
        {
            particles.PushBack(particle);
        }
        return particle;
    }

    internal abstract FxPooledAppearance<TParticle> OwnerOf(TParticle particle);

    internal abstract void SetOwner(TParticle particle);

    internal virtual TParticle? EraseParticle(TParticle particle)
    {
        TParticle? following = particles.Unlink(particle);
        particleCount--;
        Pool.Free(particle);
        return following;
    }

    internal void AdvanceParticles(float seconds)
    {
        TParticle? particle = particles.Head;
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
        TParticle? particle = particles.Head;
        while (particle != null)
        {
            particle = EraseParticle(particle);
        }
        base.Destroy();
    }

    internal bool BoundParticles(out FxSphere sphere, Func<TParticle, float> radius, bool lastFirst = true)
    {
        sphere = default;
        TParticle? first = particles.Head;
        if (first == null)
        {
            return false;
        }
        sphere = new FxSphere(first.Motion.Position, radius(first));
        TParticle last = particles.Tail!;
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
        sphere.Center = world.RotateTranslate(sphere.Center);
        return true;
    }
}
