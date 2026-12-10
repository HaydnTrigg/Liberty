
namespace Liberty.Client;
using static Liberty.Client.ScriptMarker_cpp;

public partial class Thorn_Marker
{
    public Thorn_Marker(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        frame.set_identity();
    }

    public override void SetPosition(Vector position)
    {
        frame.pos = csys.trans_from_frame(position);
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        frame.orient = csys.trans_from_frame(orientation);
    }

    public override void GetPosition(ref Vector position)
    {
        position = csys.trans_to_frame(frame.pos);
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        orientation = csys.trans_to_frame(frame.orient);
    }
}

public partial class Thorn_MarkerReference
{
    public Thorn_MarkerReference(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        reference = null;
    }
}

internal static partial class ScriptMarker_cpp
{
}
