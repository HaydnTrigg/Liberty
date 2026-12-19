using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Scene;
using Liberty.Engine.Thorn;

namespace Liberty.Client.Bases;

public class ThornLight : ThornComponent
{
    public override EngineInstance? GetInstance() => null;

    public void OrientLight()
    {
        Matrix3 lightOrientation = OrientationMatrices.LookYUp(Orientation * Direction);
        if (Light.Light != null)
        {
            Light.Light.SetOrientation(lightOrientation);
        }
    }

    private SceneLight? _light;

    public SceneLight Light => _light ?? throw new InvalidOperationException("The script light was stopped.");

    public int TableIndex;

    public Matrix3 Orientation;

    public Vector Direction;

    public ThornLight(Csys csys, ThornScript script, ThornEntity entity) : base(csys, script, entity)
    {
        ThornLightProperties properties = ((ThornLightEntity)entity).Properties;
        Csys frame = new Csys();
        frame.Initialize(entity.Position, entity.Orientation);

        _light = SceneLight.Create(frame, properties.D3DLight, properties.Direction, entity.LightGroup);
        Orientation = frame.Orientation;
        Direction = properties.Direction;
        TableIndex = s_sceneLights.Add(Light, properties.IsOn);
    }

    public override void Stop()
    {
        if (TableIndex != -1)
        {
            s_sceneLights.Lights[TableIndex] = null;
            s_sceneLights.Lit[TableIndex] = false;
            TableIndex = -1;
        }
        SceneLight.Destroy(ref _light);
    }

    public override void SetPosition(Vector position)
    {
        if (Light.Light != null)
        {
            Light.Light.SetPosition(position);
        }
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        this.Orientation = orientation;
        OrientLight();
    }

    public override Vector GetPosition(Vector position)
    {
        if (Light.Light != null)
        {
            position = Light.Light.Transform.Translation;
        }
        return position;
    }

    public override Matrix3 GetOrientation(Matrix3 orientation) => this.Orientation;

    public override void SetOn(bool isOn)
    {
        if (TableIndex != -1)
        {
            s_sceneLights.Lit[TableIndex] = isOn;
        }
    }

    public override void SetDirection(Vector direction)
    {
        this.Direction = direction;
        OrientLight();
    }

    public override void SetLight(D3DLight light)
    {
        if (this.Light.Light != null)
        {
            this.Light.Light.SetLight(light);
        }
    }

    public override bool GetOn(bool isOn)
    {
        isOn = false;
        if (TableIndex != -1)
        {
            isOn = s_sceneLights.Lit[TableIndex];
        }
        return isOn;
    }

    public override Vector GetDirection(Vector direction) => this.Direction;

    public override D3DLight GetLight(D3DLight light)
    {
        if (this.Light.Light != null)
        {
            light = this.Light.Light.Light;
        }
        return light;
    }

    public static SceneLight? GetSceneLight(int index)
    {
        if (s_sceneLights.Lit[index])
        {
            return s_sceneLights.Lights[index];
        }
        return null;
    }

    internal const int MaxSceneLights = 64;

    public class SceneLightTable
    {
        public int Add(SceneLight? sceneLight, bool lit)
        {
            for (int entryIndex = 0; entryIndex < MaxSceneLights; entryIndex++)
            {
                if (Lights[entryIndex] == null)
                {
                    Lights[entryIndex] = sceneLight;
                    Lit[entryIndex] = lit;
                    return entryIndex;
                }
            }
            return -1;
        }

        public readonly SceneLight?[] Lights = new SceneLight?[MaxSceneLights];

        public readonly bool[] Lit = new bool[MaxSceneLights];
    }

    internal static readonly SceneLightTable s_sceneLights = new();
}
