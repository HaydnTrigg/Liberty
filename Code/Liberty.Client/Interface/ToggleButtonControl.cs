using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class ToggleButtonControl : ButtonControl
{
    public Object3D SecondModel = new();

    public bool State;

    protected override void Destruct()
    {
        SecondModel.Delete();
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        bool result = base.Setup(parent, argument);

        if (SecondMesh.Length != 0)
        {
            SecondModel.Load(SecondMesh, null, false);
            EngineHost.Engine.SetUserObject(SecondModel.GetInstance(), Object.Color);
            PlaceSecondModel(this);
        }

        State = false;
        return result;
    }

    public void Initialize(string? model, string? toggledModel, string? sound, string? eventName, in Vector offset, string? hardpoint, in Vector size, bool noMeshRender, bool noColorChange, int toolTip, int toggledToolTip)
    {
        base.Initialize(model, toggledModel, sound, eventName, offset, hardpoint, size, noMeshRender, noColorChange, toolTip, toggledToolTip, 0);

        if (toggledModel != null)
        {
            SecondModel.Load(toggledModel, null, false);
            EngineHost.Engine.SetUserObject(SecondModel.GetInstance(), Object.Color);
            PlaceSecondModel(this);
        }

        State = false;
    }

    public override void Draw()
    {
        int instance;
        if (State)
        {
            instance = SecondModel.GetInstance();
            int saved = Object.GetInstance();
            Object.Instance = instance;
            base.Draw();
            Object.Instance = saved;
        }
        else
        {
            instance = Object.GetInstance();
            base.Draw();
        }
        OpenGl.Disable(OpenGl.DepthTest);

        if (WireColor != 0 && instance != -1)
        {
            Matrix3 saved = EngineHost.Engine.GetOrientation(instance);
            Matrix3 turned = default;
            turned.ComposeRotation(YawAxis, 180.0f);
            EngineHost.Engine.SetOrientation(instance, turned);
            EngineHost.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
            Rgba wire = Rgba.FromArgb(WireColor);
            Wireframe.Draw(WindowManager.Camera, instance, true, wire, true, 1.0f, 0);
            EngineHost.Engine.SetOrientation(instance, saved);
        }
        OpenGl.Disable(OpenGl.DepthTest);
    }

    public override void MoveTo(in Vector position)
    {
        base.MoveTo(position);
        if (SecondModel.GetInstance() != -1 && Object.GetInstance() != -1)
        {
            EngineHost.Engine.SetTransform(SecondModel.GetInstance(), EngineHost.Engine.GetTransform(Object.GetInstance()));
            EngineHost.Engine.UpdateInstance(SecondModel.GetInstance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        base.TurnTo(orientation);
        if (SecondModel.GetInstance() != -1 && Object.GetInstance() != -1)
        {
            EngineHost.Engine.SetOrientation(SecondModel.GetInstance(),
                EngineHost.Engine.GetTransform(Object.GetInstance()).Orientation);
            EngineHost.Engine.UpdateInstance(SecondModel.GetInstance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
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

        if (HitTest(WindowManager.GetMousePosition()))
        {
            if (State)
            {
                if (SecondToolTip != 0)
                {
                    RequestToolTip(this, SecondToolTip);
                }
            }
            else if (ToolTip != 0)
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
        NotifyParent(ControlNotification.ToggleChanged, State ? 1 : 0);
    }

    public override void SetModelOffset(Vector offset)
    {
        this.Offset = offset;
        if (Object.GetInstance() != -1)
        {
            EngineHost.Engine.SetPosition(SecondModel.GetInstance(), offset + Transform.Translation);
            EngineHost.Engine.UpdateInstance(SecondModel.GetInstance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
        base.SetModelOffset(offset);
    }

    public void SetState(bool state)
    {
        this.State = state;
    }

    private const uint YawAxis = 1;
}
