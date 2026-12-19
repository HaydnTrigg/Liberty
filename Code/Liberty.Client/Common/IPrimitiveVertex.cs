using Liberty.Platform;

namespace Liberty.Client.Common;

public interface IPrimitiveVertex
{
    static abstract VertexFormat FvfVertexTypeFlags { get; }

    Vector Position { get; set; }

    byte B { get; set; }

    byte G { get; set; }

    byte R { get; set; }

    byte A { get; set; }

    float U { get; set; }

    float V { get; set; }
}
