using System;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Client.Bases;

public class ThornLight : ThornComponent
{
    public override int GetInstance()
    {
        return -1;
    }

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

    public ThornLight(Csys csys, ThornScript script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        global::Liberty.Engine.Thorn.ThornLightProperties properties = ((global::Liberty.Engine.Thorn.ThornLightEntity)entity).Properties;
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

    public override void GetPosition(ref Vector position)
    {
        if (Light.Light != null)
        {
            position = Light.Light.Transform.Translation;
        }
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        orientation = this.Orientation;
    }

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

    public override void SetLight(global::Liberty.Engine.Thorn.D3DLight light)
    {
        if (this.Light.Light != null)
        {
            this.Light.Light.SetLight(light);
        }
    }

    public override void GetOn(ref bool isOn)
    {
        isOn = false;
        if (TableIndex != -1)
        {
            isOn = s_sceneLights.Lit[TableIndex];
        }
    }

    public override void GetDirection(ref Vector direction)
    {
        direction = this.Direction;
    }

    public override void GetLight(ref global::Liberty.Engine.Thorn.D3DLight light)
    {
        if (this.Light.Light != null)
        {
            light = this.Light.Light.Light;
        }
    }

    public static int GetSceneLightCount()
    {
        return MaxSceneLights;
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

        public SceneLight?[] Lights = new SceneLight?[MaxSceneLights];

        public bool[] Lit = new bool[MaxSceneLights];
    }

    internal static SceneLightTable s_sceneLights = new();
}
