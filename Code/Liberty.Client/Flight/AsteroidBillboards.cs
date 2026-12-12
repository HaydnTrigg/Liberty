using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class AsteroidBillboards
{
    public AsteroidBillboards()
    {
        UpAxis = new Vector(0.0f, 1.0f, 0.0f);
        MaxSuns = 4;
        Diffuse = new Vector(1.0f, 1.0f, 1.0f);
        Ambient = new Vector(1.0f, 1.0f, 1.0f);
        ColorShift = new Vector(1.0f, 1.0f, 1.0f);
        SphereRadius = 2500.0f;
        StartDistance = 1500.0f;
        SphereDistance = 4000.0f;
        Rocks = null;
        FullDensityCount = 100;
        RockCount = 100;
        Zone = null;
        FieldShare = 1.0f;
        Shape = null;
        MinSize = 500.0f;
        MaxSize = 100.0f;
        FadeDistance = 700.0f;
        FadePercent = 0.3f;
        FullAlphaDepth = 2000.0f;
        ZeroAlphaDepth = 1500.0f;
        AmbientIntensity = 1.0f;
        Density = 1.0f;
        DistanceScale = 1.0f;
        Loaded = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public float SphereRadius;
    public float SphereDistance;
    public float StartDistance;
    public BillboardRock[]? Rocks;
    public int FullDensityCount;
    public int RockCount;
    public Universe.Zone? Zone;
    public float FieldShare;
    public Shape? Shape;
    public float MinSize;
    public float MaxSize;
    public float FadeDistance;
    public float FadePercent;
    public Vector UpAxis;
    public float FullAlphaDepth;
    public float ZeroAlphaDepth;
    public int MaxSuns;
    public Vector Diffuse;
    public Vector Ambient;
    public Vector ColorShift;
    public float AmbientIntensity;
    public float Density;
    public float DistanceScale;
    public bool Loaded;

    internal static VertexBatch s_rockBatch = new VertexBatch(global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse | global::Liberty.Graphics.VertexFormat.Texture1);

    internal const float CornerLean = 1.0f;
    internal const float CornerWrap = 0.5f;

    internal const float ViewAngle = 0.6108652949333191f;

    internal static bool RandomBool()
    {
        return GameRandom.NextSingle() > 0.5f;
    }

    internal static float CornerLight(in Vector normal, in Vector axis, in Vector direction)
    {
        Vector leaned = normal + axis * CornerLean;
        leaned.Normalize();
        float dot = Vector.Dot(leaned, direction);
        if (dot < -CornerWrap)
        {
            return 0.0f;
        }
        return (dot + CornerWrap) / (CornerWrap + 1.0f);
    }

    public void Load(IniFileReader ini, ShapeMap shapes)
    {
        FadePercent = 0.3f;
        Loaded = true;
        while (ini.ReadValue())
        {
            if (ini.IsValue("shape"))
            {
                Shape = shapes.FindShape(ini.GetValueString());
            }
            else if (ini.IsValue("count"))
            {
                FullDensityCount = DoubleToInt(ini.GetValueNumber(0));
            }
            else if (ini.IsValue("size"))
            {
                MinSize = (float)ini.GetValueNumber(0);
                MaxSize = (float)ini.GetValueNumber(1);
                if (MaxSize < MinSize)
                {
                    (MinSize, MaxSize) = (MaxSize, MinSize);
                }
            }
            else if (ini.IsValue("start_dist"))
            {
                StartDistance = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("fade_dist_percent"))
            {
                float value = (float)ini.GetValueNumber(0);
                FadePercent = 1.0f < value ? 1.0f : value < 0.0f ? 0.0f : value;
            }
            else if (ini.IsValue("ambient_intensity"))
            {
                AmbientIntensity = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("color_shift"))
            {
                ColorShift = ini.GetVector();
            }
        }
    }

    public void Build()
    {
        if (!Loaded)
        {
            return;
        }
        RockCount = FloatToInt(FullDensityCount * Density);
        if (RockCount <= 0)
        {
            GameLog.Error("Billboard rock count is not > 0  If we have no rocks to draw, this instance should not exist");
            Rocks = null;
            RockCount = 0;
            return;
        }
        Rocks = Arrays.New<BillboardRock>(RockCount);
        float sizeRange = MaxSize - MinSize;
        float share = (float)(1.0 / RockCount);
        for (int rockIndex = 0; rockIndex < RockCount; rockIndex++)
        {
            Rocks[rockIndex].Position = new Vector(0.0f, 0.0f, 0.0f);
            Rocks[rockIndex].Size = (GameRandom.NextSingle() * sizeRange + MinSize) * 0.5f;
            Rocks[rockIndex].Alpha = 1.0f;
            Rocks[rockIndex].Shown = true;
            for (int flipIndex = 0; flipIndex < Rocks[rockIndex].Flips.Length; flipIndex++)
            {
                Rocks[rockIndex].Flips[flipIndex] = RandomBool();
            }
            Rocks[rockIndex].IndexFraction = rockIndex * share;
        }
        if (StartDistance > 0.0f)
        {
            float distance = DistanceScale * StartDistance;
            double tangent = global::System.Math.Tan(ViewAngle);
            SphereRadius = (float)(distance * tangent / (1.0 - tangent));
            SphereDistance = SphereRadius + distance;
            FadeDistance = SphereRadius * FadePercent;
        }
        if (Shape != null && RenderHost.Pipeline.IsTexture(Shape.GetPipelineHandle(0)) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            Shape = null;
        }
    }

    public bool InRange(in Vector position)
    {
        if (Zone == null)
        {
            return true;
        }
        float reach = (SphereDistance + SphereRadius) * 1.25f;
        Vector offset = position - Zone.GetPosition();
        float radius = Zone.GetRadius() + reach;
        float distance = offset.MagnitudeSquared();
        if (distance > radius * radius)
        {
            return false;
        }
        distance = global::System.MathF.Sqrt(distance);
        offset = offset * (1.0f / distance);
        return distance - Zone.GetEdgeDistance(offset) <= reach;
    }

    public void LightCorners(in Vector position, in Vector normal, in Vector axisB, in Vector axisA, ref Vector centerColor, ref Vector colorA, ref Vector colorNegativeA, ref Vector colorB, ref Vector colorNegativeB)
    {
        global::System.Span<EngineLight?> lights = new EngineLight?[16];
        int lightCount = GameLight.FindNear(lights, 16, position, 100.0f, false);
        byte[] rgb = new byte[3];
        EngineLight.GetAmbient(rgb);
        colorA = new Vector(rgb[0], rgb[1], rgb[2]);
        colorA = colorA * (AmbientIntensity / 255.0f);
        colorA = ColorMath.Modulate(colorA, Ambient);
        colorA = ColorMath.Modulate(colorA, ColorShift);
        centerColor = colorNegativeA = colorB = colorNegativeB = colorA;

        int sunCount = 0;
        for (int lightIndex = 0; lightIndex < lightCount && sunCount < MaxSuns; lightIndex++)
        {
            EngineLight? sun = lights[lightIndex];
            if (sun!.Type != EngineLight.Directional)
            {
                continue;
            }
            Vector direction = default;
            Vector color = default;
            Vector light = new Vector(0.0f, 0.0f, 0.0f);
            sun.Illuminate(position, ref direction, ref light, ref color);
            color = ColorMath.Modulate(color, Diffuse);
            colorA = colorA + light;
            colorA = colorA + color * CornerLight(normal, axisA, direction);
            colorNegativeA = colorNegativeA + light;
            colorNegativeA = colorNegativeA + color * CornerLight(normal, -axisA, direction);
            colorB = colorB + light;
            colorB = colorB + color * CornerLight(normal, axisB, direction);
            colorNegativeB = colorNegativeB + light;
            colorNegativeB = colorNegativeB + color * CornerLight(normal, -axisB, direction);
            centerColor = centerColor + light;
            centerColor = centerColor + color * CornerLight(normal, new Vector(0.0f, 0.0f, 0.0f), direction);
            sunCount++;
        }
        ColorMath.Saturate(ref colorA);
        ColorMath.Saturate(ref colorNegativeA);
        ColorMath.Saturate(ref colorB);
        ColorMath.Saturate(ref colorNegativeB);
        ColorMath.Saturate(ref centerColor);
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, Exclusion.AsteroidExclusionZoneManager? exclusions, int excludeType)
    {
        Vector position = camera!.Position;
        Vector forward = -camera.Orientation.GetK();
        Vector center = position + forward * SphereDistance;
        Vector right = Vector.Cross(forward, UpAxis);
        float inverseLength = (float)(1.0f / global::System.Math.Sqrt(right.X * right.X + right.Y * right.Y + right.Z * right.Z));
        right.X *= inverseLength;
        right.Y *= inverseLength;
        right.Z *= inverseLength;
        UpAxis = Vector.Cross(right, forward);
        inverseLength = (float)(1.0f / global::System.Math.Sqrt(UpAxis.X * UpAxis.X + UpAxis.Y * UpAxis.Y + UpAxis.Z * UpAxis.Z));
        UpAxis.X *= inverseLength;
        UpAxis.Y *= inverseLength;
        UpAxis.Z *= inverseLength;

        Vector colorA = default;
        Vector colorNegativeA = default;
        Vector colorB = default;
        Vector colorNegativeB = default;
        Vector centerColor = default;
        if (ClientConfig.IsOptionOn(ConfigOption.Lighting))
        {
            LightCorners(position, forward, UpAxis, right, ref centerColor, ref colorA, ref colorNegativeA, ref colorB, ref colorNegativeB);
        }
        else
        {
            colorA = colorNegativeA = colorB = colorNegativeB = centerColor = Diffuse;
        }

        Vector CornerColor(BillboardRock rock)
        {
            int corner = (rock.Flips[0] ? 1 : 0) + (rock.Flips[1] ? 1 : 0) * 2;
            switch (corner)
            {
                case 1:
                    return colorNegativeA;
                case 2:
                    return colorB;
                case 3:
                    return colorNegativeB;
                default:
                    return colorA;
            }
        }

        if (Shape == null)
        {
            return;
        }

        double sphereRadiusSquared = SphereRadius * SphereRadius;
        bool cut = ((EngineCamera)camera).Cut;
        double fadeSquared = (double)FadeDistance * FadeDistance;
        double inverseFadeSquared = 1.0 / fadeSquared;
        double fadeStartSquared = sphereRadiusSquared - fadeSquared;

        global::Liberty.Graphics.RenderPipeline? pipeline = RenderHost.Pipeline;
        global::Liberty.Rendering.PipelineExtensions.SetModelView(pipeline!, camera.InverseTransform);
        pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        uint alphaReference = 0;
        pipeline.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaReference);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 0x80);
        pipeline.SetTexture(0, Shape.GetPipelineHandle(0));
        pipeline.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
        RenderStateLists.ApplyToStage(pipeline, 0, RenderStateLists.ModulateStage);
        RenderStateLists.ApplyToStage(pipeline, 1, RenderStateLists.DisabledStage);
        RenderStateLists.Apply(pipeline, RenderStateLists.VertexColor);
        RenderStateLists.Apply(pipeline, RenderStateLists.UnlitOpaque);

        bool Place(BillboardRock rock)
        {
            if (Zone != null && Zone.GetImmersion(rock.Position) == 0.0f)
            {
                rock.Shown = false;
                return false;
            }
            if (exclusions != null)
            {
                float share = -1.0f;
                if (exclusions.IsExcluded(rock.Position, (Exclusion.ExcludeObjectType)excludeType, ref share))
                {
                    rock.Shown = false;
                    return false;
                }
                if (rock.IndexFraction > (share > 0.0f ? share : FieldShare))
                {
                    rock.Shown = false;
                }
            }
            return true;
        }

        int fadingCount = 0;
        s_rockBatch.SetBuffers(pipeline, RenderHost.Pipeline);
        if (s_rockBatch.Begin(RockCount * 3))
        {
            for (int rockIndex = 0; rockIndex < RockCount; rockIndex++)
            {
                BillboardRock rock = Rocks![rockIndex];
                double distanceSquared;
                if (cut)
                {
                    rock.Position = center + RandomPoints.InsideSphere(SphereRadius);
                    rock.Shown = true;
                    if (!Place(rock))
                    {
                        continue;
                    }
                    distanceSquared = (rock.Position - center).MagnitudeSquared();
                }
                else
                {
                    distanceSquared = (rock.Position - center).MagnitudeSquared();
                    if (distanceSquared > sphereRadiusSquared + 10.0)
                    {
                        rock.Shown = true;
                        rock.Position = center + RandomPoints.OnUnitSphere() * SphereRadius;
                        rock.Alpha = 0.0f;
                        Place(rock);
                        continue;
                    }
                }

                if (!rock.Shown)
                {
                    continue;
                }
                float depth = Vector.Dot(forward, rock.Position - position);
                if (depth > SphereDistance)
                {
                    float narrowing = 1.0f - (SphereRadius - (depth - SphereDistance)) / SphereRadius;
                    float scale = 1.0f < narrowing ? 1.0f : narrowing;
                    float edge = ((1.0f - FadePercent) * scale * 0.5f + FadePercent) * SphereRadius;
                    edge = edge * edge;
                    if (distanceSquared > sphereRadiusSquared - edge)
                    {
                        rock.Alpha = (float)((sphereRadiusSquared - distanceSquared) / edge);
                    }
                    else
                    {
                        rock.Alpha = 1.0f;
                    }
                }
                else if (distanceSquared > fadeStartSquared)
                {
                    rock.Alpha = (float)((sphereRadiusSquared - distanceSquared) * inverseFadeSquared);
                }
                else
                {
                    rock.Alpha = 1.0f;
                }

                if (rock.Alpha < 0.02f)
                {
                    continue;
                }
                if (depth < FullAlphaDepth)
                {
                    if (depth < ZeroAlphaDepth)
                    {
                        rock.Alpha = 0.0f;
                    }
                    else
                    {
                        rock.Alpha *= (depth - ZeroAlphaDepth) / (FullAlphaDepth - ZeroAlphaDepth);
                    }
                }
                if (rock.Alpha < 1.0f)
                {
                    fadingCount++;
                    continue;
                }
                DrawRock(rock, right, UpAxis, CornerColor(rock), centerColor);
            }
            s_rockBatch.End();

            if (fadingCount > 0)
            {
                pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
                pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 5);
                RenderStateLists.Apply(pipeline, RenderStateLists.UnlitTranslucent);
                if (s_rockBatch.Begin(fadingCount * 3))
                {
                    int drawnCount = 0;
                    for (int rockIndex = 0; rockIndex < RockCount; rockIndex++)
                    {
                        BillboardRock rock = Rocks![rockIndex];
                        if (!rock.Shown || rock.Alpha >= 1.0f || rock.Alpha <= 0.02f)
                        {
                            continue;
                        }
                        if (++drawnCount > fadingCount)
                        {
                            GameLog.Error("asteroid billboard render count mistake");
                        }
                        else
                        {
                            DrawRock(rock, right, UpAxis, CornerColor(rock), centerColor);
                        }
                    }
                    s_rockBatch.End();
                }
            }
        }

        s_rockBatch.SetBuffers(null, null);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullClockwise);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaReference);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 0u);
        RenderStateLists.Apply(pipeline, RenderStateLists.NoVertexColor);
        RenderStateLists.Apply(pipeline, RenderStateLists.LitOpaque);
    }

    public void DrawRock(BillboardRock? rock, in Vector right, in Vector upward, in Vector color, in Vector centerColor)
    {
        Vector horizontal = rock!.Size * 2.0f * right;
        Vector vertical = rock.Size * 2.0f * upward;
        s_rockBatch.SetColor(color.X, color.Y, color.Z, rock.Alpha);

        float firstU;
        float firstV;
        float secondU;
        float secondV;
        switch ((rock.Flips[0] ? 1 : 0) + (rock.Flips[1] ? 1 : 0) * 2)
        {
            case 0:
                firstU = 0.0f;
                firstV = 0.0f;
                secondU = 1.0f;
                secondV = 0.0f;
                break;
            case 1:
                firstU = 1.0f;
                firstV = 0.0f;
                secondU = 1.0f;
                secondV = 1.0f;
                break;
            case 2:
                firstU = 1.0f;
                firstV = 1.0f;
                secondU = 0.0f;
                secondV = 1.0f;
                break;
            default:
                firstU = 0.0f;
                firstV = 1.0f;
                secondU = 0.0f;
                secondV = 0.0f;
                break;
        }

        Vector side = rock.Flips[2] ? horizontal : vertical;
        Vector outward = rock.Flips[2] ? vertical : horizontal;
        if (rock.Flips[3])
        {
            outward = outward * -1.0f;
        }

        Vector firstCorner = rock.Position - side;
        Vector secondCorner = rock.Position + side;
        Vector tip = rock.Position + outward;
        s_rockBatch.SetTextureCoordinates(firstU, firstV);
        s_rockBatch.Vertex(firstCorner.X, firstCorner.Y, firstCorner.Z);
        s_rockBatch.SetTextureCoordinates(secondU, secondV);
        s_rockBatch.Vertex(secondCorner.X, secondCorner.Y, secondCorner.Z);
        s_rockBatch.SetColor(centerColor.X, centerColor.Y, centerColor.Z, rock.Alpha);
        s_rockBatch.SetTextureCoordinates(0.5f, 0.5f);
        s_rockBatch.Vertex(tip.X, tip.Y, tip.Z);
    }

    public void SetRange(float first, float second)
    {
        FullAlphaDepth = first < second ? second : first;
        ZeroAlphaDepth = second < first ? second : first;
    }

    public void SetLighting(in Vector diffuse, in Vector ambient)
    {
        this.Diffuse = ColorMath.Modulate(ColorShift, diffuse);
        this.Ambient = ambient;
        ColorMath.Saturate(ref this.Diffuse);
        ColorMath.Saturate(ref this.Ambient);
    }

    public void SetIntensity(float intensity)
    {
        Density = (1.0f - intensity) * 0.25f + intensity;
        float scale = intensity * intensity;
        DistanceScale = (1.0f - scale) * 0.75f + scale;
        Build();
    }
}
