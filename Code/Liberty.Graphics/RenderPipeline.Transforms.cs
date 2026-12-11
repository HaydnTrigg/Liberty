using System;
using System.Collections.Generic;
using System.Numerics;
using Liberty.Graphics.FixedFunction;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed partial class RenderPipeline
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
    private Matrix4x4 world = Matrix4x4.Identity;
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

    private static Matrix4x4 FromTransform(ReadOnlySpan<float> transform) => new(
        transform[0], transform[3], transform[6], 0,
        transform[1], transform[4], transform[7], 0,
        transform[2], transform[5], transform[8], 0,
        transform[9], transform[10], transform[11], 1);

    private static Matrix4x4 FromMatrix4(ReadOnlySpan<float> matrix) => new(
        matrix[0], matrix[4], matrix[8], matrix[12],
        matrix[1], matrix[5], matrix[9], matrix[13],
        matrix[2], matrix[6], matrix[10], matrix[14],
        matrix[3], matrix[7], matrix[11], matrix[15]);

    private bool IsViewFlipped => pipelineStates[(int)PipelineState.ViewSpaceLights] == 0;

    private void ResetTransforms()
    {
        bool flip = IsViewFlipped;
        view = flip ? Mirrored(Matrix4x4.Identity) : Matrix4x4.Identity;
        world = flip ? Matrix4x4.Identity : Mirrored(Matrix4x4.Identity);
        projection = Matrix4x4.Identity;
        transformsDirty = true;
    }

    public GraphicsResult SetTransform(TransformKind which, ReadOnlySpan<float> transform)
    {
        Checked(transform, 12);
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        Matrix4x4 value = FromTransform(transform);
        switch (which)
        {
            case TransformKind.World:
                world = value;
                break;
            case TransformKind.View:
                view = Mirrored(value);
                break;
            case TransformKind.ModelView:
                bool flip = IsViewFlipped;
                world = flip ? value : Mirrored(value);
                view = flip ? Mirrored(Matrix4x4.Identity) : Matrix4x4.Identity;
                break;
            default:
                return GraphicsResult.Invalid;
        }
        transformsDirty = true;
        lightingDirty = true;
        return GraphicsResult.Ok;
    }

    public void SetProjection(ReadOnlySpan<float> matrix)
    {
        Checked(matrix, 16);
        if (!buffersCreated)
        {
            return;
        }
        projection = FromMatrix4(matrix);
        transformsDirty = true;
        drawDirty = true;
    }

    public void GetProjection(Span<float> matrix)
    {
        if (matrix.Length < 16)
        {
            throw new ArgumentException("16 values are needed", nameof(matrix));
        }
        if (!buffersCreated)
        {
            return;
        }
        Matrix4x4 transposed = Matrix4x4.Transpose(projection);
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                matrix[row * 4 + column] = transposed[row, column];
            }
        }
    }

    private static void Checked(ReadOnlySpan<float> values, int count)
    {
        if (values.Length < count)
        {
            throw new ArgumentException($"{count} values are needed", nameof(values));
        }
    }

    public void SetOrtho(float left, float right, float bottom, float top, float nearZ, float farZ)
    {
        if (!buffersCreated)
        {
            return;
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
    }

    public void SetPerspective(float fieldOfViewY, float aspect, float nearZ, float farZ)
    {
        if (!buffersCreated || nearZ <= 0.0f || farZ <= 0.0f || farZ == nearZ)
        {
            return;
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
    }

    public void SetTextureTransform(uint stage, ReadOnlySpan<float> matrix)
    {
        Checked(matrix, 16);
        if (!buffersCreated)
        {
            return;
        }
        if (stage >= StageCount)
        {
            return;
        }
        textureTransforms[stage] = FromMatrix4(matrix);
        stagesDirty = true;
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

    public GraphicsResult IsLight(nuint key) =>
        buffersCreated && lights.ContainsKey(key) ? GraphicsResult.Ok : GraphicsResult.Failed;

    public void DestroyLight(nuint key)
    {
        if (!buffersCreated)
        {
            return;
        }
        if (lights.Remove(key, out LightSlot? slot))
        {
            lightIndexUsed[slot.Index] = false;
            lightingDirty |= slot.Enabled;
        }
    }

    public void EnableLight(nuint key, bool enable)
    {
        if (!buffersCreated)
        {
            return;
        }
        LightSlot slot = TrackLight(key);
        lightingDirty |= slot.Enabled != enable;
        slot.Enabled = enable;
    }

    public void SetMaterial(in Material values)
    {
        if (!buffersCreated)
        {
            return;
        }
        material = values;
        lightingDirty = true;
    }

    public void GetMaterial(out Material values)
    {
        values = material;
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
