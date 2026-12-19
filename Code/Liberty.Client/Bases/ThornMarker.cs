using Liberty.Engine.Scene;
using Liberty.Engine.Thorn;

namespace Liberty.Client.Bases;

public class ThornMarker : ThornComponent
{
    public override EngineInstance? GetInstance() => null;

    public readonly Csys Frame = new();

    public ThornMarker(Csys csys, ThornScript script, ThornEntity entity) : base(csys, script, entity) => Frame.SetIdentity();

    public override void SetPosition(Vector position) => Frame.Position = SceneFrame.TransformFromFrame(position);

    public override void SetOrientation(Matrix3 orientation) => Frame.Orientation = SceneFrame.TransformFromFrame(orientation);

    public override Vector GetPosition(Vector position) => SceneFrame.TransformToFrame(Frame.Position);

    public override Matrix3 GetOrientation(Matrix3 orientation) => SceneFrame.TransformToFrame(Frame.Orientation);
}
