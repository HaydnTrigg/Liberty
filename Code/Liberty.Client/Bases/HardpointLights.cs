using System;
using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class HardpointLights
{
    public List<HardpointLight> Lights = new();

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

    public void Add(ArchetypeClient.Light light, int hardpoint)
    {
        Lights.Add(new HardpointLight(light, hardpoint));
    }

    public void Update(HardpointSummary? hardpoints, float elapsed)
    {
        foreach (var light in Lights)
        {
            Csys instance = Csys.FromEngineInstance(Require(hardpoints).GetInstance(light.Hardpoint));
            global::Liberty.Engine.Scene.HardpointInfo hardpointInfo = Require(hardpoints).GetInfo(light.Hardpoint);
            Csys local = new();
            local.Position = hardpointInfo.Point;
            local.Orientation = hardpointInfo.Orientation;
            light.Light.SetFrame(instance.TransformFromFrame(local));
            light.Light.Update(elapsed);
        }
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        LightBulb[] bulbs = new LightBulb[Math.Min(Lights.Count, MaxHardpointBulbs)];
        for (int bulbIndex = 0; bulbIndex < bulbs.Length; bulbIndex++)
        {
            bulbs[bulbIndex] = Lights[bulbIndex].Light;
        }
        LightBulb.DrawAll(bulbs, camera);
    }
}
