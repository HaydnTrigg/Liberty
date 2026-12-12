using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class SceneLight
{
    public EngineLight? Light;

    public byte Group = 0;

    public static void SetAmbient(float red, float green, float blue)
    {
        Rgb rgb = default;
        if (!ClientConfig.IsOptionOn(ConfigOption.Lighting))
        {
            rgb.R = 0xFF;
            rgb.G = 0xFF;
            rgb.B = 0xFF;
        }
        else
        {
            rgb.R = Rgba.ComponentToByte(red);
            rgb.G = Rgba.ComponentToByte(green);
            rgb.B = Rgba.ComponentToByte(blue);
        }
        EngineLight.SetAmbient(rgb);
    }

    public static SceneLight? Create(Csys frame, global::Liberty.Engine.Thorn.D3DLight values, in Vector direction, byte group)
    {
        SceneLight light = new SceneLight();
        light.Light = new EngineLight(EngineLight.Invalid);

        global::Liberty.Engine.Thorn.D3DLight d3d = values;
        if (d3d.Type == global::Liberty.Engine.Thorn.D3DLightType.Point)
        {
            d3d.Theta = MathConstants.Pi;
            d3d.Phi = MathConstants.Pi;
        }
        light.Light.SetLight(d3d);
        light.Light.SetPosition(frame.Position);
        light.Light.SetOrientation(OrientationMatrices.LookYUp(frame.Orientation * direction));
        light.Light.Enable();
        light.Group = group;
        return light;
    }

    public static void Destroy(ref SceneLight? light)
    {
        if (light != null)
        {
            light.Light?.Delete();
            light = null;
        }
    }

    public static void LightInstance(global::System.Span<SceneLight?> lights, int count, int instance, byte group, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        EngineLight?[] found = new EngineLight?[MaxFoundLights];
        global::System.Span<float> strengths = stackalloc float[MaxFoundLights];
        int foundCount = MaxFoundLights;
        Vector position = EngineHost.Engine.GetPosition(instance);
        SelectLights(lights, count, position, group, LightsPerInstance, found, strengths, ref foundCount);
        EngineLight.UpdateAll(found, (uint)foundCount, camera, null);
    }

    public static void LightsOff()
    {
        EngineLight.DisableAll();
    }

    internal const int MaxFoundLights = 64;

    internal const int LightsPerInstance = 4;

    internal static bool LightStrength(global::Liberty.Engine.Thorn.D3DLight light, in Vector position, in Vector direction, in Vector point, ref float strength)
    {
        if (light.Type == global::Liberty.Engine.Thorn.D3DLightType.Directional)
        {
            strength = 3.0f;
            return true;
        }

        double rangeSquared = light.Range * light.Range;
        if ((float)rangeSquared == 0.0f)
        {
            strength = 0.0f;
            return false;
        }

        Vector offset = point - position;
        float distanceSquared = offset.MagnitudeSquared();
        float scale = 2.0f;
        if (light.Type != global::Liberty.Engine.Thorn.D3DLightType.Point && distanceSquared >= 0.00001)
        {
            float cosine = (float)(Vector.Dot(direction, offset) / global::System.Math.Sqrt(distanceSquared));
            if (global::System.Math.Cos(light.Phi * 0.5f) >= cosine)
            {
                scale = cosine;
            }
        }
        strength = (float)(scale - distanceSquared / rangeSquared);
        return true;
    }

    internal static void SelectLights(global::System.Span<SceneLight?> lights, int count, in Vector point, byte group, int max, global::System.Span<EngineLight?> found, global::System.Span<float> strengths, ref int foundCount)
    {
        int size = foundCount;
        for (int foundIndex = 0; foundIndex < size; foundIndex++)
        {
            found[foundIndex] = null;
            strengths[foundIndex] = 0.0f;
        }
        foundCount = 0;

        for (int lightIndex = 0; lightIndex < count; lightIndex++)
        {
            SceneLight? light = lights[lightIndex];
            if (light == null || light.Light == null || light.Group != group)
            {
                continue;
            }

            float strength = 0;
            EngineLight engineLight = light.Light;
            if (!LightStrength(engineLight.Light, engineLight.Transform.Translation,
                engineLight.GetDirection(), point, ref strength))
            {
                continue;
            }

            int place = 0;
            while (place < foundCount && strength < strengths[place])
            {
                place++;
            }
            if (place == size)
            {
                continue;
            }
            if (foundCount < size)
            {
                foundCount++;
            }
            for (int slot = foundCount - 1; slot > place; slot--)
            {
                found[slot] = found[slot - 1];
                strengths[slot] = strengths[slot - 1];
            }
            found[place] = engineLight;
            strengths[place] = strength;
        }

        if (foundCount > max)
        {
            foundCount = max;
        }
    }
}
