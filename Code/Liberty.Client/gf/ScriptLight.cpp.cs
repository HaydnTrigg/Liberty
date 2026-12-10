
namespace Liberty.Client;
using static Liberty.Client.ScriptLight_cpp;

public partial class Thorn_Light
{
    public Thorn_Light(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        global::Liberty.Engine.Thorn.ThornLightProperties props = ((global::Liberty.Engine.Thorn.ThornLightEntity)entity).Props;
        Csys frame = new Csys();
        frame.init(entity.Position, entity.Orientation);

        light = CreateSceneLight(frame, props.D3DLight, props.Direction, entity.LightGroup);
        orientation = frame.orient;
        direction = props.Direction;
        slot = sceneLights.add(light, props.On != 0);
    }

    public override void stop()
    {
        if (slot != -1)
        {
            sceneLights.light[slot] = null;
            sceneLights.on[slot] = false;
            slot = -1;
        }
        DestroySceneLight(ref light);
    }

    public override void SetPosition(Vector position)
    {
        if (light.light != null)
        {
            light.light.set_position(position);
        }
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        this.orientation = orientation;
        orient_light();
    }

    public override void GetPosition(ref Vector position)
    {
        if (light.light != null)
        {
            position = light.light.transform.Translation;
        }
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        orientation = this.orientation;
    }

    public override void SetOn(int on)
    {
        if (slot != -1)
        {
            sceneLights.on[slot] = on != 0;
        }
    }

    public override void SetDirection(Vector direction)
    {
        this.direction = direction;
        orient_light();
    }

    public override void SetLight(global::Liberty.Engine.Thorn.D3DLight light)
    {
        if (this.light.light != null)
        {
            this.light.light.set_light(light);
        }
    }

    public override void GetOn(ref int on)
    {
        on = 0;
        if (slot != -1)
        {
            on = sceneLights.on[slot] ? 1 : 0;
        }
    }

    public override void GetDirection(ref Vector direction)
    {
        direction = this.direction;
    }

    public override void GetLight(ref global::Liberty.Engine.Thorn.D3DLight light)
    {
        if (this.light.light != null)
        {
            light = this.light.light.light;
        }
    }
}

public partial class Thorn_LightReference
{
    public Thorn_LightReference(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        reference = scriptSequences.find(global::Liberty.Engine.Thorn.ThornEntityType.Light, entity.Label);
        if (reference == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: invalid light reference to name %s", "Lancer/gf/ScriptLight.cpp", 167, entity.Label);
        }
    }

    public override int get_instance()
    {
        if (reference != null)
        {
            return reference.get_instance();
        }
        return -1;
    }

    public override void GetPosition(ref Vector position)
    {
        if (reference != null)
        {
            reference.GetPosition(ref position);
            return;
        }
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        if (reference != null)
        {
            reference.GetOrientation(ref orientation);
            return;
        }
    }

    public override void SetOn(int on)
    {
        if (reference != null)
        {
            reference.SetOn(on);
            return;
        }
    }

    public override void SetDirection(Vector direction)
    {
        if (reference != null)
        {
            reference.SetDirection(direction);
            return;
        }
    }

    public override void SetLight(global::Liberty.Engine.Thorn.D3DLight light)
    {
        if (reference != null)
        {
            reference.SetLight(light);
            return;
        }
    }

    public override void GetOn(ref int on)
    {
        if (reference != null)
        {
            reference.GetOn(ref on);
            return;
        }
    }

    public override void GetDirection(ref Vector direction)
    {
        if (reference != null)
        {
            reference.GetDirection(ref direction);
            return;
        }
    }

    public override void GetLight(ref global::Liberty.Engine.Thorn.D3DLight light)
    {
        if (reference != null)
        {
            reference.GetLight(ref light);
            return;
        }
    }
}

public static partial class Globals
{
    public static int GetSceneLightCount()
    {
        return MAX_SCENE_LIGHTS;
    }

    public static SceneLight? GetSceneLight(int index)
    {
        if (sceneLights.on[index])
        {
            return sceneLights.light[index];
        }
        return null;
    }
}

internal static partial class ScriptLight_cpp
{
    internal const int MAX_SCENE_LIGHTS = 64;

    public partial class SceneLights
    {
        public int add(SceneLight? scene_light, bool lit)
        {
            for (int i = 0; i < MAX_SCENE_LIGHTS; i++)
            {
                if (light[i] == null)
                {
                    light[i] = scene_light;
                    on[i] = lit;
                    return i;
                }
            }
            return -1;
        }

        public SceneLight?[] light = new SceneLight?[64];
        public bool[] on = new bool[64];
    }

    internal static SceneLights sceneLights = new();
}
