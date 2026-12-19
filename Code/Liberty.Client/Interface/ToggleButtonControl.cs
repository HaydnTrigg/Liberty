using Liberty.Client.Common;
using Liberty.Engine.Scene;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Interface;

public class ToggleButtonControl : ButtonControl
{
    public readonly Object3D SecondModel = new();

    public bool State;

    public override void Delete()
    {
        SecondModel.Delete();
        base.Delete();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        bool result = base.Setup(parent, setup);

        if (SecondMesh.Length != 0)
        {
            SecondModel.Load(SecondMesh, null, false);
            SecondModel.Instance?.ColorSource = Object.Color;
            PlaceSecondModel(this);
        }

        State = false;
        return result;
    }

    public void Initialize(string? model, string? toggledModel, string? sound, string? eventName, in Vector offset, string? hardpoint, in Vector size, bool noMeshRender, bool noColorChange, StringId toolTip, StringId toggledToolTip)
    {
        base.Initialize(model, toggledModel, sound, eventName, offset, hardpoint, size, noMeshRender, noColorChange, toolTip, toggledToolTip, UserCommand.None);

        if (toggledModel != null)
        {
            SecondModel.Load(toggledModel, null, false);
            SecondModel.Instance?.ColorSource = Object.Color;
            PlaceSecondModel(this);
        }

        State = false;
    }

    public override void Draw()
    {
        EngineInstance? instance;
        if (State)
        {
            instance = SecondModel.Instance;
            EngineInstance? saved = Object.Instance;
            Object.Instance = instance;
            base.Draw();
            Object.Instance = saved;
        }
        else
        {
            instance = Object.Instance;
            base.Draw();
        }
        OpenGl.Disable(GlCapability.DepthTest);

        if (WireColor != 0 && instance != null)
        {
            Matrix3 saved = instance?.Orientation ?? Matrix3.Identity;
            Matrix3 turned = default;
            turned.ComposeRotation(YawAxis, 180.0f);
            instance?.Orientation = turned;
            instance?.UpdateJoints();
            Rgba wire = Rgba.FromArgb(WireColor);
            Wireframe.Draw(WindowManager.Camera, instance, true, wire, true, 1.0f);
            instance?.Orientation = saved;
        }
        OpenGl.Disable(GlCapability.DepthTest);
    }

    public override void MoveTo(in Vector position)
    {
        base.MoveTo(position);
        if (SecondModel.Instance != null && Object.Instance != null)
        {
            SecondModel.Instance?.Transform = Object.Instance?.Transform ?? Transform.Identity;
            SecondModel.Instance?.UpdateJoints();
        }
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        base.TurnTo(orientation);
        if (SecondModel.Instance != null && Object.Instance != null)
        {
            SecondModel.Instance?.Orientation = (Object.Instance?.Transform ?? Transform.Identity).Orientation;
            SecondModel.Instance?.UpdateJoints();
        }
    }

    public override void Update()
    {
        if (!SecondModel.IsValid() && SecondMesh.Length != 0)
        {
            SecondModel.Load(SecondMesh, null, false);
            PlaceSecondModel(this);
        }

        UpdateOwn();

        if (HitTest(WindowManager.MousePosition))
        {
            if (State)
            {
                if (SecondToolTip != StringId.None)
                {
                    RequestToolTip(this, SecondToolTip);
                }
            }
            else if (ToolTip != StringId.None)
            {
                RequestToolTip(this, ToolTip);
            }
        }

        if (Pressed)
        {
            Vector direction = default;
            MouseRay.Direction(ref direction);
            if (HitTest(direction))
            {
                if (!Hover)
                {
                    NotifyEnter();
                }
            }
            else if (Inside)
            {
                NotifyLeave();
            }
        }
    }

    public override void Click()
    {
        base.Click();
        State = !State;
        NotifyParent(ControlNotification.ToggleChanged, 0);
    }

    public override void SetModelOffset(Vector offset)
    {
        this.Offset = offset;
        if (Object.Instance != null)
        {
            SecondModel.Instance?.Position = offset + Transform.Translation;
            SecondModel.Instance?.UpdateJoints();
        }
        base.SetModelOffset(offset);
    }

    private const uint YawAxis = 1;
}
