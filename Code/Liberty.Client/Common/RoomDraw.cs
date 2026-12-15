using Liberty.Client.Bases;

namespace Liberty.Client.Common;

public sealed record RoomDraw(RoomObject Room, SupportObject Object) : global::Liberty.Rendering.Materials.IBatchClient
{
    public void Light() => Room.LightObject(Object);
}
