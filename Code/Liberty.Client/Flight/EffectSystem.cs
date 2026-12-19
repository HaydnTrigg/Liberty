using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Graphics;
using Liberty.Rendering.Alchemy;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Flight;

public static class EffectSystem
{
    public static float GetGenericEffectPerformance() => 1.0f - MinimumPriority;

    public static void LoadShapes()
    {
        foreach (UniqueCacheString file in s_shapeFiles)
        {
            ShapeMap.Effects.Load(file);
        }
        if (RenderHost.Started && s_meshFactory == null && EffectMeshes.CreateFactory(ref s_meshFactory))
        {
            RenderHost.Alchemy.Runtime.MeshFactory = s_meshFactory;
        }
    }

    public static void Shutdown()
    {
        RemoveAll();
        s_meshFactory = null;
        ShapeMap.Effects.Unload();
    }

    public static void AddShapeFile(string? file) => s_shapeFiles.Add(new UniqueCacheString(file));

    public static void ClearShapeFiles() => s_shapeFiles.Clear();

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

    public static void DrawList(IRenderCamera camera, float seconds, EffectType? kind)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Effects))
        {
            return;
        }

        OpenGl.PerspectiveCamera(camera);
        using ScopedState<CompareFunction> depthFunction = new(ref RenderHost.Pipeline.States.ZFunction, CompareFunction.LessEqual);
        using ScopedState<bool> dither = new(ref RenderHost.Pipeline.States.DitherEnable, false);
        QuadCache.SetGroup(new QuadGroup("effects"));

        if (RenderHost.Started)
        {
            RenderHost.Alchemy.Batching = ClientConfig.IsOptionOn(ConfigOption.BatchParticles);
        }
        RenderHost.Batcher.Sorting = false;

        if (seconds > 0.1f)
        {
            seconds = 0.1f;
        }

        if ((kind == null || kind < EffectType.CustomEffects) && ClientConfig.IsOptionOn(ConfigOption.Particles) && RenderHost.Started && RenderHost.Alchemy.Begin())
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
            using ScopedState<CompareFunction> flushDepthFunction = new(ref RenderHost.Pipeline.States.ZFunction, CompareFunction.LessEqual);
            using ScopedState<bool> depthWrite = new(ref RenderHost.Pipeline.States.ZWriteEnable, false);
            QuadCache.Flush(RenderHost.Pipeline, QuadCache.CurrentGroupKey);
        }
        RenderHost.Batcher.SortOrder = BinSortOrder.DepthAscending;
    }

    public static void UpdateKind(IRenderCamera camera, float seconds, EffectType kind)
    {
        EffectLink? next = s_lists[(int)kind].Tail;
        while (next != null)
        {
            Effect effect = Require(next.Effect);
            next = next.Previous;
            if (!effect.Stopped)
            {
                if (effect.AttachedInstance == null)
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

    internal static readonly List<UniqueCacheString> s_shapeFiles = [];
    internal static readonly EffectKindList[] s_lists = Arrays.New<EffectKindList>((int)EffectType.Unknown + 1);

    internal static void Unlist(Effect effect)
    {
        if (effect.Link.Effect != null)
        {
            effect.Link.Effect = null;
            s_lists[(int)effect.Kind].Remove(effect.Link);
            effect.Release();
        }
    }

    internal static IFxMeshFactory? s_meshFactory;

    public static float MinimumPriority { get; internal set; } = 1.0f;

    public class GenericEffectPerformanceOption : PerformanceOptions.CallbackClass
    {
        public GenericEffectPerformanceOption() : base("generic_effect_perf", null)
        {
        }

        public override void Apply(float setting) => MinimumPriority = 1.0f - setting;
    }
}
