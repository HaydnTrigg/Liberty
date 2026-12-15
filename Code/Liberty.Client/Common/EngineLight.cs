using System;
using Liberty.Platform;

namespace Liberty.Client.Common;

public class EngineLight
{
    public nuint LightKey;
    private static nuint s_lastLightKey;

    public float GetRange()
    {
        return Light.Range;
    }

    public EngineLight? NextActive;
    public EngineLight? PreviousActive;
    public global::Liberty.Engine.Thorn.D3DLight Light;
    public Transform Transform = Transform.Identity;
    public Vector Color;
    public LightType Type;
    public bool EffectOwned = false;
    public bool Animated = false;
    public bool AddedToPipeline = false;
    public bool Enabled = false;
    public bool Active = false;
    public bool HasFixedValues = false;
    public Graph? AmbientCurve;
    public Graph? AttenuationCurve;
    public Graph? ColorCurve;
    public float ColorPeriod;

    public static void DisableAll()
    {
        for (EngineLight? light = s_activeLights.First; light != null; light = light.NextActive)
        {
            RenderHost.Pipeline.EnableLight(light.LightKey, false);
            light.Active = false;
        }
        s_activeLights.First = null;
        s_activeLights.Last = null;
    }

    public static void SetAmbient(global::Liberty.Client.Common.Rgb color)
    {
        RenderHost.Pipeline.SetAmbient(0xFF000000u | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B);
    }

