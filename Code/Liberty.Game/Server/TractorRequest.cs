using System.Collections.Generic;

namespace Liberty.Game.Server;

public class TractorRequest
{
    public ObjectId Ship;
    public ushort Tractor;
    public List<ObjectId> Objects = new();
}
