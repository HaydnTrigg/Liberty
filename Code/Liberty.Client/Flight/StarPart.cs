using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class StarPart
{
    public string ShapeName = "";

    public float Radius = 1.0f;
    public Vector InnerColor = new(1.0f, 1.0f, 1.0f);
    public Vector OuterColor = new(1.0f, 1.0f, 1.0f);

    public Shape? Shape;

    public bool TextureAlpha = false;

    internal static void FindShape(StarPart part)
    {
        part.Shape = StarEffects.Star.Shapes.FindShape(part.ShapeName);
        part.TextureAlpha = StarEffects.HasTextureAlpha(part.Shape);
    }

    public SectionLoadResult Load(string file, string? nickname)
    {
        return StarEffects.ReadSection(file, "star_glow", nickname, (IniFileReader ini) =>
        {
            if (ini.IsValue("shape"))
            {
                ShapeName = ini.GetValueString() ?? "";
            }
            else if (ini.IsValue("scale"))
            {
                Radius = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("inner_color"))
            {
                InnerColor = StarEffects.ReadColor(ini, 0);
            }
            else if (ini.IsValue("outer_color"))
            {
                OuterColor = StarEffects.ReadColor(ini, 0);
            }
        });
    }

    public void Draw(in Vector position, float size, in Vector upAxis, in Vector right, float alpha)
    {
        if (Shape == null)
        {
            return;
        }
        OpenGl.Enable(GlCapability.Blend);
        if (TextureAlpha)
        {
            OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
        }
        else
        {
            OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.InverseSourceColor);
        }
        OpenGl.BindTexture(Shape.GetPipelineHandle(0));

        Vector halfRight = right * size * Radius;
        Vector halfUp = upAxis * size * Radius;
        Vector topLeft = position - halfRight + halfUp;
        Vector topRight = position + halfRight + halfUp;
        Vector bottomRight = position + halfRight - halfUp;
        Vector bottomLeft = position - halfRight - halfUp;
        Vector middle = (topLeft + topRight + bottomRight + bottomLeft) * 0.25f;
        Vector top = (topLeft + topRight) * 0.5f;
        Vector rightMiddle = (bottomRight + topRight) * 0.5f;
        Vector bottom = (bottomLeft + bottomRight) * 0.5f;
        Vector leftMiddle = (bottomLeft + topLeft) * 0.5f;

        float uLeft = Shape.U0;
        float uRight = Shape.U1;
        float uMiddle = (uLeft + uRight) * 0.5f;
        float vTop = Shape.V0;
        float vBottom = Shape.V1;
        float vMiddle = (vTop + vBottom) * 0.5f;

        OpenGl.Begin(PrimitiveMode.TriangleFan);
        OpenGl.Color4f(InnerColor.X, InnerColor.Y, InnerColor.Z, alpha);
        OpenGl.TexCoord2f(uMiddle, vMiddle);
        OpenGl.Vertex3fv(middle);
        OpenGl.Color4f(OuterColor.X, OuterColor.Y, OuterColor.Z, alpha);
        OpenGl.TexCoord2f(uLeft, vTop);
        OpenGl.Vertex3fv(topLeft);
        OpenGl.TexCoord2f(uMiddle, vTop);
        OpenGl.Vertex3fv(top);
        OpenGl.TexCoord2f(uRight, vTop);
        OpenGl.Vertex3fv(topRight);
        OpenGl.TexCoord2f(uRight, vMiddle);
        OpenGl.Vertex3fv(rightMiddle);
        OpenGl.TexCoord2f(uRight, vBottom);
        OpenGl.Vertex3fv(bottomRight);
        OpenGl.TexCoord2f(uMiddle, vBottom);
        OpenGl.Vertex3fv(bottom);
        OpenGl.TexCoord2f(uLeft, vBottom);
        OpenGl.Vertex3fv(bottomLeft);
        OpenGl.TexCoord2f(uLeft, vMiddle);
        OpenGl.Vertex3fv(leftMiddle);
        OpenGl.TexCoord2f(uLeft, vTop);
        OpenGl.Vertex3fv(topLeft);
        OpenGl.End();
    }
}
