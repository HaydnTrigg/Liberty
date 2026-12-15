namespace Liberty.Client.Flight;

public class MeshBuffers
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public FieldVertex[] Vertices = [];
    public uint VertexCount = 0;
    public ushort[] Indices = [];
    public uint IndexCount = 0;
}
