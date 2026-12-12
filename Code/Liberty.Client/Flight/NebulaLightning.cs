using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class NebulaLightning
{
    public NebulaLightning()
    {
        Active = false;
    }

    protected virtual void Destruct()
    {
        Stop();
    }

    public void Delete() => Destruct();

    public float Timer;
    public float Intensity;
    public Vector Color;
    public float Gap;
    public Shape?[] Shapes = new Shape?[4];
    public LightningBolt[] Bolts = Arrays.New<LightningBolt>(8);
    public int[] States = new int[8];
    public bool Active;

    public void Load(IniFileReader ini)
    {
        Stop();
        while (ini.ReadValue())
        {
            if (ini.IsValue("gap"))
            {
                Gap = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("color"))
            {
                Vector rgb = default;
                rgb.X = ini.GetValueFloat(0);
                rgb.Y = ini.GetValueFloat(1);
                rgb.Z = ini.GetValueFloat(2);
                Color = rgb / 255.0f;
            }
        }
        for (int shapeIndex = 0; shapeIndex < Shapes.Length; shapeIndex++)
        {
            Shapes[shapeIndex] = null;
        }
        Timer = (float)((-0.8f - SpaceRandom.NextFraction() * 0.7f) * Gap);
        Active = true;
    }

    public void Stop()
    {
        Active = false;
    }

    public void DrawBolt(LightningBolt? bolt, in Vector camera)
    {
        Vector side = Vector.Cross(bolt!.End - bolt.Start, camera - bolt.Start);
        Vector center = (bolt.Start + bolt.End) * 0.5f;
        side.Resize((center - bolt.Start).Magnitude());
        Vector back = (bolt.Start - center) * 1.15f;
        Vector across = side * 1.15f;
        global::System.Span<Vector> corners = stackalloc Vector[4] { center + back, center + across, center - back, center - across };
        Shape? shape = bolt.Shape;

        OpenGl.TexCoord2f(shape!.U0, shape.V0);
        OpenGl.Vertex3f(corners[0].X, corners[0].Y, corners[0].Z);
        OpenGl.TexCoord2f(shape.U1, shape.V0);
        OpenGl.Vertex3f(corners[1].X, corners[1].Y, corners[1].Z);
        OpenGl.TexCoord2f(shape.U1, shape.V1);
        OpenGl.Vertex3f(corners[2].X, corners[2].Y, corners[2].Z);
        OpenGl.TexCoord2f(shape.U0, shape.V1);
        OpenGl.Vertex3f(corners[3].X, corners[3].Y, corners[3].Z);
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (!Active || Timer < 0.0f || Shapes[0] == null)
        {
            return;
        }
        OpenGl.Disable(OpenGl.CullFace);
        OpenGl.Enable(OpenGl.Blend);
        OpenGl.BlendFunction(OpenGl.One, OpenGl.One);
        OpenGl.DepthMask(0);
        Vector flicker = Color * (float)SpaceRandom.NextFraction();
        flicker = flicker * Intensity;
        OpenGl.SetCamera(camera);
        OpenGl.BindTexture(Shapes[0]!.GetPipelineHandle(0));
        OpenGl.Color3f(flicker.X, flicker.Y, flicker.Z);
        OpenGl.Begin(OpenGl.Quads);
        for (int boltIndex = 0; boltIndex < 8; boltIndex++)
        {
            if (States[boltIndex] < 3)
            {
                DrawBolt(Bolts[boltIndex], camera!.Position);
            }
        }
        OpenGl.End();
        OpenGl.DepthMask(1);
        OpenGl.Disable(OpenGl.Blend);
        OpenGl.Enable(OpenGl.CullFace);
    }
}
