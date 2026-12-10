
namespace Liberty.Client;

public partial class ScriptCamera : GameCamera
{
    public override string? get_name()
    {
        return "ScriptCamera";
    }

    public global::Liberty.Engine.Thorn.ThornPlayer? engine;
    public SCGeoTransformControl? camera_control;
    public GameObjectGeoTransformControl? object_control;
    public int camera_entity;
    public int object_entity;
    public string name = "";
    public Transform frame = Transform.Identity;
}
