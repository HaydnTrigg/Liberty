using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class StarSpineSet
{
    public List<StarSpine> Spines = [];

    public string ShapeName = "";

    public Shape? Shape;

    public float MinRadius = 1.0f;

    public float MaxRadius = 1000.0f;

    internal static float s_glowValueWeight = 0.8f;

    public SectionLoadResult Load(string file, string? nickname)
    {
        float radiusScale = 1.0f;
        SectionLoadResult result = StarEffects.ReadSection(file, "spines", nickname, (IniFileReader ini) =>
        {
            if (ini.IsValue("radius_scale"))
            {
                radiusScale = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("shape"))
            {
                ShapeName = ini.GetValueString(0) ?? "";
            }
            else if (ini.IsValue("min_radius"))
            {
                MinRadius = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("max_radius"))
            {
                MaxRadius = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("spine"))
            {
                StarSpine spine = new StarSpine();
                spine.X = 0.0f;
                spine.Y = 0.0f;
                spine.Length = ini.GetValueFloat(0);
                spine.Width = ini.GetValueFloat(1);
                spine.InnerColor = StarEffects.ReadColor(ini, 2);
                spine.OuterColor = StarEffects.ReadColor(ini, 5);
                spine.Alpha = ini.GetValueFloat(8);
                Spines.Add(spine);
            }
        });

        if (result == SectionLoadResult.Found)
        {
            float angle = 0.0f;
            int count = Spines.Count;
            float step = 2.0f * MathConstants.Pi / count;
            for (int spineIndex = 0; spineIndex < count; spineIndex++)
            {
                Spines[spineIndex].X = global::System.MathF.Cos(angle);
                Spines[spineIndex].Y = global::System.MathF.Sin(angle);
                angle += step;
            }
        }

        foreach (StarSpine spine in Spines)
        {
            spine.Length *= radiusScale;
            spine.Width *= radiusScale;
        }
        return result;
    }

    public void Draw(StarEffects.Star star, float alpha)
    {
        OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.One);
        if (Shape == null)
        {
            Shape = StarEffects.Star.Shapes.FindShape(ShapeName);
        }
        if (Shape == null)
        {
            return;
        }

        float size = star.ScreenRadius;
        if (size > MaxRadius)
        {
            size = MaxRadius;
        }
        else if (size < MinRadius)
        {
            size = MinRadius;
        }
        Vector point = star.ScreenPoint;
        StarLensGlow glow = star.LensGlow;
        float tween = glow.InteriorTween;
        float inner = tween * glow.RadiusScale * size;
        float outer = (float)((tween + 1.0) * (size * glow.RadiusScale) * 0.5);
        float centerValue = glow.Ring[0].Visibility;
        int count = Spines.Count;

        OpenGl.BindTexture(Shape.GetPipelineHandle(0));
        OpenGl.Begin(PrimitiveMode.Quads);
        for (int spineIndex = 0; spineIndex < count; spineIndex++)
        {
            StarSpine spine = Spines[spineIndex];
            float length = size * spine.Length;
            float width = (float)(size * spine.Width * 0.5);
            float x = spine.X;
            float y = spine.Y;

            Vector Corner(float along, float across)
            {
                return new Vector(point.X + along * x + across * y, point.Y + across * x - along * y, 0.0f);
            }

            Vector baseLeft = Corner(0.0f, -width);
            Vector innerLeft = Corner(inner, -width);
            Vector outerLeft = Corner(outer, -width);
            Vector tipLeft = Corner(length, -width);
            Vector baseRight = Corner(0.0f, width);
            Vector innerRight = Corner(inner, width);
            Vector outerRight = Corner(outer, width);
            Vector tipRight = Corner(length, width);

            float innerFraction = inner / length;
            float outerFraction = outer / length;
            float spineValue = GetSpineValue(spineIndex, count, star);
            float value = (float)(((1.0 - s_glowValueWeight) * star.Visibility + spineValue * s_glowValueWeight) * spine.Alpha * alpha);
            float innerU = Shape.U0 * (1.0f - innerFraction) + Shape.U1 * innerFraction;
            float outerU = Shape.U0 * (1.0f - outerFraction) + Shape.U1 * outerFraction;
            Vector innerColor = (1.0f - innerFraction) * spine.InnerColor + innerFraction * spine.OuterColor;
            Vector outerColor = (1.0f - outerFraction) * spine.InnerColor + outerFraction * spine.OuterColor;

            OpenGl.TexCoord2f(Shape.U0, Shape.V0);
            OpenGl.Color4f(spine.InnerColor.X, spine.InnerColor.Y, spine.InnerColor.Z, 0.0f);
            OpenGl.Vertex3fv(baseLeft);
            OpenGl.TexCoord2f(innerU, Shape.V0);
            OpenGl.Color4f(innerColor.X, innerColor.Y, innerColor.Z, value * centerValue);
            OpenGl.Vertex3fv(innerLeft);
            OpenGl.TexCoord2f(innerU, Shape.V1);
            OpenGl.Color4f(innerColor.X, innerColor.Y, innerColor.Z, value * centerValue);
            OpenGl.Vertex3fv(innerRight);
            OpenGl.TexCoord2f(Shape.U0, Shape.V1);
            OpenGl.Color4f(spine.InnerColor.X, spine.InnerColor.Y, spine.InnerColor.Z, 0.0f);
            OpenGl.Vertex3fv(baseRight);

            OpenGl.TexCoord2f(innerU, Shape.V0);
            OpenGl.Color4f(innerColor.X, innerColor.Y, innerColor.Z, value * centerValue);
            OpenGl.Vertex3fv(innerLeft);
            OpenGl.TexCoord2f(outerU, Shape.V0);
            OpenGl.Color4f(outerColor.X, outerColor.Y, outerColor.Z, value);
            OpenGl.Vertex3fv(outerLeft);
            OpenGl.TexCoord2f(outerU, Shape.V1);
            OpenGl.Color4f(outerColor.X, outerColor.Y, outerColor.Z, value);
            OpenGl.Vertex3fv(outerRight);
            OpenGl.TexCoord2f(innerU, Shape.V1);
            OpenGl.Color4f(innerColor.X, innerColor.Y, innerColor.Z, value * centerValue);
            OpenGl.Vertex3fv(innerRight);

            OpenGl.TexCoord2f(outerU, Shape.V0);
            OpenGl.Color4f(outerColor.X, outerColor.Y, outerColor.Z, value);
            OpenGl.Vertex3fv(outerLeft);
            OpenGl.TexCoord2f(Shape.U1, Shape.V0);
            OpenGl.Color4f(spine.OuterColor.X, spine.OuterColor.Y, spine.OuterColor.Z, value);
            OpenGl.Vertex3fv(tipLeft);
            OpenGl.TexCoord2f(Shape.U1, Shape.V1);
            OpenGl.Color4f(spine.OuterColor.X, spine.OuterColor.Y, spine.OuterColor.Z, value);
            OpenGl.Vertex3fv(tipRight);
            OpenGl.TexCoord2f(outerU, Shape.V1);
            OpenGl.Color4f(outerColor.X, outerColor.Y, outerColor.Z, value);
            OpenGl.Vertex3fv(outerRight);
        }
        OpenGl.End();
    }

    public float GetSpineValue(int index, int count, StarEffects.Star star)
    {
        StarLensGlow glow = star.LensGlow;
        float value = 0.0f;
        int weight;
        switch (count)
        {
            case 12:
            {
                int entry = index + 1;
                if (entry > 12)
                {
                    entry -= 12;
                }
                value = glow.Ring[entry].Visibility;
                weight = 1;
                if (glow.Detail > 2)
                {
                    value += glow.InnerRing[index].Visibility;
                    weight = 2;
                }
                value /= weight;
                break;
            }
            case 4:
            case 6:
            {
                int entry = count == 6 ? index * 2 : index * 3;
                int ringBefore = (entry + 11) % 12 + 1;
                int ringCenter = entry + 1;
                if (ringCenter > 12)
                {
                    ringCenter -= 12;
                }
                int ringAfter = entry + 2;
                if (ringAfter > 12)
                {
                    ringAfter -= 12;
                }
                value = (float)(glow.Ring[ringCenter].Visibility * 2.0);
                value += glow.Ring[ringBefore].Visibility;
                value += glow.Ring[ringAfter].Visibility;
                weight = 4;
                if (glow.Detail > 2)
                {
                    int innerBefore = entry - 1;
                    if (innerBefore < 0)
                    {
                        innerBefore += 12;
                    }
                    int innerAfter = entry + 1;
                    if (innerAfter > 11)
                    {
                        innerAfter -= 12;
                    }
                    value += glow.InnerRing[innerBefore].Visibility;
                    value += (float)(glow.InnerRing[entry].Visibility * 3.0);
                    value += glow.InnerRing[innerAfter].Visibility;
                    weight = 9;
                }
                value /= weight;
                break;
            }
            case 2:
            {
                int entry = index * 6;
                int ringFarBefore = entry - 1;
                if (ringFarBefore < 1)
                {
                    ringFarBefore += 12;
                }
                int ringCenter = entry + 1;
                if (ringCenter > 12)
                {
                    ringCenter -= 12;
                }
                int ringAfter = entry + 2;
                if (ringAfter > 12)
                {
                    ringAfter -= 12;
                }
                value = glow.Ring[ringFarBefore].Visibility;
                value += (float)(glow.Ring[(entry + 11) % 12 + 1].Visibility * 2.0);
                value += (float)(glow.Ring[ringCenter].Visibility * 4.0);
                value += (float)(glow.Ring[ringAfter].Visibility * 2.0);
                value += glow.Ring[entry + 3].Visibility;
                weight = 10;
                if (glow.Detail > 2)
                {
                    int innerFarBefore = entry - 2;
                    if (innerFarBefore < 0)
                    {
                        innerFarBefore += 12;
                    }
                    int innerBefore = entry - 1;
                    if (innerBefore < 0)
                    {
                        innerBefore += 12;
                    }
                    int innerAfter = entry + 1;
                    if (innerAfter > 11)
                    {
                        innerAfter -= 12;
                    }
                    int innerFarAfter = entry + 2;
                    if (innerFarAfter > 11)
                    {
                        innerFarAfter -= 12;
                    }
                    value += glow.InnerRing[innerFarBefore].Visibility;
                    value += (float)(glow.InnerRing[innerBefore].Visibility * 3.0);
                    value += (float)(glow.InnerRing[entry].Visibility * 6.0);
                    value += (float)(glow.InnerRing[innerAfter].Visibility * 3.0);
                    value += glow.InnerRing[innerFarAfter].Visibility;
                    weight = 24;
                }
                value /= weight;
                break;
            }
        }
        return value;
    }
}
