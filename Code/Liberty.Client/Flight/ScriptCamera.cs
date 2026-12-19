using System;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Engine.Cameras;
using Liberty.Engine.Thorn;
using Liberty.Files;

namespace Liberty.Client.Flight;

public class ScriptCamera : GameCamera
{
    public ThornPlayer? ScriptPlayer;
    public readonly CameraTransformControl CameraControl;
    public readonly GameObjectGeoTransformControl ObjectControl;
    public ThornEntity? CameraEntity;
    public ThornEntity? ObjectEntity;
    public string ScriptFile = "";
    public Transform Frame = Transform.Identity;

    public ScriptCamera()
    {
        ScriptPlayer = null;
        CameraControl = new CameraTransformControl();
        ObjectControl = new GameObjectGeoTransformControl();
    }

    public override void Delete()
    {
        ObjectControl.Delete();
        base.Delete();
    }

    public void ReleaseScript()
    {
        if (ScriptPlayer == null)
        {
            return;
        }

        CameraEntity?.Release();
        CameraEntity = null;
        ObjectEntity?.Release();
        ObjectEntity = null;
        ScriptPlayer = null;
        ScriptFile = "";
        ObjectControl.Object.Clear();
    }

    public void SetScript(string? scriptFile, SpaceObject? @object, Transform? scriptFrame)
    {
        ReleaseScript();
        ObjectControl.Object.CopyFrom(@object);
        ScriptFile = scriptFile ?? "";
        if (scriptFrame is Transform given)
        {
            Frame = given;
        }
    }

    public override bool Activate(ViewPane pane)
    {
        ScriptPlayer = new ThornPlayer();

        ObjectControl.Frame = Frame;
        string? file = DataFolder.FullPath(ScriptFile);
        if (!ScriptPlayer.LoadScript(file))
        {
            Log.Warning($"ScriptCamera load failed: {file}");
            return false;
        }

        foreach (ThornEntity entity in ScriptPlayer.Entities)
        {
            if (entity.EntityType == ThornEntityType.Monitor)
            {
                entity.Bind(CameraControl);
                CameraEntity = entity;
            }
            if (entity.UserString("main_object") != null)
            {
                entity.Bind(ObjectControl);
                ObjectEntity = entity;
            }
        }
        ScriptPlayer.Start(0);

        bool result = base.Activate(pane);
        Letterbox.Set(1.0f, 3.0f);
        if (Space.GetPlayer() is { } player)
        {
            ClientMain.Server.RequestInvincibility(player.GetId(), true, InvincibilityReason.CutScene, Player.ClientId);
        }
        return result;
    }

    public override void Deactivate()
    {
        ReleaseScript();
        base.Deactivate();
        if (Space.GetPlayer() is { } player)
        {
            ClientMain.Server.RequestInvincibility(player.GetId(), false, InvincibilityReason.CutScene, Player.ClientId);
        }
        Letterbox.Set(0.0f, 3.0f);
    }

    public override void Update(float delta)
    {
        if (ScriptPlayer == null)
        {
            return;
        }

        ScriptPlayer.Update(DoubleToInt(delta * 1000.0));
        SetTransform(Frame * new Transform(CameraControl.Orientation, CameraControl.Position));
    }

    public override bool IsFinished()
    {
        if (ScriptPlayer == null)
        {
            return true;
        }
        return ScriptPlayer.State == ThornState.Complete;
    }
}
