using System;
using System.Collections.Generic;
using System.Numerics;
using Liberty.Graphics.FixedFunction;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed unsafe partial class RenderPipeline
{
    public enum TransformKind : uint
    {
        World,
        View,
        ModelView,
    }

    private sealed class LightSlot
    {
        public int Index;
        public bool Enabled;
        public Light Values;
    }

    private Matrix4x4 view = Matrix4x4.Identity;
    private Matrix4x4 projection = Matrix4x4.Identity;
    private readonly Matrix4x4[] worlds = new Matrix4x4[FixedFunctionConstants.Bones];
    private int worldCount = 1;
    private readonly Matrix4x4[] textureTransforms = new Matrix4x4[StageCount];
    private readonly Dictionary<nuint, LightSlot> lights = [];
    private readonly List<bool> lightIndexUsed = [];
    private Material material;

    private static Matrix4x4 Mirrored(Matrix4x4 matrix)
    {
        matrix.M13 = -matrix.M13;
        matrix.M23 = -matrix.M23;
        matrix.M33 = -matrix.M33;
        matrix.M43 = -matrix.M43;
        return matrix;
    }

    private static Matrix4x4 FromTransform(float* transform) => new(
        transform[0], transform[3], transform[6], 0,
        transform[1], transform[4], transform[7], 0,
        transform[2], transform[5], transform[8], 0,
        transform[9], transform[10], transform[11], 1);

    private static Matrix4x4 FromMatrix4(float* matrix) => Matrix4x4.Transpose(*(Matrix4x4*)matrix);

    private bool IsViewFlipped => pipelineStates[(int)PipelineState.ViewSpaceLights] == 0;

    private void ResetTransforms()
    {
        bool flip = IsViewFlipped;
        view = flip ? Mirrored(Matrix4x4.Identity) : Matrix4x4.Identity;
        Array.Fill(worlds, Matrix4x4.Identity);
        worlds[0] = flip ? Matrix4x4.Identity : Mirrored(Matrix4x4.Identity);
        worldCount = 1;
        projection = Matrix4x4.Identity;
        transformsDirty = true;
    }

    public GraphicsResult SetTransform(TransformKind which, float* transform)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        Matrix4x4 value = FromTransform(transform);
        switch (which)
        {
            case TransformKind.World:
                worlds[0] = value;
                break;
            case TransformKind.View:
                view = Mirrored(value);
                break;
            case TransformKind.ModelView:
                bool flip = IsViewFlipped;
                worlds[0] = flip ? value : Mirrored(value);
                view = flip ? Mirrored(Matrix4x4.Identity) : Matrix4x4.Identity;
                break;
            default:
                return GraphicsResult.Invalid;
        }
        transformsDirty = true;
        lightingDirty = true;
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetWorldN(uint index, float* transform)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        if (index >= FixedFunctionConstants.Bones)
        {
            Log.Once(LogSeverity.Warning, "World matrix index", $"Liberty.Graphics: world matrix {index} (the pipeline has {FixedFunctionConstants.Bones})");
            return GraphicsResult.Failed;
        }
        worlds[index] = FromTransform(transform);
        worldCount = Math.Max(worldCount, (int)index + 1);
        transformsDirty = true;
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetProjection(float* matrix)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        projection = FromMatrix4(matrix);
        transformsDirty = true;
        drawDirty = true;
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetProjection(float* matrix)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        *(Matrix4x4*)matrix = Matrix4x4.Transpose(projection);
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetOrtho(float left, float right, float bottom, float top, float nearZ, float farZ)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        projection = new Matrix4x4
        {
            M11 = 2.0f / (right - left),
            M22 = 2.0f / (top - bottom),
            M33 = 2.0f / (farZ - nearZ),
            M41 = -(right + left) / (right - left),
            M42 = -(bottom + top) / (top - bottom),
            M43 = -nearZ / (farZ - nearZ),
            M44 = 1.0f,
        };
        transformsDirty = true;
        drawDirty = true;
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetPerspective(float fieldOfViewY, float aspect, float nearZ, float farZ)
    {
        if (!buffersCreated || nearZ <= 0.0f || farZ <= 0.0f || farZ == nearZ)
        {
            return GraphicsResult.Failed;
        }
        float cotangent = 1.0f / MathF.Tan(fieldOfViewY * (MathF.PI / 180.0f));
        float inverseDepth = 1.0f / (farZ - nearZ);
        projection = new Matrix4x4
        {
            M11 = cotangent / aspect,
            M22 = cotangent,
            M33 = farZ * inverseDepth,
            M34 = 1.0f,
            M43 = -farZ * nearZ * inverseDepth,
        };
        transformsDirty = true;
        drawDirty = true;
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetTextureTransform(uint stage, float* matrix)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        if (stage >= StageCount)
        {
            return GraphicsResult.Invalid;
        }
        textureTransforms[stage] = FromMatrix4(matrix);
        stagesDirty = true;
        return GraphicsResult.Ok;
    }

    private LightSlot TrackLight(nuint key)
    {
        if (lights.TryGetValue(key, out LightSlot? slot))
        {
            return slot;
        }
        int index = lightIndexUsed.IndexOf(false);
        if (index < 0)
        {
            index = lightIndexUsed.Count;
            lightIndexUsed.Add(true);
        }
        else
        {
            lightIndexUsed[index] = true;
        }
        slot = new LightSlot { Index = index, Values = new Light { Type = LightType.Directional, Diffuse = new Vector4(1, 1, 1, 0), Direction = Vector3.UnitZ } };
        lights[key] = slot;
        return slot;
    }

    public GraphicsResult SetLight(nuint key, in Light values)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        Light light = values;
        if (light.Type == LightType.Spot && light.Theta >= light.Phi)
        {
            light.Theta = 0;
            light.Falloff = 0;
        }
        TrackLight(key).Values = light;
        lightingDirty = true;
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetLight(nuint key, out Light values)
    {
        values = default;
        if (!buffersCreated || !lights.TryGetValue(key, out LightSlot? slot))
        {
            return GraphicsResult.Failed;
        }
        values = slot.Values;
        return GraphicsResult.Ok;
    }

    public GraphicsResult DestroyLight(nuint key)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        if (lights.Remove(key, out LightSlot? slot))
        {
            lightIndexUsed[slot.Index] = false;
            lightingDirty |= slot.Enabled;
        }
        return GraphicsResult.Ok;
    }

    public GraphicsResult EnableLight(nuint key, bool enable)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        LightSlot slot = TrackLight(key);
        lightingDirty |= slot.Enabled != enable;
        slot.Enabled = enable;
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetMaterial(in Material values)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        material = values;
        lightingDirty = true;
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetMaterial(out Material values)
    {
        values = material;
        return buffersCreated ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    private void ResetLights()
    {
        foreach (LightSlot slot in lights.Values)
        {
            slot.Enabled = false;
        }
        lightingDirty = true;
    }

    private void WriteLights(ref LightingConstants constants)
    {
        List<LightSlot> enabled = [];
        foreach (LightSlot slot in lights.Values)
        {
            if (slot.Enabled)
            {
                enabled.Add(slot);
            }
        }
        enabled.Sort((left, right) => left.Index.CompareTo(right.Index));
        if (enabled.Count > FixedFunctionConstants.Lights)
        {
            Log.Once(LogSeverity.Warning, "Fixed function lights", $"Liberty.Graphics: {enabled.Count} lights on at once; the first {FixedFunctionConstants.Lights} are used");
        }

        int count = Math.Min(enabled.Count, FixedFunctionConstants.Lights);
        for (int index = 0; index < count; index++)
        {
            Light light = enabled[index].Values;
            Vector3 position = Vector3.Transform(light.Position, view);
            Vector3 direction = Vector3.TransformNormal(light.Direction, view);
            direction = direction.LengthSquared() > 0 ? Vector3.Normalize(direction) : direction;
            constants.Lights[index] = new LightConstants
            {
                Position = new Vector4(position, (float)light.Type),
                Direction = new Vector4(direction, light.Range),
                Diffuse = light.Diffuse,
                Specular = light.Specular,
                Ambient = light.Ambient,
                Attenuation = new Vector4(light.Attenuation0, light.Attenuation1, light.Attenuation2, light.Falloff),
                Spot = new Vector4(MathF.Cos(light.Theta / 2), MathF.Cos(light.Phi / 2), 0, 0),
            };
        }
        constants.LightCount = (uint)count;
    }
}
