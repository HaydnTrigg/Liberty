namespace Liberty.Client.Bases;

public class ThornMarker : ThornComponent
{
    public override int GetInstance()
    {
        return -1;
    }

    public Csys Frame = new();

    public ThornMarker(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        Frame.SetIdentity();
    }

    public override void SetPosition(Vector position)
    {
        Frame.Position = SceneFrame.TransformFromFrame(position);
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        Frame.Orientation = SceneFrame.TransformFromFrame(orientation);
    }

    public override void GetPosition(ref Vector position)
    {
        position = SceneFrame.TransformToFrame(Frame.Position);
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        orientation = SceneFrame.TransformToFrame(Frame.Orientation);
    }
}