    public static void GetAmbient(byte[] color)
    {
        if (color != null)
        {
            global::Liberty.Graphics.StateValue ambient;
            RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.Ambient, out ambient);
            color[0] = (byte)(ambient.Number >> 16);
            color[1] = (byte)(ambient.Number >> 8);
            color[2] = (byte)ambient.Number;
        }
    }

    public static void UpdateAll(global::System.Span<EngineLight?> lights, uint count, global::Liberty.Engine.Cameras.IRenderCamera? camera, Vector? viewer)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Lighting))
        {
            DisableAll();
            RenderHost.Pipeline.SetLighting(false);
            return;
        }

        byte[] rgb = new byte[3];
        GetAmbient(rgb);
        Vector ambient = new Rgba(rgb[0], rgb[1], rgb[2], 255).GetVector();

        DisableAll();
        for (uint lightIndex = 0; lightIndex < count; lightIndex++)
        {
            Require(lights[(int)lightIndex]).UpdateForView(camera, viewer, ref ambient);
        }

        Rgba color = new();
        color.Set(ambient.X, ambient.Y, ambient.Z, 1.0f);
        SetAmbient(color);
    }

    public void SetActive(bool active)
    {
        Active = active;
        if (Active)
        {
            EngineLight? last = s_activeLights.Last;
            s_activeLights.Last = this;
            if (last == null)
            {
                s_activeLights.First = this;
            }
            else
            {
                last.NextActive = this;
            }
            PreviousActive = last;
            NextActive = null;
            RenderHost.Pipeline.EnableLight(LightKey, true);
        }
        else
        {
            if (PreviousActive == null)
            {
                s_activeLights.First = NextActive;
            }
            else
            {
                PreviousActive.NextActive = NextActive;
            }
            if (NextActive == null)
            {
                s_activeLights.Last = PreviousActive;
            }
            else
            {
                NextActive.PreviousActive = PreviousActive;
            }
            RenderHost.Pipeline.EnableLight(LightKey, false);
        }
    }

    public void AddAmbientShare(ref Vector ambient, in Vector color, float distance)
    {
        float share = 1.0f;
        if (AmbientCurve != null)
        {
            Graph.Range range = new(true, 0.0f, Light.Range);
            share = AmbientCurve.GetValue(distance, range);
        }
        ambient += color * share;
    }

    public void UpdateForView(global::Liberty.Engine.Cameras.IRenderCamera? camera, Vector? viewer, ref Vector ambient)
    {
        bool lit = false;

        if (Enabled)
        {
            Vector direction;
            if (HasFixedValues)
            {
                direction = GetDirection();
                lit = true;
            }
            else
            {
                float distance = -1.0f;
                direction = GetDirection(viewer, ref distance);
                if (Animated && (Type == LightType.Directional || Type == LightType.Spot))
                {
                    SetDirection(direction);
                }

                Vector color = default;
                if (GetColor(distance, ref color))
                {
                    Light.Diffuse.R = color.X;
                    Light.Diffuse.G = color.Y;
                    Light.Diffuse.B = color.Z;
                    Light.Diffuse.A = 1.0f;
                    UpdateLight();
                }
                if (Type == LightType.Ambient)
                {
                    AddAmbientShare(ref ambient, color, distance);
                }
                lit = !IsBlack(color);
            }

            if (s_viewSpaceLights != false)
            {
                if (Type != LightType.Directional)
                {
                    SetPipelineVector(ref Light.Position, Require(camera).InverseTransform.RotateTranslate(Transform.Translation));
                }
                if (Type != LightType.Point)
                {
                    SetPipelineVector(ref Light.Direction, Require(camera).InverseTransform.Rotate(direction));
                }
                global::Liberty.Rendering.PipelineExtensions.SetLight(RenderHost.Pipeline, LightKey, Light);
            }
        }

        if (Active != lit)
        {
            SetActive(lit);
        }
    }

    public bool GetColor(float distance, ref Vector color)
    {
        bool changed = false;

        color = Color;
        if (ColorCurve != null)
        {
            Graph.Range range = new(false, 0.0f, ColorPeriod);
            float time = (float)FrameTiming.GetTotalTime();
            uint curveColor = ColorCurve.GetPacked(time, range);
            color.X *= (float)((byte)(curveColor >> 16) * (1.0 / 255.0));
            color.Y *= (float)((byte)(curveColor >> 8) * (1.0 / 255.0));
            color.Z *= (float)((byte)curveColor * (1.0 / 255.0));
            changed = true;
        }
        if (AttenuationCurve != null)
        {
            Graph.Range range = new(true, 0.0f, Light.Range);
            float attenuation = AttenuationCurve.GetValue(distance, range);
            color.X = attenuation * color.X;
            color.Y = attenuation * color.Y;
            color.Z = attenuation * color.Z;
            return true;
        }
        return changed;
    }

    public void Illuminate(in Vector point, ref Vector direction, ref Vector ambient, ref Vector color)
    {
        if (!Enabled)
        {
            return;
        }

        float distance = 0.0f;
        direction = GetDirection(point, ref distance);
        GetColor(distance, ref color);
        if (Type == LightType.Ambient)
        {
            AddAmbientShare(ref ambient, color, distance);
        }
    }

    public bool Reaches(in Vector point, float radius)
    {
        if (!Enabled)
        {
            return false;
        }
        if (Type == LightType.Directional && !Animated)
        {
            return true;
        }

        Vector offset = point - Transform.Translation;
        float reach = Light.Range + radius;
        return offset.MagnitudeSquared() < reach * reach;
    }

    protected virtual void Destruct()
    {
        if (AddedToPipeline)
        {
            if (Active)
            {
                SetActive(false);
            }
            if (s_viewSpaceLights == false)
            {
                RenderHost.Pipeline.DestroyLight(LightKey);
            }
            else
            {
                RenderHost.Pipeline.DestroyLight(LightKey);
            }
            AddedToPipeline = false;
        }
    }

    public void Delete() => Destruct();

    public EngineLight(LightType lightType)
    {
        LightKey = ++s_lastLightKey;
        Light = default;
        Light.LinearAttenuation = 1.0f;
        SetType(lightType, false);
        if (s_viewSpaceLights == null)
        {
            s_viewSpaceLights = true;
            if (RenderHost.Pipeline.GetPipelineState(global::Liberty.Graphics.PipelineState.ViewSpaceLights, out uint queried) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                s_viewSpaceLights = queried != 0;
            }
        }
        Color = new Vector(1.0f, 1.0f, 1.0f);
        AmbientCurve = null;
        AttenuationCurve = null;
        ColorCurve = null;
        ColorPeriod = 0.0f;
    }

    public virtual bool Enable()
    {
        if (!AddedToPipeline)
        {
            AddedToPipeline = true;
            if (s_viewSpaceLights == false)
            {
                global::Liberty.Rendering.PipelineExtensions.SetLight(RenderHost.Pipeline, LightKey, Light);
            }
        }
        Enabled = true;
        return Enabled;
    }

    public virtual void Disable()
    {
        Enabled = false;
        if (Active)
        {
            SetActive(false);
        }
    }

    public void UpdateLight()
    {
        if (s_viewSpaceLights == false && AddedToPipeline)
        {
            global::Liberty.Rendering.PipelineExtensions.UpdateLight(RenderHost.Pipeline, LightKey, Light);
        }
    }

    public void SetPosition(in Vector position)
    {
        Transform.Translation = position;
        if (Type != LightType.Directional)
        {
            SetPipelineVector(ref Light.Position, Transform.Translation);
        }
        UpdateLight();
    }

    public void SetOrientation(in Matrix3 orientation)
    {
        Transform.Orientation = orientation;
        if (Type != LightType.Point)
        {
            SetPipelineVector(ref Light.Direction, GetDirection());
        }
        UpdateLight();
    }

    public void SetTransform(in Transform transform)
    {
        SetPosition(transform.Translation);
        SetOrientation(transform.Orientation);
    }

    public void SetType(LightType lightType, bool effectOwned)
    {
        EffectOwned = effectOwned;
        switch (lightType)
        {
            case LightType.Point:
            case LightType.Spot:
            case LightType.Directional:
                Light.Type = lightType;
                Type = lightType;
                break;
            case LightType.Ambient:
                Type = lightType;
                break;
            default:
                Type = LightType.Invalid;
                break;
        }
    }

    public void SetLight(global::Liberty.Engine.Thorn.D3DLight values)
    {
        HasFixedValues = true;
        if (!AddedToPipeline)
        {
            SetType(values.Type, false);
        }
        Light.Diffuse = values.Diffuse;
        Light.Specular = values.Specular;
        Light.Ambient = values.Ambient;
        Light.Range = values.Range;
        Light.Falloff = values.Falloff;
        Light.ConstantAttenuation = values.ConstantAttenuation;
        Light.LinearAttenuation = values.LinearAttenuation;
        Light.QuadraticAttenuation = values.QuadraticAttenuation;
        Light.Theta = values.Theta;
        Light.Phi = values.Phi;
        Color.X = Light.Diffuse.R;
        Color.Y = Light.Diffuse.G;
        Color.Z = Light.Diffuse.B;
        if (Light.Type != LightType.Directional)
        {
            if (Light.Phi > MathConstants.Pi)
            {
                GameLog.Warning("invalid light detected: phi > pi");
                Light.Phi = MathConstants.Pi;
            }
            if (Light.ConstantAttenuation <= 0.0f && Light.LinearAttenuation <= 0.0f && Light.QuadraticAttenuation <= 0.0f)
            {
                GameLog.Warning("invalid light detected: atten all zero");
                Light.ConstantAttenuation = 0.1f;
            }
        }
        UpdateLight();
    }

    public void SetRange(float range)
    {
        Light.Range = range;
    }

    public void SetAttenuation(float constant, float linear, float quadratic)
    {
        Light.ConstantAttenuation = constant;
        Light.LinearAttenuation = linear;
        Light.QuadraticAttenuation = quadratic;
    }

    public void SetFalloff(float range)
    {
        Light.Range = range;
        Light.ConstantAttenuation = 1.0f;
        Light.LinearAttenuation = 0.0f;
        Light.QuadraticAttenuation = 16.0f / (range * range);
        UpdateLight();
    }

    public Vector GetDirection(Vector? point, ref float distance)
    {
        bool positional = Type == LightType.Point || (Animated && (Type == LightType.Directional || Type == LightType.Spot));

        if (point is Vector position)
        {
            Vector offset = position - Transform.Translation;
            float length = offset.Magnitude();
            distance = length;
            if (positional)
            {
                return offset * (float)(1.0 / length);
            }
        }
        return GetDirection();
    }

    public Vector GetDirection()
    {
        return -Transform.Orientation.GetK();
    }

    public void SetDirection(in Vector direction)
    {
        if (Type != LightType.Point)
        {
            SetPipelineVector(ref Light.Direction, direction);
        }
        Transform.Orientation.SetK(-direction);
        UpdateLight();
    }

    public void SetColor(in Rgba color)
    {
        Color = color.GetVector();
        Light.Diffuse.R = Color.X;
        Light.Diffuse.G = Color.Y;
        Light.Diffuse.B = Color.Z;
        Light.Diffuse.A = 1.0f;
        UpdateLight();
    }

    public void SetColor(global::Liberty.Client.Common.Rgb color)
    {
        SetColor(new Rgba(color.R, color.G, color.B, 255));
    }

    public void SetCone(float angle)
    {
        Light.Falloff = 1.0f;
        Light.Phi = angle * MathConstants.DegreesToRadians;
        Light.Theta = Light.Phi * 0.5f;
    }

    public void ReadValue(string name, string value)
    {
        if (string.Equals(name, "pos", StringComparison.OrdinalIgnoreCase))
        {
            SetPosition(ParseVector(value));
        }
        else if (string.Equals(name, "range", StringComparison.OrdinalIgnoreCase))
        {
            SetRange((float)IniText.FieldNumber(value, 0));
        }
        else if (string.Equals(name, "color", StringComparison.OrdinalIgnoreCase))
        {
            SetColor(new Rgba(ParseVector(value)));
        }
        else if (string.Equals(name, "type", StringComparison.OrdinalIgnoreCase))
        {
            SetType(TypeFromName(value), false);
        }
        else if (string.Equals(name, "attenuation", StringComparison.OrdinalIgnoreCase))
        {
            Vector attenuation = ParseVector(value);
            SetAttenuation(attenuation.X, attenuation.Y, attenuation.Z);
        }
        else if (string.Equals(name, "direction", StringComparison.OrdinalIgnoreCase))
        {
            Vector direction = ParseVector(value);
            direction.Normalize();
            SetDirection(direction);
        }
        else if (string.Equals(name, "ambient_curve", StringComparison.OrdinalIgnoreCase))
        {
            SetAmbientCurve(value);
        }
        else if (string.Equals(name, "atten_curve", StringComparison.OrdinalIgnoreCase))
        {
            string? typeName = IniText.Field(value, 1);
            if (typeName != null && typeName.Length != 0)
            {
                SetType(TypeFromName(typeName), false);
            }
            SetCurve(IniText.Field(value, 0));
        }
        else if (string.Equals(name, "color_curve", StringComparison.OrdinalIgnoreCase))
        {
            string? curve = IniText.Field(value, 0);
            SetColorCurve(curve, (float)IniText.FieldNumber(value, 1));
        }
    }

    public static LightType TypeFromName(string? name)
    {
        if (string.Equals(name, "AMBIENT", StringComparison.OrdinalIgnoreCase))
        {
            return LightType.Ambient;
        }
        if (string.Equals(name, "POINT", StringComparison.OrdinalIgnoreCase))
        {
            return LightType.Point;
        }
        if (string.Equals(name, "CONE", StringComparison.OrdinalIgnoreCase))
        {
            return LightType.Spot;
        }
        if (string.Equals(name, "DIRECTIONAL", StringComparison.OrdinalIgnoreCase))
        {
            return LightType.Directional;
        }
        GameLog.Error($"invalid [LightSource] type = '{name}'");
        return LightType.Invalid;
    }

    public void SetAmbientCurve(string? name)
    {
        Graph? graph = FindCurve(ref AmbientCurve, name);
        if (graph != null)
        {
            AmbientCurve = graph;
            Animated = true;
        }
    }

    public void SetAttenuationCurve(string? name)
    {
        Graph? graph = FindCurve(ref AttenuationCurve, name);
        if (graph != null)
        {
            if (Type != LightType.Point && Type != LightType.Spot && Type != LightType.Directional)
            {
                GameLog.Error($"Invalid dynamic light type ({name})");
            }
            AttenuationCurve = graph;
            Animated = true;
        }
    }

    public void SetCurve(string? name)
    {
        if (Type == LightType.Ambient)
        {
            SetAmbientCurve(name);
        }
        else
        {
            SetAttenuationCurve(name);
        }
    }

    public void SetColorCurve(string? name, float period)
    {
        Graph? graph = FindCurve(ref ColorCurve, name);
        if (graph != null)
        {
            ColorCurve = graph;
            ColorPeriod = period;
            Animated = true;
        }
    }

    internal static EngineLightList s_activeLights = new();
    internal static bool? s_viewSpaceLights = null;

    internal static bool IsBlack(in Vector color)
    {
        return color.X + color.Y + color.Z < 1.0f / 255.0f;
    }

    internal static void SetPipelineVector(ref Vector destination, in Vector source)
    {
        destination.X = source.X;
        destination.Y = source.Y;
        destination.Z = -source.Z;
    }

    internal static Vector ParseVector(string value)
    {
        return new Vector((float)IniText.FieldNumber(value, 0), (float)IniText.FieldNumber(value, 1), (float)IniText.FieldNumber(value, 2));
    }

    private const uint MessageBoxOk = 0u;

    internal static Graph? FindCurve(ref Graph? curve, string? name)
    {
        if (curve != null)
        {
            curve.Release();
            curve = null;
        }
        Graph? graph = GraphLibrary.Find(name);
        if (graph == null)
        {
            global::Liberty.Platform.Interop.User32.MessageBoxW(0, name, "Error: unknown graph name", MessageBoxOk);
        }
        return graph;
    }
}
