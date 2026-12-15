using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class StarLensGlow
{
    public void SetDetail(float detail)
    {
        DroppedDetailLevels = FloatToInt(MaxDetail * (1.0f - detail) + 0.5f);
    }

    public StarLensGlowEntry[] Ring = Arrays.New<StarLensGlowEntry>(13);

    public StarLensGlowEntry[] InnerRing = Arrays.New<StarLensGlowEntry>(12);

    public int[] Diagonals = new int[12];
    public Vector InnerColor;

    public Vector MixedColor;
    public Vector OuterColor;
    public float RadiusScale;

    public int Detail;

    public int MaxDetail;

    public int DroppedDetailLevels;

    public string ShapeName = "";

    public Shape? Shape;

    public bool TextureAlpha;

    public float FadeInSeconds;

    public float FadeOutSeconds;

    public float InteriorTween;

    public float InteriorRayTween;

    public int[] DetailFlareSizes = new int[5];

    internal static int s_ringEntries = 13;

    internal static int s_firstSegment = 0;

    internal static int s_segments = 12;

    internal static bool s_drawCore = true;

    internal static int s_coreEntries = 12;

    internal static bool s_drawWithoutBlending = false;

    internal static PhysicsSystem.RayHit[] s_rayHits = Arrays.New<PhysicsSystem.RayHit>(6);

    internal static bool IsBlocked(StarEffects.Star star, in Vector start, in Vector end, global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        Solar? solar = Solar.Cast((ClientGameObject?)star.SolarObject);
        GameObject? player = null;
        if (Space.IsInside())
        {
            player = Space.GetPlayer()?.GetCommonObject();
        }

        int count = PhysicsSystem.FindRayCollisions(CurrentSystem.GetId(), start, end, s_rayHits);
        float limit = star.ScreenRadius * 0.65f;
        for (int hitIndex = 0; hitIndex < count; hitIndex++)
        {
            GameObject @object = s_rayHits[hitIndex].RequiredObject;
            if (@object.IsShieldPart(s_rayHits[hitIndex].Part))
            {
                continue;
            }
            if (@object == solar || @object == player)
            {
                continue;
            }
            Vector view = camera.InverseTransform.RotateTranslate(@object.Transform.Translation);
            if (view.Z > -0.1f)
            {
                view.Z = -0.1f;
            }
            float size = camera.HorizontalProjectionConstant * camera.ZNear * (-1.0f / view.Z) * @object.Radius;
            if (size > limit)
            {
                return true;
            }
        }
        return false;
    }

    internal static float HiddenAt(StarEffects.Star star, global::Liberty.Engine.Cameras.IRenderCamera camera, in Vector from, float distance, in Vector point)
    {
        Vector direction = default;
        camera.ScreenToPoint(ref direction, point.X, point.Y);
        direction.Normalize();
        Vector end = from + direction * distance;
        return IsBlocked(star, from, end, camera) ? 1.0f : 0.0f;
    }

    internal static int DiagonalState(float value)
    {
        if (value > 0.999f)
        {
            return 1;
        }
        if (value < 0.001f)
        {
            return -1;
        }
        return 0;
    }

    internal static void ChooseDiagonal(ref int diagonal, float outerFirst, float outerSecond, float innerFirst, float innerSecond)
    {
        int first = DiagonalState(innerFirst);
        int second = DiagonalState(innerSecond);
        if (first == second)
        {
            first = DiagonalState(outerFirst);
            second = DiagonalState(outerSecond);
            if (first == second)
            {
                return;
            }
        }
        if (first == 1)
        {
            diagonal = 0;
        }
        else if (first == -1)
        {
            diagonal = 1;
        }
        else if (second == 1)
        {
            diagonal = 1;
        }
        else
        {
            diagonal = 0;
        }
    }

    public StarLensGlow()
    {
        for (int segmentIndex = 0; segmentIndex < Diagonals.Length; segmentIndex++)
        {
            Diagonals[segmentIndex] = 1;
        }
        InnerColor = new Vector(1.0f, 1.0f, 1.0f);
        MixedColor = new Vector(1.0f, 1.0f, 1.0f);
        OuterColor = new Vector(1.0f, 1.0f, 1.0f);
        InteriorRayTween = 1.0f;
        FadeInSeconds = 0.25f;
        FadeOutSeconds = 0.25f;
        TextureAlpha = false;
        Shape = null;
        Detail = 0;
        DroppedDetailLevels = 0;
        InteriorTween = 0.5f;
        RadiusScale = 2.0f;
        MaxDetail = 5;
        DetailFlareSizes[0] = 8;
        DetailFlareSizes[1] = 15;
        DetailFlareSizes[2] = 25;
        DetailFlareSizes[3] = 40;
        DetailFlareSizes[4] = 60;
    }

    public SectionLoadResult Load(string file, string? nickname)
    {
        SectionLoadResult result = StarEffects.ReadSection(file, "lens_glow", nickname, (IniFileReader ini) =>
        {
            if (ini.IsValue("shape"))
            {
                ShapeName = ini.GetValueString() ?? "";
            }
            else if (ini.IsValue("radius_scale"))
            {
                RadiusScale = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("inner_color"))
            {
                InnerColor = StarEffects.ReadColor(ini, 0);
            }
            else if (ini.IsValue("outer_color"))
            {
                OuterColor = StarEffects.ReadColor(ini, 0);
            }
            else if (ini.IsValue("glow_fade_in_seconds"))
            {
                FadeInSeconds = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("glow_fade_out_seconds"))
            {
                FadeOutSeconds = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("interior_tween"))
            {
                InteriorTween = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("interior_ray_tween"))
            {
                InteriorRayTween = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("max_LOD"))
            {
                MaxDetail = DoubleToInt(ini.GetValueNumber(0));
            }
        });
        MixedColor = InnerColor * (float)(1.0 - InteriorTween) + OuterColor * InteriorTween;
        return result;
    }

    public void Build()
    {
        Ring[0].U = 0.5f;
        Ring[0].V = 0.5f;
        Ring[0].X = 0.0f;
        Ring[0].Y = 0.0f;
        for (int pointIndex = 1; pointIndex < 13; pointIndex++)
        {
            double angle = (pointIndex - 1) * (MathConstants.Pi / 6.0);
            float cosine = (float)global::System.Math.Cos(angle);
            float sine = (float)global::System.Math.Sin(angle);
            Ring[pointIndex].X = cosine;
            Ring[pointIndex].Y = -sine;
            Ring[pointIndex].U = (float)((cosine + 1.0) * 0.5);
            Ring[pointIndex].V = (float)(0.5 - sine * 0.5);
        }

        float centerWeight = 1.0f - InteriorTween;
        float ringWeight = InteriorTween;
        for (int pointIndex = 0; pointIndex < 12; pointIndex++)
        {
            InnerRing[pointIndex].X = ringWeight * Ring[pointIndex + 1].X + centerWeight * Ring[0].X;
            InnerRing[pointIndex].Y = ringWeight * Ring[pointIndex + 1].Y + centerWeight * Ring[0].Y;
            InnerRing[pointIndex].U = ringWeight * Ring[pointIndex + 1].U + centerWeight * Ring[0].U;
            InnerRing[pointIndex].V = ringWeight * Ring[pointIndex + 1].V + centerWeight * Ring[0].V;
        }
    }

    public void UpdateVisibility(global::Liberty.Engine.Cameras.IRenderCamera camera, StarEffects.Star star, float seconds)
    {
        float rise = seconds / FadeInSeconds;
        float fall = seconds / FadeOutSeconds;
        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        int width = pane.Right - pane.Left + 1;
        int height = pane.Bottom - pane.Top + 1;
        Vector point = star.ScreenPoint;
        float flareSize = star.ScreenRadius;

        Detail = 5;
        for (int level = 0; level < 5; level++)
        {
            if (DetailFlareSizes[level] > flareSize)
            {
                Detail = level;
                break;
            }
        }
        Detail = Detail < DroppedDetailLevels ? 0 : Detail - DroppedDetailLevels;
        if (Detail > MaxDetail)
        {
            Detail = MaxDetail;
        }

        float glowSize = flareSize * RadiusScale;
        if (glowSize < 50.0f)
        {
            glowSize = 50.0f;
        }
        Vector from = camera.Position;
        float distance = (star.SolarObject.GetPosition() - from).Magnitude();

        void UpdateKey(StarLensGlowEntry key, in Vector keyPoint, float scale)
        {
            if (keyPoint.X > -glowSize && width + glowSize > keyPoint.X && keyPoint.Y > -glowSize && height + glowSize > keyPoint.Y)
            {
                key.Update(HiddenAt(star, camera, from, distance, keyPoint), rise, fall, scale);
            }
            else
            {
                key.Update(1.0f, rise, fall, scale);
            }
        }

        Vector keyPosition = point;
        keyPosition.X += flareSize * Ring[0].X;
        keyPosition.Y += flareSize * Ring[0].Y;
        UpdateKey(Ring[0], keyPosition, 1.0f);

        int ringStep = 14;
        int innerStep = 14;
        switch (Detail)
        {
            case 1:
                ringStep = 4;
                break;
            case 2:
                ringStep = 2;
                break;
            case 3:
                ringStep = 2;
                innerStep = 2;
                break;
            case 4:
                ringStep = 1;
                innerStep = 2;
                break;
            case 5:
                ringStep = 1;
                innerStep = 1;
                break;
        }

        if (Detail > 2)
        {
            float scale = (float)((Ring[0].Visibility + 1.0) * 0.5);
            for (int keyIndex = 0; keyIndex < 12; keyIndex += innerStep)
            {
                keyPosition = point;
                keyPosition.X += flareSize * InnerRing[keyIndex].X * InteriorRayTween;
                keyPosition.Y += flareSize * InnerRing[keyIndex].Y * InteriorRayTween;
                UpdateKey(InnerRing[keyIndex], keyPosition, scale);
            }
        }
        if (Detail > 0)
        {
            float scale = (float)((Ring[0].Visibility + 1.0) * 0.5);
            for (int keyIndex = 1; keyIndex < 13; keyIndex += ringStep)
            {
                keyPosition = point;
                keyPosition.X += flareSize * Ring[keyIndex].X;
                keyPosition.Y += flareSize * Ring[keyIndex].Y;
                if (Detail > 2)
                {
                    scale = (float)((InnerRing[keyIndex - 1].Visibility + 1.0) * 0.5);
                }
                UpdateKey(Ring[keyIndex], keyPosition, scale);
            }
        }

        static float Between(float first, float second)
        {
            return (float)(first > second ? second * 0.7 + first * 0.3 : second * 0.3 + first * 0.7);
        }

        switch (Detail)
        {
            case 0:
                for (int keyIndex = 1; keyIndex < 13; keyIndex++)
                {
                    Ring[keyIndex].Visibility = Ring[0].Visibility;
                }
                break;
            case 1:
            case 2:
            case 3:
            case 4:
                while (ringStep > 1)
                {
                    int half = ringStep / 2;
                    for (int keyIndex = 1; keyIndex < 13; keyIndex += ringStep)
                    {
                        int next = keyIndex + ringStep;
                        if (next > 12)
                        {
                            next -= 12;
                        }
                        Ring[keyIndex + half].Visibility = Between(Ring[keyIndex].Visibility, Ring[next].Visibility);
                    }
                    ringStep = half;
                }
                if (Detail == 2)
                {
                    for (int keyIndex = 0; keyIndex < 12; keyIndex += 2)
                    {
                        InnerRing[keyIndex].Visibility = (float)((Ring[keyIndex + 1].Visibility + Ring[0].Visibility) * 0.5);
                    }
                }
                if (Detail > 2)
                {
                    while (innerStep > 1)
                    {
                        int half = innerStep / 2;
                        for (int keyIndex = 0; keyIndex < 12; keyIndex += innerStep)
                        {
                            int next = keyIndex + innerStep;
                            if (next > 11)
                            {
                                next -= 12;
                            }
                            InnerRing[keyIndex + half].Visibility = Between(InnerRing[keyIndex].Visibility, InnerRing[next].Visibility);
                        }
                        innerStep = half;
                    }
                }
                break;
        }
    }

    public void Fade(float seconds)
    {
        float rise = seconds / FadeInSeconds;
        float fall = seconds / FadeOutSeconds;
        foreach (StarLensGlowEntry key in Ring)
        {
            key.Update(1.0f, rise, fall, 1.0f);
        }
        foreach (StarLensGlowEntry key in InnerRing)
        {
            key.Update(1.0f, rise, fall, 1.0f);
        }
    }

    public void Draw(StarEffects.Star star, float alpha)
    {
        if (Shape == null)
        {
            Shape = StarEffects.Star.Shapes.FindShape(ShapeName);
            TextureAlpha = StarEffects.HasTextureAlpha(Shape);
        }
        if (Shape == null)
        {
            return;
        }

        if (TextureAlpha)
        {
            OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.One);
        }
        else
        {
            OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.One);
        }
        if (s_drawWithoutBlending)
        {
            OpenGl.Disable(GlCapability.Blend);
        }

        Vector point = star.ScreenPoint;
        float size = RadiusScale * star.ScreenRadius;
        OpenGl.BindTexture(Shape.GetPipelineHandle(0));
        if (Detail < 3)
        {
            OpenGl.Begin(PrimitiveMode.TriangleFan);
            Ring[0].Draw(point, size, InnerColor, alpha);
            for (int keyIndex = 1; keyIndex < s_ringEntries; keyIndex++)
            {
                Ring[keyIndex].Draw(point, size, OuterColor, alpha);
            }
            Ring[1].Draw(point, size, OuterColor, alpha);
            OpenGl.End();
        }
        else
        {
            OpenGl.Begin(PrimitiveMode.Triangles);
            for (int segmentIndex = s_firstSegment; segmentIndex < s_segments; segmentIndex++)
            {
                int next = segmentIndex + 1;
                if (next > 11)
                {
                    next -= 12;
                }
                int first = segmentIndex + 1;
                if (first > 12)
                {
                    first -= 12;
                }
                int second = segmentIndex + 2;
                if (second > 12)
                {
                    second -= 12;
                }
                ChooseDiagonal(ref Diagonals[segmentIndex], Ring[first].Visibility, Ring[second].Visibility, InnerRing[segmentIndex].Visibility, InnerRing[next].Visibility);
                if (Diagonals[segmentIndex] == 0)
                {
                    InnerRing[next].Draw(point, size, MixedColor, alpha);
                    InnerRing[segmentIndex].Draw(point, size, MixedColor, alpha);
                    Ring[first].Draw(point, size, OuterColor, alpha);
                    InnerRing[next].Draw(point, size, MixedColor, alpha);
                    Ring[first].Draw(point, size, OuterColor, alpha);
                    Ring[second].Draw(point, size, OuterColor, alpha);
                }
                else
                {
                    InnerRing[next].Draw(point, size, MixedColor, alpha);
                    InnerRing[segmentIndex].Draw(point, size, MixedColor, alpha);
                    Ring[second].Draw(point, size, OuterColor, alpha);
                    InnerRing[segmentIndex].Draw(point, size, MixedColor, alpha);
                    Ring[first].Draw(point, size, OuterColor, alpha);
                    Ring[second].Draw(point, size, OuterColor, alpha);
                }
            }
            OpenGl.End();
            if (s_drawCore)
            {
                OpenGl.BindTexture(Shape.GetPipelineHandle(0));
                OpenGl.Begin(PrimitiveMode.TriangleFan);
                Ring[0].Draw(point, size, InnerColor, alpha);
                for (int keyIndex = 0; keyIndex < s_coreEntries; keyIndex++)
                {
                    InnerRing[keyIndex].Draw(point, size, MixedColor, alpha);
                }
                InnerRing[0].Draw(point, size, MixedColor, alpha);
                OpenGl.End();
            }
        }
        if (s_drawWithoutBlending)
        {
            OpenGl.Enable(GlCapability.Blend);
        }
    }

    public float GetValue()
    {
        if (Detail == 0)
        {
            return Ring[0].Visibility;
        }
        float center = Ring[0].Visibility;
        float sum = 0.0f;
        for (int keyIndex = 1; keyIndex < 13; keyIndex++)
        {
            sum += Ring[keyIndex].Visibility;
        }
        if (Detail < 3)
        {
            return (float)((sum / 12.0) * 0.8 + center * 0.2);
        }
        for (int keyIndex = 0; keyIndex < 12; keyIndex++)
        {
            sum += InnerRing[keyIndex].Visibility;
        }
        return (float)((sum / 24.0) * 0.9 + center * 0.1);
    }
}
