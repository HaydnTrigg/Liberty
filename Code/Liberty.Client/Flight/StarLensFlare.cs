using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Files.Ini;

namespace Liberty.Client.Flight;

public class StarLensFlare
{
    public readonly List<StarFlareBead> Beads = [];

    public string ShapeName = "";

    public Shape? Shape;

    public float MinRadius = 5.0f;

    public float MaxRadius = 800.0f;

    public virtual void Delete()
    {
    }

    public SectionLoadResult Load(string file, string? nickname) =>
        StarEffects.ReadSection(file, "lens_flare", nickname, (IniReader ini) =>
        {
            if (ini.IsValue("bead"))
            {
                StarFlareBead bead = new StarFlareBead();
                bead.Position = ini.GetFloat(0);
                bead.Size = ini.GetFloat(1);
                bead.R = ini.GetFloat(2);
                bead.G = ini.GetFloat(3);
                bead.B = ini.GetFloat(4);
                bead.A = ini.GetFloat(5);
                Beads.Add(bead);
            }
            else if (ini.IsValue("min_radius"))
            {
                MinRadius = ini.GetFloat(0);
            }
            else if (ini.IsValue("max_radius"))
            {
                MaxRadius = ini.GetFloat(0);
            }
            else if (ini.IsValue("shape"))
            {
                ShapeName = ini.Value ?? "";
            }
        });

    public void Draw(IRenderCamera camera, StarEffects.Star star, float alpha)
    {
        if (Shape == null)
        {
            Shape = StarEffects.Star.Shapes.FindShape(ShapeName);
        }
        ViewPane pane = camera.Pane;
        Vector point = star.ScreenPoint;
        Vector middle = new Vector((float)((pane.Left + pane.Right) * 0.5), (float)((pane.Top + pane.Bottom) * 0.5), 0.0f);
        float visible = (float)(1.0 - (1.0 - star.Visibility) * (1.0 - star.Visibility));
        float size = star.ScreenRadius;
        if (size > MaxRadius)
        {
            size = MaxRadius;
        }
        else if (size < MinRadius)
        {
            size = MinRadius;
        }
        int width = pane.Right - pane.Left;
        float scale = size * visible * alpha;
        Vector towardCenter = middle - point;
        float radius = (float)(width * 0.1);
        float limit = radius * radius;
        float distance = towardCenter.MagnitudeSquared();
        float fade = 1.0f;
        if (distance < limit)
        {
            fade = distance / limit;
        }
        Vector axis = towardCenter * 3.0f;
        if (Shape == null)
        {
            return;
        }

        OpenGl.BindTexture(Shape.GetPipelineHandle(0));
        OpenGl.Begin(PrimitiveMode.Quads);
        foreach (StarFlareBead? bead in Beads)
        {
            OpenGl.Color4f(bead.R, bead.G, bead.B, fade * bead.A);
            Vector center = point + axis * bead.Position;
            float halfSize = scale * bead.Size;
            OpenGl.TexCoord2f(0.0f, 0.0f);
            OpenGl.Vertex3f(center.X - halfSize, center.Y - halfSize, 0.0f);
            OpenGl.TexCoord2f(1.0f, 0.0f);
            OpenGl.Vertex3f(center.X + halfSize, center.Y - halfSize, 0.0f);
            OpenGl.TexCoord2f(1.0f, 1.0f);
            OpenGl.Vertex3f(center.X + halfSize, center.Y + halfSize, 0.0f);
            OpenGl.TexCoord2f(0.0f, 1.0f);
            OpenGl.Vertex3f(center.X - halfSize, center.Y + halfSize, 0.0f);
        }
        OpenGl.End();
    }
}
