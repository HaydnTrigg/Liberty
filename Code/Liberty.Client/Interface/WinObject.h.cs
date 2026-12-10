
namespace Liberty.Client;

public partial class WinObject : Win3D
{
    public override void on_close()
    {
        if (@object.is_valid())
            @object.release();
        base.on_close();
    }

    public override void move_to(in Vector position)
    {
        transform.Translation = position;
        @object.set_position(position);
    }

    public override void update()
    {
        base.update();
        @object.set_transform(transform);
    }

    public void set_transform(in Transform t)
    {
        transform = t;
        @object.set_transform(transform);
        @object.update();
    }

    public Object3D @object = new();

    protected override void Destruct()
    {
        @object.Delete();
        base.Destruct();
    }
}

public partial class WinButton : WinObject
{
    public WinButton()
    {
        mouseOver = false;
        angle = 0.0f;
        speed = 180.0f;
    }

    public override void turn_to(in Matrix3 orientation)
    {
        transform.Orientation = orientation;
        @base = transform;
        @object.set_transform(transform);
        @object.update();
    }

    public override void move_to(in Vector position)
    {
        transform.Translation = position;
        @base.Translation = position;
        transform = @base;
        @object.set_transform(transform);
        @object.update();
    }

    public override void on_mouse_over(in Vector mouse)
    {
        mouseOver = hit_test(mouse);
    }

    public override void on_mouse_leave(in Vector mouse)
    {
        mouseOver = false;
    }

    public Transform @base = Transform.Identity;
    public bool mouseOver;
    public float angle;
    public float speed;
}
