namespace Liberty.Engine.Thorn;

public sealed class ThornMotionPathEntity : ThornEntity
{
    public MotionPathProperties Properties;

    internal IMotionPath? MotionPath { get; private set; }

    internal override void Initialize() => MotionPath = Properties.Path;

    public override void Bind(ThornControl control)
    {
        base.Bind(control);
        MotionPath = control as IMotionPath;
    }

    public override void Release()
    {
        MotionPath = null;
        base.Release();
    }
}
