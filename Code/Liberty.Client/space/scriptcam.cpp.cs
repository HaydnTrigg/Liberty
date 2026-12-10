
namespace Liberty.Client;
using static Liberty.Client.scriptcam_cpp;

public abstract partial class DACom_GTC : global::Liberty.Engine.Thorn.IGeoTransformControl
{

    public abstract void SetPosition(Vector position);

    public abstract void SetOrientation(Matrix3 orientation);

    public abstract void GetPosition(ref Vector position);

    public abstract void GetOrientation(ref Matrix3 orientation);
}

public partial class SCGeoTransformControl : DACom_GTC
{
    public override void SetPosition(Vector value)
    {
        position = value;
    }

    public override void SetOrientation(Matrix3 value)
    {
        orientation = value;
    }

    public override void GetPosition(ref Vector value)
    {
        value = position;
    }

    public override void GetOrientation(ref Matrix3 value)
    {
        value = orientation;
    }

    public Vector position;
    public Matrix3 orientation;
}

public partial class GameObjectGeoTransformControl : DACom_GTC
{
    public override void SetPosition(Vector value)
    {
    }

    public override void SetOrientation(Matrix3 value)
    {
    }

    public override void GetPosition(ref Vector value)
    {
        if (@object.get() != null)
        {
            world.Translation = @object.get()!.get_position();
        }
        value = frame.InverseRotateTranslate(world.Translation);
    }

    public override void GetOrientation(ref Matrix3 value)
    {
        if (@object.get() != null)
        {
            world.Orientation = @object.get()!.get_orientation();
        }
        value = frame.Orientation.Transpose() * world.Orientation;
    }

    public Watcher<IObjRW> @object = new();
    public Transform frame = Transform.Identity;
    public Transform world = Transform.Identity;

    protected virtual void Destruct()
    {
        @object.Delete();
    }

    public void Delete() => Destruct();
}

public partial class ScriptCamera
{
    public ScriptCamera()
    {
        engine = null;
        camera_control = new SCGeoTransformControl();
        object_control = new GameObjectGeoTransformControl();
        camera_entity = -1;
        object_entity = -1;
    }

    protected override void Destruct()
    {
        object_control!.Delete();
        base.Destruct();
    }

    public void release_script()
    {
        if (engine == null)
        {
            return;
        }

        if (camera_entity != -1)
        {
            engine.Release(camera_entity);
            camera_entity = -1;
        }
        if (object_entity != -1)
        {
            engine.Release(object_entity);
            object_entity = -1;
        }
        engine = null;
        name = "";
        object_control!.@object.clear();
    }

    public void set_script(string? script, IObjRW? @object, in Transform script_frame)
    {
        release_script();
        object_control!.@object.CopyFrom(@object);
        name = Text.Fit(script ?? "", 259);
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in script_frame))
        {
            frame = script_frame;
        }
    }

    public override bool activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        engine = new global::Liberty.Engine.Thorn.ThornPlayer();

        object_control!.frame = frame;
        string? file = GetFullFilename(name);
        if (engine.LoadScript(file) != global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: ScriptCamera load failed: %s\n", "Lancer/space/scriptcam.cpp", 171, file);
            return false;
        }

        int count = engine.EntityCount;
        for (int i = 0; i < count; i++)
        {
            if (engine.GetEntityDataByIndex(i)!.EntityType == global::Liberty.Engine.Thorn.ThornEntityType.Monitor)
            {
                engine.Bind(i, camera_control!);
                camera_entity = i;
            }
            if (ThornGetUserString(engine, i, "main_object") != null)
            {
                engine.Bind(i, object_control);
                object_entity = i;
            }
        }
        engine.Start(0);

        bool result = base.activate(pane);
        Letterbox_Set(1.0f, 3.0f);
        GameObject? player = Space_GetPlayer();
        if (player != null)
        {
            Globals.g_pServer!.SPRequestInvincibility(player.get_id(), true, INVINCIBILITY_CUT_SCENE, clientID);
        }
        return result;
    }

    public override void deactivate()
    {
        release_script();
        base.deactivate();
        GameObject? player = Space_GetPlayer();
        if (player != null)
        {
            Globals.g_pServer!.SPRequestInvincibility(player.get_id(), false, INVINCIBILITY_CUT_SCENE, clientID);
        }
        Letterbox_Set(0.0f, 3.0f);
    }

    public override void update(float dt)
    {
        if (engine == null)
        {
            return;
        }

        engine.Update(DoubleToInt(dt * 1000.0));
        Vector position = default;
        camera_control!.GetPosition(ref position);
        Matrix3 orientation = new Matrix3();
        camera_control.GetOrientation(ref orientation);
        set_transform(frame * new Transform(orientation, position));
    }

    public override bool is_finished()
    {
        if (engine == null)
        {
            return true;
        }
        return engine.State == global::Liberty.Engine.Thorn.ThornState.Complete;
    }
}

internal static partial class scriptcam_cpp
{
}
