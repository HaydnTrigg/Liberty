namespace Liberty.Client.Flight;

public class MeshBuffers
{
    public virtual void Delete()
    {
    }

    public FieldVertex[] Vertices = [];
    public uint VertexCount;
    public ushort[] Indices = [];
    public uint IndexCount;
}
