using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public static class EffectSystem
{
    public static float GetMinimumPriority()
    {
        return s_minimumPriority;
    }

    public static float GetGenericEffectPerformance()
    {
        return 1.0f - s_minimumPriority;
    }

    public static void LoadShapes()
    {
        foreach (UniqueCacheString file in s_shapeFiles)
        {
            ShapeMap.Effects.Load(file, null);
        }
        if (RenderHost.Alchemy != null && s_meshFactory == null && EffectMeshes.CreateFactory(ref s_meshFactory))
        {
            RenderHost.Alchemy.Runtime.MeshFactory = s_meshFactory;
        }
    }

    public static void Shutdown()
    {
        RemoveAll();
        s_meshFactory = null;
        ShapeMap.Effects.Unload();
        ParticleHeap().Shrink();
    }

    public static void AddShapeFile(string? file)
    {
        s_shapeFiles.Add(new UniqueCacheString(file));
    }

    public static void ClearShapeFiles()
    {
        s_shapeFiles.Clear();
    }

    public static void RemoveAll()
    {
        foreach (EffectKindList list in s_lists)
        {
            while (list.Tail != null)
            {
                Effect effect = Require(list.Tail.Effect);
                effect.Stop();
                Unlist(effect);
            }
        }
    }

    public static void DrawList(global::Liberty.Engine.Cameras.IRenderCamera camera, float seconds, EffectType? kind)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Effects))
        {
            return;
        }

        OpenGl.PerspectiveCamera(camera);
        using global::Liberty.Graphics.ScopedRenderState depthFunction = global::Liberty.Graphics.ScopedRenderState.SetZFunction(RenderHost.Pipeline, global::Liberty.Graphics.CompareFunction.LessEqual);
        using global::Liberty.Graphics.ScopedRenderState dither = global::Liberty.Graphics.ScopedRenderState.SetDitherEnable(RenderHost.Pipeline, false);
        QuadCache.SetGroup(new QuadGroup("effects"));

        if (RenderHost.Alchemy != null)
        {
            RenderHost.Alchemy.Batching = ClientConfig.IsOptionOn(ConfigOption.BatchParticles);
        }
        RenderHost.Batcher.SetBinPriority(1, -1);

        if (seconds > 0.1f)
        {
            seconds = 0.1f;
        }

        if ((kind == null || kind < EffectType.CustomEffects) && ClientConfig.IsOptionOn(ConfigOption.Particles) && RenderHost.Alchemy != null && RenderHost.Alchemy.Begin())
        {
            if (kind is EffectType only)
            {
                UpdateKind(camera, seconds, only);
            }
            else
            {
                for (EffectType effectKind = EffectType.None; effectKind < EffectType.CustomEffects; effectKind++)
                {
                    UpdateKind(camera, seconds, effectKind);
                }
            }
            RenderHost.Alchemy.End();
        }

        if (kind == null)
        {
            bool beams = BeamEffect.s_aliveCount != 0 && BeamEffect.s_texture != null;
            if (beams)
            {
                BeamEffect.Builder.Reset();
            }
            for (EffectType effectKind = EffectType.CodeProjectileEffect; effectKind <= EffectType.Flashlight; effectKind++)
            {
                UpdateKind(camera, seconds, effectKind);
            }
            if (beams)
            {
                BeamEffect.DrawBatch(camera);
            }
        }

        {
            using global::Liberty.Graphics.ScopedRenderState flushDepthFunction = global::Liberty.Graphics.ScopedRenderState.SetZFunction(RenderHost.Pipeline, global::Liberty.Graphics.CompareFunction.LessEqual);
            using global::Liberty.Graphics.ScopedRenderState depthWrite = global::Liberty.Graphics.ScopedRenderState.SetZWriteEnable(RenderHost.Pipeline, false);
            QuadCache.Flush(RenderHost.Pipeline, QuadCache.CurrentGroupKey);
        }
        RenderHost.Batcher.SetBinSortOrder(1, global::Liberty.Rendering.Materials.BinSortOrder.DepthAscending);
    }

    public static void UpdateKind(global::Liberty.Engine.Cameras.IRenderCamera camera, float seconds, EffectType kind)
    {
        EffectLink? next = s_lists[(int)kind].Tail;
        while (next != null)
        {
            Effect effect = Require(next.Effect);
            next = next.Previous;
            if (!effect.Stopped)
            {
                if (effect.AttachedInstance == -1)
                {
                    effect.Transform.Translation += effect.Velocity * seconds;
                }
                bool seen = effect.UpdateVisibility(seconds, camera);
                if (!EffectTypes.Require(effect.Kind).ExistOffscreen && !seen)
                {
                    effect.StopOwn();
                }
                else if (effect.Update(seconds, camera) && seen)
                {
                    effect.Draw(camera);
                }
                if (effect.Stopped || !effect.IsActive())
                {
                    Unlist(effect);
                }
            }
            else
            {
                Unlist(effect);
            }
        }
    }

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.effect_shape");
        census.Integer("effect_shape.file.count", s_shapeFiles.Count);
        for (int fileIndex = 0; fileIndex < s_shapeFiles.Count; fileIndex++)
        {
            using CensusScope scope = new(census, $"effect_shape.file[{(uint)fileIndex}]");
            census.Text("", ClientCensus.DataPath(s_shapeFiles[fileIndex].Value));
        }
        ClientCensus.WriteShapeMap(census, "effect_shape", ShapeMap.Effects);
    }

    internal static List<UniqueCacheString> s_shapeFiles = [];
    internal static EffectKindList[] s_lists = Arrays.New<EffectKindList>((int)EffectType.Unknown + 1);

    internal static void Unlist(Effect effect)
    {
        if (effect.Link.Effect != null)
        {
            effect.Link.Effect = null;
            s_lists[(int)effect.Kind].Remove(effect.Link);
            effect.Release();
        }
    }

    internal static global::Liberty.Rendering.Alchemy.IFxMeshFactory? s_meshFactory;

    internal static Heap? s_particleHeap;

    internal static Heap ParticleHeap()
    {
        s_particleHeap ??= new Heap();
        return s_particleHeap;
    }

    internal static float s_minimumPriority = 1.0f;

    public class GenericEffectPerformanceOption : PerformanceOptions.CallbackClass
    {
        public GenericEffectPerformanceOption() : base("generic_effect_perf", null)
        {
        }

        public override void Apply(float setting)
        {
            s_minimumPriority = 1.0f - setting;
        }
    }
}
