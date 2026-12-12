namespace Liberty.Client.Common;

public class MultiTexturePrimitiveBuilder : PrimitiveBuilder<MultiTextureVertex>
{
    public MultiTexturePrimitiveBuilder(global::Liberty.Graphics.RenderPipeline? pipeline = null, uint blockSize = 128) : base(pipeline, blockSize)
    {
        LastSecondU = LastSecondV = 0.0f;
    }

    public void MultiTexCoord2f(float secondU, float secondV)
    {
        LastSecondU = secondU;
        LastSecondV = secondV;
    }

    public new void Vertex3f(float x, float y, float z)
    {
        ref MultiTextureVertex vertex = ref NextVertex();
        vertex.R = LastR;
        vertex.G = LastG;
        vertex.B = LastB;
        vertex.A = LastA;
        vertex.U = LastU;
        vertex.V = LastV;
        vertex.SecondU = LastSecondU;
        vertex.SecondV = LastSecondV;
        vertex.Position.X = x;
        vertex.Position.Y = y;
        vertex.Position.Z = z;
        CurrentVertex++;
        VerifyBuffer();
    }

    public float LastSecondU;
    public float LastSecondV;
}
