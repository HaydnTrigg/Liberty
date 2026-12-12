using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class HardpointLights
{
    public List<HardpointLight?> Lights = new();

    internal const int MaxHardpointBulbs = 32;

    protected virtual void Destruct()
    {
        Clear();
    }

    public void Delete() => Destruct();

    public void Clear()
    {
        Lights.Clear();
    }

    public void Add(ArchetypeClient.Light? light, int hardpoint)
    {
        Lights.Add(new HardpointLight(light, hardpoint));
    }

    public void Update(HardpointSummary? hardpoints, float elapsed)
    {
        foreach (var light in Lights)
        {
            Csys instance = Csys.FromEngineInstance(hardpoints!.GetInstance(light!.Hardpoint));
            global::Liberty.Engine.Scene.HardpointInfo hardpointInfo = hardpoints.GetInfo(light.Hardpoint);
            Csys local = new();
            local.Position = hardpointInfo.Point;
            local.Orientation = hardpointInfo.Orientation;
            light.Light.SetFrame(instance.TransformFromFrame(local));
            light.Light.Update(elapsed);
        }
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        LightBulb?[] bulbs = new LightBulb?[MaxHardpointBulbs];
        int count = 0;
        foreach (var light in Lights)
        {
            if (count >= MaxHardpointBulbs)
            {
                break;
            }
            bulbs[count++] = light!.Light;
        }
        if (count > 0)
        {
            LightBulb.DrawAll(bulbs, count, camera);
        }
    }
}
