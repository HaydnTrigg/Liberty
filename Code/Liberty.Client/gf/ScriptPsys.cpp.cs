
namespace Liberty.Client;
using static Liberty.Client.ScriptPsys_cpp;

public partial class Thorn_Psys
{
    public Thorn_Psys(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        arch = null;
        frame.set_identity();
        sparam = 0;
    }

    public override void stop()
    {
        StopPSys();
        if (arch != null)
        {
            arch.Release();
        }
    }

    public override void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        effect.draw(camera);
    }

    public void set_effect(string? name)
    {
        arch = VisEffectArch_Find(new CacheString(name));
        if (arch != null)
        {
            arch.AddRef();
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Thorn_Psys: Failed to find [VisEffect] %s.", "Lancer/gf/ScriptPsys.cpp", 48, name);
        }
    }

    public override void SetPosition(Vector position)
    {
        frame.pos = position;
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        frame.orient = orientation;
    }

    public override void GetPosition(ref Vector position)
    {
        position = frame.pos;
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        orientation = frame.orient;
    }

    public override bool StartPSys()
    {
        if (arch != null)
        {
            effect.start(arch);
        }
        return true;
    }

    public override void StopPSys()
    {
        effect.stop();
    }

    public override void UpdatePSys(uint deltaTime)
    {
        float seconds = (float)((int)deltaTime * 0.001);
        if (effect.effect != null)
        {
            Transform transform = frame.get_transform();
            effect.effect.SetTransform(global::Liberty.Rendering.Alchemy.FxTransformSelector.Local, transform);
            effect.effect.UpdateTransforms(seconds);
            effect.effect.Update(seconds);
        }
    }

    public override void SetSParam(float sparam)
    {
        this.sparam = sparam;
        if (effect.effect != null)
        {
            effect.effect.SetSParam(sparam);
        }
    }

    public override void GetSParam(ref float sparam)
    {
        sparam = this.sparam;
    }
}

public partial class Thorn_PlayerEnginePsys
{
    public Thorn_PlayerEnginePsys(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        sparam = 0;
    }

    public override void stop()
    {
        StopPSys();
    }

    public override int get_instance()
    {
        return -1;
    }

    public override bool StartPSys()
    {
        ShipObject? ship = ShipObject_GetPlayer();
        if (ship != null)
        {
            ship.start_engines();
        }
        return true;
    }

    public override void StopPSys()
    {
        ShipObject? ship = ShipObject_GetPlayer();
        if (ship != null)
        {
            ship.stop_engines();
        }
    }

    public override void SetSParam(float sparam)
    {
        this.sparam = sparam;
        ShipObject? ship = ShipObject_GetPlayer();
        if (ship != null)
        {
            ship.set_engine_sparam(sparam);
        }
    }

    public override void GetSParam(ref float sparam)
    {
        sparam = this.sparam;
    }
}

internal static partial class ScriptPsys_cpp
{
}
