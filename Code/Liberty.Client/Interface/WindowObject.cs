using Liberty.Graphics;

namespace Liberty.Client.Interface;

public class WindowObject : Window3D
{
    public override void OnClose()
    {
        if (Object.IsValid())
            Object.Release();
        base.OnClose();
    }

    public override void MoveTo(in Vector position)
    {
        Transform.Translation = position;
        Object.SetPosition(position);
    }

    public override void Update()
    {
        base.Update();
        Object.SetTransform(Transform);
    }

    public void SetTransform(in Transform transform)
    {
        Transform = transform;
        Object.SetTransform(Transform);
        Object.UpdateInstance();
    }

    public readonly Object3D Object = new();

    public override void Delete()
    {
        Object.Delete();
        base.Delete();
    }

    public override void Draw()
    {
        if (!Visible)
            return;

        base.Draw();
        RenderHost.Pipeline.States.ZFunction = CompareFunction.Always;
        RenderHost.Pipeline.States.ZWriteEnable = true;
        Object.Draw(WindowManager.Camera, false, 1.0f);
    }

    public void Create(Window3D? parent, string? file, string? materials)
    {
        if (Object.Load(file, materials, false))
            Setup(parent, null);
    }
}
