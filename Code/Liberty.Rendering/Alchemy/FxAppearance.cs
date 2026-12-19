using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxAppearance : FxNode
{
    internal readonly List<FxField> _fields = [];
    private int _emitters;

    internal FxAppearance? _batchNext;

    public override int ClassId => 100;

    public abstract int ParticleCount { get; }

    internal virtual int VertexCount => 0;

    internal virtual int IndexCount => 0;

    internal TAppearance CloneAppearance<TAppearance>(TAppearance node) where TAppearance : FxAppearance
    {
        CloneInto(node);
        foreach (FxField field in _fields)
        {
            field.AddReference();
            node._fields.Add(field);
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
        _fields.Add(field);
    }

    internal void BeginEmission()
    {
        foreach (FxField field in _fields)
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
        foreach (FxField field in _fields)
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
        foreach (FxField field in _fields)
        {
            field.EndPass();
        }
    }

    internal void AddEmitter() => _emitters++;

    internal void RemoveEmitter() => _emitters--;

    internal void StartUpdate(float seconds, bool hasParticles)
    {
        _age += seconds;
        if (_emitters == 0 && !hasParticles)
        {
            _expired = true;
        }
    }

    internal void ApplyFields<TParticle>(TParticle? first, Func<TParticle, bool>? admit = null) where TParticle : FxParticle<TParticle>, new()
    {
        int index = 0;
        while (index < _fields.Count)
        {
            FxField field = _fields[index];
            if (field.IsDetached)
            {
                _fields.RemoveAt(index);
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
        foreach (FxField field in _fields)
        {
            field.Release();
        }
        _fields.Clear();
    }

    internal static void FlipFrame(ref TextureFrame frame, FxTexturedProperties properties)
    {
        if (properties.FlipTextureU)
        {
            (frame.U0, frame.U1) = (frame.U1, frame.U0);
        }
        if (properties.FlipTextureV)
        {
            (frame.V0, frame.V1) = (frame.V1, frame.V0);
        }
    }

    internal void SetBatchState(FxBlendPair blend, in TextureFrame frame, in Transform modelView)
    {
        RenderPipeline pipeline = Renderer.Pipeline;
        pipeline.States.SourceBlend = blend.Source;
        pipeline.States.DestinationBlend = blend.Destination;
        pipeline.SetTexture(0, frame.Texture);
        pipeline.SetModelView(modelView);
    }

    internal void DrawBatched(FxBatchQueue queue)
    {
        if (Renderer.Batching)
        {
            Renderer.AddToBatch(queue, this);
            return;
        }
        if (BeginBatch(VertexCount, IndexCount))
        {
            AppendToBatch();
            SubmitBatch();
        }
    }
}
