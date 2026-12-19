using System;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Graphics;

namespace Liberty.Client.Interface;

public class UIWindowDeform : Window3D
{
    public void ReleaseCharacter()
    {
        if (Character.IsValid())
        {
            Character.Destroy();
        }
    }

    public void PlaceCharacter()
    {
        Transform characterTransform = Transform.Identity;
        characterTransform.Orientation.SetOrientation(0.0f, 0.0f, 180.0f);
        Character.SetFloorHeight(FloorHeight);
        characterTransform.Translation = new Vector(0.0f, 0.0f, Distance);
        Character.SetPosition(characterTransform.Translation);
        Character.SetOrientation(characterTransform.Orientation);
    }

    public readonly EngineCharacter Character = new();

    public readonly EngineCamera Camera = new();

    public float BoxWidth;

    public float BoxHeight;

    public float Distance;

    public float FloorHeight;

    public UIWindowDeform()
    {
        BoxWidth = BoxHeight = 0.0f;
        Distance = -5.0f;
        FloorHeight = -1.0f;
        Camera.SetViewport(WindowManager.Camera.ScreenPane);
        Camera.SetClip(WindowManager.Camera.NearClip, WindowManager.Camera.FarClip);
        Camera.SetFovX(WindowManager.Camera.HalfFovX);
    }

    public override void Delete()
    {
        ReleaseCharacter();
        Character.Delete();
        base.Delete();
    }

    public void SetCostume(string? name)
    {
        ReleaseCharacter();

        if (CostumeDescriptions.Get() is not { } costumes)
        {
            return;
        }

        uint id = costumes.FindCostumeId(name);
        if (id == 0)
        {
            return;
        }

        Costume parts = new();
        costumes.GetCostume((int)id, ref parts);
        if (!Character.Create(parts))
        {
            Log.Notice($"Failed to create costume \"{name}\".");
            return;
        }
        if (Character.IsValid())
        {
            PlaceCharacter();
        }
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        UIPage.SizeParameters? sizeParameters = (UIPage.SizeParameters?)setup;

        base.Setup(parent, setup);
        if (sizeParameters != null)
        {
            BoxWidth = sizeParameters.Width;
            BoxHeight = sizeParameters.Height;
        }
        return true;
    }

    public override void Place(in Transform transform)
    {
        Transform placed = transform;
        placed.Translation = transform.Translation + transform.Orientation * new Vector(BoxWidth * 0.5f, BoxHeight * -0.5f, 0.0f);
        base.Place(placed);

        Vector topLeft = Transform * new Vector(BoxWidth * -0.5f, BoxHeight * 0.5f, 0.0f);
        Vector bottomRight = Transform * new Vector(BoxWidth * 0.5f, BoxHeight * -0.5f, 0.0f);

        Vector screenTopLeft = default;
        Vector screenBottomRight = default;
        WindowManager.Camera.PointToScreen(ref screenTopLeft.X, ref screenTopLeft.Y, ref screenTopLeft.Z, topLeft);
        WindowManager.Camera.PointToScreen(ref screenBottomRight.X, ref screenBottomRight.Y, ref screenBottomRight.Z, bottomRight);

        ViewPane pane = new();
        pane.Left = FloatToInt(screenTopLeft.X);
        pane.Top = FloatToInt(screenTopLeft.Y);
        pane.Right = FloatToInt(screenBottomRight.X);
        pane.Bottom = FloatToInt(screenBottomRight.Y);
        Camera.SetPane(pane);
    }

    public override void MoveTo(in Vector position)
    {
        Transform.Translation = position;
        if (Character.IsValid())
        {
            PlaceCharacter();
            Character.Advance(0.0f);
        }
    }

    public override void Update()
    {
        base.Update();

        if (Character.IsValid())
        {
            Character.Advance((float)FrameTiming.GetDelta());
        }
    }

    public override void Draw()
    {
        if (Character.IsValid())
        {
            Span<int> meshes = stackalloc int[4];
            OpenGl.SetCamera(Camera);
            OpenGl.SetViewportToCamera(Camera);
            RenderHost.Pipeline.States.CullMode = CullMode.Clockwise;
            RenderHost.Pipeline.States.ZFunction = CompareFunction.LessEqual;
            Character.Deformable?.Deform(meshes, 0.0f);
            Character.Deformable?.Render(Camera, null);
            OpenGl.SetCamera(WindowManager.Camera);
            OpenGl.SetViewportToCamera(WindowManager.Camera);
        }
        base.Draw();
    }
}
