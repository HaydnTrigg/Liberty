using System;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ScriptCamera : GameCamera
{
    public global::Liberty.Engine.Thorn.ThornPlayer? ScriptPlayer;
    public readonly CameraTransformControl CameraControl;
    public readonly GameObjectGeoTransformControl ObjectControl;
    public int CameraEntity;
    public int ObjectEntity;
    public string ScriptFile = "";
    public Transform Frame = Transform.Identity;

    public ScriptCamera()
    {
        ScriptPlayer = null;
        CameraControl = new CameraTransformControl();
        ObjectControl = new GameObjectGeoTransformControl();
        CameraEntity = -1;
        ObjectEntity = -1;
    }

    protected override void Destruct()
    {
        ObjectControl.Delete();
        base.Destruct();
    }

    public void ReleaseScript()
    {
        if (ScriptPlayer == null)
        {
            return;
        }

        if (CameraEntity != -1)
        {
            ScriptPlayer.Release(CameraEntity);
            CameraEntity = -1;
        }
        if (ObjectEntity != -1)
        {
            ScriptPlayer.Release(ObjectEntity);
            ObjectEntity = -1;
        }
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

    public override bool Activate(global::Liberty.Engine.Cameras.ViewPane pane)
    {
        ScriptPlayer = new global::Liberty.Engine.Thorn.ThornPlayer();

        ObjectControl.Frame = Frame;
        string? file = GamePaths.GetFullFileName(ScriptFile);
        if (ScriptPlayer.LoadScript(file) != global::Liberty.Files.FileSystems.GeneralResult.Ok)
        {
            GameLog.Warning($"ScriptCamera load failed: {file}");
            return false;
        }

        int entityCount = ScriptPlayer.EntityCount;
        for (int entityIndex = 0; entityIndex < entityCount; entityIndex++)
        {
            if (Require(ScriptPlayer.GetEntityDataByIndex(entityIndex)).EntityType == global::Liberty.Engine.Thorn.ThornEntityType.Monitor)
            {
                ScriptPlayer.Bind(entityIndex, CameraControl);
                CameraEntity = entityIndex;
            }
            if (ThornScripts.GetUserString(ScriptPlayer, entityIndex, "main_object") != null)
            {
                ScriptPlayer.Bind(entityIndex, ObjectControl);
                ObjectEntity = entityIndex;
            }
        }
        ScriptPlayer.Start(0);

        bool result = base.Activate(pane);
        Letterbox.Set(1.0f, 3.0f);
        ClientGameObject? player = Space.GetPlayer();
        if (player != null)
        {
            ClientMain.Server.RequestInvincibility(player.GetId(), true, InvincibilityReason.CutScene, Player.ClientId);
        }
        return result;
    }

    public override void Deactivate()
    {
        ReleaseScript();
        base.Deactivate();
        ClientGameObject? player = Space.GetPlayer();
        if (player != null)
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
        Vector position = default;
        CameraControl.GetPosition(ref position);
        Matrix3 orientation = new Matrix3();
        CameraControl.GetOrientation(ref orientation);
        SetTransform(Frame * new Transform(orientation, position));
    }

    public override bool IsFinished()
    {
        if (ScriptPlayer == null)
        {
            return true;
        }
        return ScriptPlayer.State == global::Liberty.Engine.Thorn.ThornState.Complete;
    }
}
