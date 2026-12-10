
namespace Liberty.Client;
using static Liberty.Client.EngineLight_cpp;

public partial class EngineLightList
{
    public EngineLight? first;
    public EngineLight? last;
    public int count = 0;
}

public partial class EngineLight
{
    public static void disable_all()
    {
        for (EngineLight? light = activeLights.first; light != null; light = light.next)
        {
            ClientDALib.Pipeline!.EnableLight(light.lightKey, false);
            light.active = false;
        }
        activeLights.first = null;
        activeLights.last = null;
        activeLights.count = 0;
    }

    public static void set_ambient(global::Liberty.Client.RGB color)
    {
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFF000000u | ((uint)color.r << 16) | ((uint)color.g << 8) | color.b);
    }

    public static void get_ambient(byte[] color)
    {
        if (color != null)
        {
            uint value;
            ClientDALib.Pipeline!.GetRenderState(global::Liberty.Graphics.RenderState.Ambient, out value);
            color[0] = (byte)(value >> 16);
            color[1] = (byte)(value >> 8);
            color[2] = (byte)value;
        }
    }

    public static void update_all(global::System.Span<EngineLight?> lights, uint count, global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector viewer)
    {
        if (GetConfigOption(24) == 0)
        {
            disable_all();
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 0u);
            return;
        }

        byte[] rgb = new byte[3];
        get_ambient(rgb);
        Vector ambient = new RGBA(rgb[0], rgb[1], rgb[2], 255).get_vector();

        disable_all();
        for (uint i = 0; i < count; i++)
        {
            lights[(int)i].update(camera, viewer, ref ambient);
        }

        RGBA color = new();
        color.set(ambient.X, ambient.Y, ambient.Z, 1.0f);
        set_ambient(color);
    }

    public void set_active(bool _on)
    {
        active = _on;
        if (active)
        {
            EngineLight? last = activeLights.last;
            activeLights.last = this;
            if (last == null)
            {
                activeLights.first = this;
            }
            else
            {
                last.next = this;
            }
            prev = last;
            next = null;
            activeLights.count++;
            ClientDALib.Pipeline!.EnableLight(lightKey, true);
        }
        else
        {
            if (prev == null)
            {
                activeLights.first = next;
            }
            else
            {
                prev.next = next;
            }
            if (next == null)
            {
                activeLights.last = prev;
            }
            else
            {
                next.prev = prev;
            }
            activeLights.count--;
            ClientDALib.Pipeline!.EnableLight(lightKey, false);
        }
    }

    public void add_ambient_share(ref Vector ambient, in Vector c, float distance)
    {
        float f = 1.0f;
        if (ambient_curve != null)
        {
            IGraph.Range range = new(true, 0.0f, light.Range);
            f = ambient_curve.get_value(distance, range);
        }
        ambient += c * f;
    }

    public bool update(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector viewer, ref Vector ambient)
    {
        bool lit = false;

        if (on)
        {
            Vector direction;
            if (@fixed)
            {
                direction = get_direction(global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>());
                lit = true;
            }
            else
            {
                float distance = -1.0f;
                direction = get_direction(viewer, ref distance);
                if (animated && (type == DIRECTIONAL || type == SPOT))
                {
                    set_direction(direction);
                }

                Vector c = default;
                if (get_color(distance, ref c))
                {
                    light.Diffuse.R = c.X;
                    light.Diffuse.G = c.Y;
                    light.Diffuse.B = c.Z;
                    light.Diffuse.A = 1.0f;
                    update_light();
                }
                if (type == AMBIENT)
                {
                    add_ambient_share(ref ambient, c, distance);
                }
                lit = !IsBlack(c);
            }

            if (viewspaceLights != 0)
            {
                if (type != DIRECTIONAL)
                {
                    SetD3DVector(ref light.Position, camera.InverseTransform.RotateTranslate(transform.Translation));
                }
                if (type != POINT)
                {
                    SetD3DVector(ref light.Direction, camera.InverseTransform.Rotate(direction));
                }
                global::Liberty.Rendering.PipelineExtensions.SetLight(ClientDALib.Pipeline!, lightKey, light);
            }
        }

        if (active != lit)
        {
            set_active(lit);
        }
        return lit;
    }

    public bool get_color(float distance, ref Vector c)
    {
        bool changed = false;

        c = color;
        if (color_curve != null)
        {
            IGraph.Range range = new(false, 0.0f, color_period);
            float time = (float)Timing_GetTotalTime();
            uint value = color_curve.get_packed(time, range);
            c.X *= (float)((byte)(value >> 16) * (1.0 / 255.0));
            c.Y *= (float)((byte)(value >> 8) * (1.0 / 255.0));
            c.Z *= (float)((byte)value * (1.0 / 255.0));
            changed = true;
        }
        if (atten_curve != null)
        {
            IGraph.Range range = new(true, 0.0f, light.Range);
            float f = atten_curve.get_value(distance, range);
            c.X = f * c.X;
            c.Y = f * c.Y;
            c.Z = f * c.Z;
            return true;
        }
        return changed;
    }

    public bool illuminate(in Vector point, ref Vector direction, ref Vector ambient, ref Vector c)
    {
        if (!on)
        {
            return false;
        }

        float distance = 0.0f;
        direction = get_direction(point, ref distance);
        get_color(distance, ref c);
        if (type == AMBIENT)
        {
            add_ambient_share(ref ambient, c, distance);
        }
        return true;
    }

    public bool reaches(in Vector point, float radius)
    {
        if (!on)
        {
            return false;
        }
        if (type == DIRECTIONAL && !animated)
        {
            return true;
        }

        Vector d = point - transform.Translation;
        float r = light.Range + radius;
        return d.MagnitudeSquared() < r * r;
    }

    protected virtual void Destruct()
    {
        if (added)
        {
            if (active)
            {
                set_active(false);
            }
            if (viewspaceLights == 0)
            {
                ClientDALib.Pipeline!.DestroyLight(lightKey);
            }
            else
            {
                ClientDALib.Pipeline!.DestroyLight(lightKey);
            }
            added = false;
        }
    }

    public void Delete() => Destruct();

    public EngineLight(int _type)
    {
        lightKey = ++lightKeys;
        light = default;
        light.Attenuation1 = 1.0f;
        set_type(_type, false);
        if (viewspaceLights == -1)
        {
            viewspaceLights = 1;
            if (ClientDALib.Pipeline!.GetPipelineState(global::Liberty.Graphics.PipelineState.ViewSpaceLights, out uint value) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                viewspaceLights = (int)value;
            }
        }
        color = new Vector(1.0f, 1.0f, 1.0f);
        ambient_curve = null;
        atten_curve = null;
        color_curve = null;
        color_period = 0.0f;
    }

    public virtual bool enable()
    {
        if (!added)
        {
            added = true;
            if (viewspaceLights == 0)
            {
                global::Liberty.Rendering.PipelineExtensions.SetLight(ClientDALib.Pipeline!, lightKey, light);
            }
        }
        on = true;
        return on;
    }

    public virtual void disable()
    {
        on = false;
        if (active)
        {
            set_active(false);
        }
    }

    public void update_light()
    {
        if (viewspaceLights == 0 && added)
        {
            global::Liberty.Rendering.PipelineExtensions.UpdateLight(ClientDALib.Pipeline!, lightKey, light);
        }
    }

    public void set_position(in Vector _position)
    {
        transform.Translation = _position;
        if (type != DIRECTIONAL)
        {
            SetD3DVector(ref light.Position, transform.Translation);
        }
        update_light();
    }

    public void set_orientation(in Matrix3 _orientation)
    {
        transform.Orientation = _orientation;
        if (type != POINT)
        {
            SetD3DVector(ref light.Direction, get_direction(global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>()));
        }
        update_light();
    }

    public void set_transform(in Transform _transform)
    {
        set_position(_transform.Translation);
        set_orientation(_transform.Orientation);
    }

    public void set_type(int _type, bool _flag)
    {
        flag = _flag;
        switch (_type)
        {
            case POINT:
            case SPOT:
            case DIRECTIONAL:
                light.Type = (global::Liberty.Engine.Thorn.D3DLightType)_type;
                type = _type;
                break;
            case AMBIENT:
                type = _type;
                break;
            default:
                type = INVALID;
                break;
        }
    }

    public void set_light(global::Liberty.Engine.Thorn.D3DLight values)
    {
        @fixed = true;
        if (!added)
        {
            set_type((int)values.Type, false);
        }
        light.Diffuse = values.Diffuse;
        light.Specular = values.Specular;
        light.Ambient = values.Ambient;
        light.Range = values.Range;
        light.Falloff = values.Falloff;
        light.Attenuation0 = values.Attenuation0;
        light.Attenuation1 = values.Attenuation1;
        light.Attenuation2 = values.Attenuation2;
        light.Theta = values.Theta;
        light.Phi = values.Phi;
        color.X = light.Diffuse.R;
        color.Y = light.Diffuse.G;
        color.Z = light.Diffuse.B;
        if (light.Type != global::Liberty.Engine.Thorn.D3DLightType.Directional)
        {
            if (light.Phi > MathConstants.Pi)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/cmn/EngineLight.cpp", 452, "invalid light detected: phi > pi");
                light.Phi = MathConstants.Pi;
            }
            if (light.Attenuation0 <= 0.0f && light.Attenuation1 <= 0.0f && light.Attenuation2 <= 0.0f)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/cmn/EngineLight.cpp", 457, "invalid light detected: atten all zero");
                light.Attenuation0 = 0.1f;
            }
        }
        update_light();
    }

    public void set_range(float range)
    {
        light.Range = range;
    }

    public void set_attenuation(float constant, float linear, float quadratic)
    {
        light.Attenuation0 = constant;
        light.Attenuation1 = linear;
        light.Attenuation2 = quadratic;
    }

    public void set_falloff(float range)
    {
        light.Range = range;
        light.Attenuation0 = 1.0f;
        light.Attenuation1 = 0.0f;
        light.Attenuation2 = 16.0f / (range * range);
        update_light();
    }

    public Vector get_direction(in Vector point, ref float distance)
    {
        bool positional = type == POINT || (animated && (type == DIRECTIONAL || type == SPOT));

        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in point) &&
            (positional || !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref distance)))
        {
            Vector d = point - transform.Translation;
            float length = d.Magnitude();
            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref distance))
            {
                distance = length;
            }
            if (positional)
            {
                return d * (float)(1.0 / length);
            }
        }
        return -transform.Orientation.GetK();
    }

    public void set_direction(in Vector direction)
    {
        if (type != POINT)
        {
            SetD3DVector(ref light.Direction, direction);
        }
        transform.Orientation.SetK(-direction);
        update_light();
    }

    public void set_color(in RGBA c)
    {
        color = c.get_vector();
        light.Diffuse.R = color.X;
        light.Diffuse.G = color.Y;
        light.Diffuse.B = color.Z;
        light.Diffuse.A = 1.0f;
        update_light();
    }

    public void set_color(global::Liberty.Client.RGB c)
    {
        set_color(new RGBA(c.r, c.g, c.b, 255));
    }

    public void set_cone(float angle)
    {
        light.Falloff = 1.0f;
        light.Phi = angle * MathConstants.DegreesToRadians;
        light.Theta = light.Phi * 0.5f;
    }

    public bool read(string? name, string? value)
    {
        if (CRuntime.StrICmp(name, "pos") == 0)
        {
            set_position(ValueVector(value));
        }
        else if (CRuntime.StrICmp(name, "range") == 0)
        {
            set_range((float)ValueNum(value, 0));
        }
        else if (CRuntime.StrICmp(name, "color") == 0)
        {
            set_color(new RGBA(ValueVector(value)));
        }
        else if (CRuntime.StrICmp(name, "type") == 0)
        {
            set_type(type_from_name(value), false);
        }
        else if (CRuntime.StrICmp(name, "attenuation") == 0)
        {
            Vector a = ValueVector(value);
            set_attenuation(a.X, a.Y, a.Z);
        }
        else if (CRuntime.StrICmp(name, "direction") == 0)
        {
            Vector direction = ValueVector(value);
            direction.Normalize();
            set_direction(direction);
        }
        else if (CRuntime.StrICmp(name, "ambient_curve") == 0)
        {
            set_ambient_curve(value);
        }
        else if (CRuntime.StrICmp(name, "atten_curve") == 0)
        {
            string? type_name = StringIndex(value, 1);
            if (type_name != null && type_name.Length != 0)
            {
                set_type(type_from_name(type_name), false);
            }
            set_curve(StringIndex(value, 0));
        }
        else if (CRuntime.StrICmp(name, "color_curve") == 0)
        {
            string curve = Text.Fit(StringIndex(value, 0), 128 - 1);
            set_color_curve(curve, (float)ValueNum(value, 1));
        }
        else
        {
            return false;
        }
        return true;
    }

    public static int type_from_name(string? name)
    {
        if (CRuntime.StrICmp(name, "AMBIENT") == 0)
        {
            return AMBIENT;
        }
        if (CRuntime.StrICmp(name, "POINT") == 0)
        {
            return POINT;
        }
        if (CRuntime.StrICmp(name, "CONE") == 0)
        {
            return SPOT;
        }
        if (CRuntime.StrICmp(name, "DIRECTIONAL") == 0)
        {
            return DIRECTIONAL;
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: invalid [LightSource] type = '%s'", "Lancer/cmn/EngineLight.cpp", 613, name);
        return INVALID;
    }

    public void set_ambient_curve(string? name)
    {
        IGraph? graph = FindCurve(ref ambient_curve, name);
        if (graph != null)
        {
            ambient_curve = graph;
            animated = true;
        }
    }

    public void set_atten_curve(string? name)
    {
        IGraph? graph = FindCurve(ref atten_curve, name);
        if (graph != null)
        {
            if (type != POINT && type != SPOT && type != DIRECTIONAL)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Invalid dynamic light type (%s)", "Lancer/cmn/EngineLight.cpp", 635, name);
            }
            atten_curve = graph;
            animated = true;
        }
    }

    public void set_curve(string? name)
    {
        if (type == AMBIENT)
        {
            set_ambient_curve(name);
        }
        else
        {
            set_atten_curve(name);
        }
    }

    public void set_color_curve(string? name, float period)
    {
        IGraph? graph = FindCurve(ref color_curve, name);
        if (graph != null)
        {
            color_curve = graph;
            color_period = period;
            animated = true;
        }
    }
}

internal static partial class EngineLight_cpp
{
    internal static EngineLightList activeLights = new();
    internal static int viewspaceLights = -1;

    internal static bool IsBlack(in Vector color)
    {
        return color.X + color.Y + color.Z < 1.0f / 255.0f;
    }

    internal static void SetD3DVector(ref Vector d, in Vector v)
    {
        d.X = v.X;
        d.Y = v.Y;
        d.Z = -v.Z;
    }

    internal static Vector ValueVector(string? value)
    {
        return new Vector((float)ValueNum(value, 0), (float)ValueNum(value, 1), (float)ValueNum(value, 2));
    }

    internal static IGraph? FindCurve(ref IGraph? curve, string? name)
    {
        if (curve != null)
        {
            curve.Release();
            curve = null;
        }
        IGraph? graph = GraphLib_Find(name);
        if (graph == null)
        {
            global::Liberty.Platform.Interop.User32.MessageBoxW(0, name, "Error: unknown graph name", 0u );
        }
        return graph;
    }
}
