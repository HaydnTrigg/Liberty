using Liberty.Client.Bases;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Common;

public sealed record RoomDraw(RoomObject Room, SupportObject Object) : IBatchClient
{
    public void Light() => Room.LightObject(Object);
}
