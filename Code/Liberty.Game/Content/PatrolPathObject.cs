using System;
using System.Collections.Generic;

namespace Liberty.Game.Content;

public class PatrolPathObject : IEquatable<PatrolPathObject>
{
    public PatrolPathObject(ObjectId @object)
    {
        this.Object = @object;
    }

    public bool Equals(PatrolPathObject? other)
    {
        return other != null && Object == other.Object;
    }

    public ObjectId Object;

    public List<int> Points = new();

    public const float PathObjectRangeSquared = (float)(5000.0f * 5000.0f);
}
