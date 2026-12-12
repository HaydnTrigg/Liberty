using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class RingClouds
{
    public void Unload()
    {
        if (Loaded)
        {
            ReleasePuffs();
            PuffCount = 0;
            Loaded = false;
        }
    }

    public CloudPuff?[]? Puffs;
    public int PuffCount;
    public float Density;
    public int BuiltPuffCount;
    public int TargetShownCount;
    public int ShownCount;
    public Shape?[] PuffShapes = new Shape?[8];
    public float[] ShapeWeights = new float[8];
    public int ShapeCount;
    public Vector UpAxis;
    public Vector[] Colors = new Vector[2];
    public Vector LightningColor;
    public float LightningGap;
    public float LightningDuration;
    public float PuffRadius;
    public float RadiusScale;
    public float PuffDrift;
    public float PuffMaxAlpha;
    public float CenterDistance;
    public float EdgeDistance;
    public float MaxDistance;
    public Universe.ZoneImmersion? Owner;
    public float LightRange;
    public float LightningIntensity;
    public float FogFade;
    public float[] NearFadeDistances = new float[2];
    public bool Loaded;
    public Vector Center;
    public float Spread;
    public float FullAlphaFogAmount;
    public float AllPuffsFogAmount;
    public float SpawnAnywhereFogAmount;
    public bool DisableLightningFlash;

    public RingClouds()
    {
        Puffs = null;
        PuffCount = 0;
        Density = 1.0f;
        BuiltPuffCount = 0;
        RadiusScale = 1.0f;
        Center = new Vector(0.0f, 0.0f, 0.0f);
        Owner = null;
        Loaded = false;
    }

    protected virtual void Destruct()
    {
        Unload();
    }

    public void Delete() => Destruct();

    public void Load(IniFileReader ini, ShapeMap shapes)
    {
        Unload();
        DisableLightningFlash = false;
        UpAxis = new Vector(1.0f, 1.0f, 0.0f);
        UpAxis.Normalize();

        LightningIntensity = 1.0f;
        PuffRadius = 50.0f;
        PuffMaxAlpha = 0.75f;
        LightningDuration = 0.0f;
        PuffDrift = 0.0f;
        MaxDistance = 1500.0f;
        LightRange = 0.0f;
        ShapeCount = 0;
        for (int weightIndex = 0; weightIndex < ShapeWeights.Length; weightIndex++)
        {
            ShapeWeights[weightIndex] = 1.0f;
        }
        NearFadeDistances[0] = 50.0f;
        NearFadeDistances[1] = 100.0f;
        FullAlphaFogAmount = 0.1f;
        AllPuffsFogAmount = 0.3f;
        SpawnAnywhereFogAmount = 0.3f;

        int colorCount = 0;
        while (ini.ReadValue())
        {
            if (ini.IsValue("puff_count"))
            {
                PuffCount = DoubleToInt(ini.GetValueNumber(0));
            }
            else if (ini.IsValue("puff_radius"))
            {
                PuffRadius = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("puff_colora") || ini.IsValue("puff_colorb"))
            {
                if (colorCount < 2)
                {
                    Colors[colorCount] = ini.GetVector() / 255.0f;
                    if (colorCount == 0)
                    {
                        Colors[1] = Colors[0];
                    }
                    colorCount++;
                }
            }
            else if (ini.IsValue("puff_shape"))
            {
                if (ShapeCount < 8)
                {
                    Shape? shape = shapes.FindShape(ini.GetValueString());
                    if (shape == null)
                    {
                        GameLog.Error($"Texture Shape ({ini.GetValueString()}) not found for [Clouds] in file ({ini.GetName()})");
                    }
                    PuffShapes[ShapeCount] = shape;
                    ShapeCount++;
                }
            }
            else if (ini.IsValue("puff_weights"))
            {
                for (int shapeIndex = 0; shapeIndex < ShapeCount; shapeIndex++)
                {
                    ShapeWeights[shapeIndex] = (float)ini.GetValueNumber((uint)shapeIndex);
                }
            }
            else if (ini.IsValue("puff_opacity"))
            {
            }
            else if (ini.IsValue("puff_max_alpha"))
            {
                PuffMaxAlpha = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("puff_drift"))
            {
                PuffDrift = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("lightning_shape"))
            {
                for (int shapeIndex = 0; shapeIndex < 4; shapeIndex++)
                {
                    shapes.FindShape(ini.GetValueString((uint)shapeIndex));
                }
            }
            else if (ini.IsValue("lightning_color"))
            {
                LightningColor = ini.GetVector() / 255.0f;
            }
            else if (ini.IsValue("lightning_gap"))
            {
                LightningGap = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("lightning_duration"))
            {
                LightningDuration = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("llight_range"))
            {
                LightRange = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("lightning_intensity"))
            {
                LightningIntensity = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("max_distance"))
            {
                MaxDistance = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("near_fade_distance"))
            {
                NearFadeDistances[0] = (float)ini.GetValueNumber(0);
                NearFadeDistances[1] = (float)ini.GetValueNumber(1);
                if (NearFadeDistances[1] < NearFadeDistances[0])
                {
                    GameLog.Warning("near_fade_distances are flipped");
                    (NearFadeDistances[0], NearFadeDistances[1]) = (NearFadeDistances[1], NearFadeDistances[0]);
                }
            }
            else if (ini.IsValue("disable_lightning_flash"))
            {
                DisableLightningFlash = DoubleToInt(ini.GetValueNumber(0)) != 0;
            }
        }
        Loaded = true;

        float sum = 0.0f;
        for (int shapeIndex = 0; shapeIndex < ShapeCount; shapeIndex++)
        {
            sum += ShapeWeights[shapeIndex];
        }
        for (int shapeIndex = 0; shapeIndex < ShapeCount; shapeIndex++)
        {
            ShapeWeights[shapeIndex] *= 1.0f / sum;
        }
        BuiltPuffCount = PuffCount;
        TargetShownCount = PuffCount;
        Spread = MaxDistance * 0.5f + PuffRadius;
        Build();

        if (NearFadeDistances[0] > 0.0f)
        {
            double tangent = global::System.Math.Tan(AsteroidBillboards.ViewAngle);
            float farthest = (float)(Spread * 0.8f / tangent - NearFadeDistances[0]);
            float reach = (float)(tangent * NearFadeDistances[0] + PuffRadius * 1.2f) * 1.25f;
            float distance;
            if (reach > Spread)
            {
                distance = farthest;
            }
            else
            {
                distance = global::System.MathF.Sqrt(Spread * Spread - reach * reach);
            }
            distance = farthest < distance ? farthest : distance;
            float edge = distance + NearFadeDistances[0] - Spread;
            EdgeDistance = edge < 0.0f ? 0.0f : edge;
        }
        else
        {
            EdgeDistance = 0.0f;
        }
    }

    public void Build()
    {
        if (!Loaded)
        {
            return;
        }
        if (Puffs != null)
        {
            ReleasePuffs();
        }
        BuiltPuffCount = FloatToInt(PuffCount * Density + 0.5f);
        Puffs = new CloudPuff?[BuiltPuffCount];
        for (int puffIndex = 0; puffIndex < BuiltPuffCount; puffIndex++)
        {
            CloudPuff puff = new CloudPuff();
            Puffs[puffIndex] = puff;
            puff.Init(RandomPoints.InsideSphere(Spread), PuffRadius * RadiusScale, Colors[0], Colors[1], ShapeWeights, ShapeCount);
            puff.Drift = RandomPoints.InsideSphere(PuffDrift);
            if (LightningDuration > 0.0f)
            {
                puff.FlashTime = (float)((-0.8f - SpaceRandom.NextFraction() * 0.7f) * LightningGap);
            }
            else
            {
                puff.FlashTime = -1.0f;
            }
            puff.Placed = true;
        }
    }

    public void ReleasePuffs()
    {
        for (int puffIndex = 0; puffIndex < BuiltPuffCount; puffIndex++)
        {
            Puffs![puffIndex] = null;
        }
        Puffs = null;
    }

    public void Update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float deltaTime, float fogAmount, Exclusion.NebulaExclusionZoneManager? exclusions)
    {
        if (!Loaded)
        {
            return;
        }

        int wanted = FloatToInt(fogAmount / AllPuffsFogAmount * BuiltPuffCount);
        TargetShownCount = BuiltPuffCount < wanted ? BuiltPuffCount : wanted < 0 ? 0 : wanted;

        if (fogAmount > FullAlphaFogAmount)
        {
            FogFade = 1.0f;
        }
        else if (fogAmount <= 0.0f)
        {
            FogFade = 0.0f;
        }
        else
        {
            FogFade = fogAmount / FullAlphaFogAmount;
        }

        CenterDistance = EdgeDistance + Spread;
        float keepDistanceSquared = Spread * Spread * 1.02f;
        Transform view = new Transform(camera!.Orientation, camera.Position);
        Center = view.RotateTranslate(new Vector(0.0f, 0.0f, -CenterDistance));

        int shownCount = 0;
        for (int puffIndex = 0; puffIndex < BuiltPuffCount; puffIndex++)
        {
            CloudPuff puff = Puffs![puffIndex]!;
            if (FogFade <= 0.0f)
            {
                puff.Placed = false;
                puff.Hidden = true;
            }
            if (puff.Placed)
            {
                if ((Center - puff.Position).MagnitudeSquared() > keepDistanceSquared)
                {
                    puff.Placed = false;
                    puff.Hidden = true;
                }
                else
                {
                    shownCount++;
                }
            }
        }

        int swaps;
        do
        {
            swaps = 0;
            for (int puffIndex = 1; puffIndex < BuiltPuffCount; puffIndex++)
            {
                if (Puffs![puffIndex - 1]!.Depth < Puffs[puffIndex]!.Depth)
                {
                    (Puffs[puffIndex - 1], Puffs[puffIndex]) = (Puffs[puffIndex], Puffs[puffIndex - 1]);
                    swaps++;
                }
            }
        }
        while (swaps > 0);

        float nearestFlashDistanceSquared = LightRange * LightRange;
        for (int puffIndex = 0; puffIndex < BuiltPuffCount; puffIndex++)
        {
            CloudPuff puff = Puffs![puffIndex]!;
            if (!puff.Placed && shownCount < TargetShownCount)
            {
                puff.Position = Spread * RandomPoints.OnUnitSphere() + Center;
                puff.Drift = RandomPoints.InsideSphere(PuffDrift);
                if (fogAmount >= SpawnAnywhereFogAmount || (Owner != null && Owner.GetImmersion(puff.Position) > 0.0))
                {
                    shownCount++;
                    puff.Placed = true;
                    puff.Hidden = false;
                    if (exclusions != null)
                    {
                        Exclusion.NebulaExclusionZone? zone = null;
                        float immersion = -1.0f;
                        if (exclusions.IsInExclusionZone(puff.Position, ref zone, ref immersion, true) && immersion > 0.9f)
                        {
                            puff.Hidden = true;
                        }
                    }
                }
            }

            if (!puff.Placed || puff.Hidden)
            {
                continue;
            }
            if (LightningDuration > 0.0f)
            {
                if (puff.FlashTime >= 0.0f)
                {
                    puff.FlashTime += deltaTime;
                    if (LightRange > 0.0f)
                    {
                        float distance = (puff.FlashPosition - camera.Position).MagnitudeSquared();
                        nearestFlashDistanceSquared = distance < nearestFlashDistanceSquared ? distance : nearestFlashDistanceSquared;
                    }
                    if (puff.FlashTime > LightningDuration)
                    {
                        puff.FlashTime = SpaceRandom.Range(-0.8f, -1.5f) * LightningGap;
                    }
                }
                else if ((puff.FlashTime += deltaTime) >= 0.0f)
                {
                    puff.FlashPosition = puff.Position;
                    Matrix3 look = OrientationMatrices.Look(puff.FlashPosition - camera.Position);
                    float angle = (float)(SpaceRandom.NextFraction() * (2.0f * MathConstants.Pi));
                    puff.FlashUp = look * new Vector(global::System.MathF.Cos(angle), global::System.MathF.Sin(angle), 0.0f);
                    puff.FlashUp.Resize(5.0f);
                    SpaceRandom.NextFraction();
                }
                if (puff.FlashTime >= 0.0f)
                {
                    double scale = SpaceRandom.NextFraction();
                    puff.FlashBrightness = (float)(SpaceRandom.NextFraction() * scale);
                }
            }
            puff.Position = puff.Position + deltaTime * puff.Drift;
        }
        ShownCount = shownCount;
    }

    public void PlacePuffs(Exclusion.NebulaExclusionZoneManager? exclusions)
    {
        for (int puffIndex = 0; puffIndex < BuiltPuffCount; puffIndex++)
        {
            CloudPuff puff = Puffs![puffIndex]!;
            if (puffIndex >= TargetShownCount)
            {
                puff.Placed = false;
                puff.Hidden = true;
                continue;
            }
            puff.Position = Center + RandomPoints.InsideSphere(Spread);
            puff.Drift = RandomPoints.InsideSphere(PuffDrift);
            if (Owner != null && Owner.GetImmersion(puff.Position) > 0.0)
            {
                puff.Placed = true;
                puff.Hidden = false;
                if (exclusions != null)
                {
                    Exclusion.NebulaExclusionZone? zone = null;
                    float immersion = -1.0f;
                    if (exclusions.IsInExclusionZone(puff.Position, ref zone, ref immersion, true) && immersion > 0.9f)
                    {
                        puff.Hidden = true;
                    }
                }
            }
            else
            {
                puff.Placed = false;
                puff.Hidden = true;
            }
        }
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, Exclusion.NebulaExclusionZoneManager? exclusions)
    {
        if (((EngineCamera)camera!).Cut)
        {
            PlacePuffs(exclusions);
        }
        if (!Loaded || ShownCount == 0 || PuffShapes[0] == null)
        {
            return;
        }

        Transform view = new Transform(camera.Orientation, camera.Position);
        Vector forward = view.Rotate(new Vector(0.0f, 0.0f, 1.0f));
        Vector side = Vector.Cross(UpAxis, forward);
        UpAxis = Vector.Cross(forward, side);
        float inverseLength = (float)(1.0f / global::System.Math.Sqrt(UpAxis.X * UpAxis.X + UpAxis.Y * UpAxis.Y + UpAxis.Z * UpAxis.Z));
        UpAxis.X *= inverseLength;
        UpAxis.Y *= inverseLength;
        UpAxis.Z *= inverseLength;

        float fadeStart = CenterDistance * 0.8f;
        int vertexCount = BuiltPuffCount * 6;
        int writtenVertexCount = 0;
        VertexStream positions = new VertexStream();
        VertexStream colors = new VertexStream();
        VertexStream uvs = new VertexStream();
        global::Liberty.Graphics.VertexAcquire acquired = default;
        bool locked = false;

        bool alphaTexture = LibraryTexture.QueryAlpha(PuffShapes[0]);

        global::Liberty.Graphics.RenderPipeline? pipeline = RenderHost.Pipeline;
        RenderStateLists.Apply(pipeline, RenderStateLists.VertexColor);
        uint lighting;
        pipeline!.GetRenderState(global::Liberty.Graphics.RenderState.Lighting, out lighting);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 0u);
        uint cullMode;
        pipeline.GetRenderState(global::Liberty.Graphics.RenderState.CullMode, out cullMode);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 1u);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 1u);
        OpenGl.WorldTransform(null, Transform.Identity);
        if (alphaTexture)
        {
            pipeline.SetRenderState(global::Liberty.Graphics.RenderState.SourceBlend, global::Liberty.Graphics.D3D8Values.BlendSourceAlpha);
            pipeline.SetRenderState(global::Liberty.Graphics.RenderState.DestinationBlend, global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha);
        }
        else
        {
            pipeline.SetRenderState(global::Liberty.Graphics.RenderState.SourceBlend, global::Liberty.Graphics.D3D8Values.BlendOne);
            pipeline.SetRenderState(global::Liberty.Graphics.RenderState.DestinationBlend, global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor);
        }
        pipeline.SetTexture(0, PuffShapes[0]!.GetPipelineHandle(0));
        RenderStateLists.ApplyToStage(pipeline, 0, RenderStateLists.ModulateStage);
        RenderStateLists.ApplyToStage(pipeline, 1, RenderStateLists.DisabledStage);
        uint alphaReference = 0;
        pipeline.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaReference);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 5);

        Vector upward = Matrix3.TransposeMultiply(view.Orientation, UpAxis);
        upward.Z = 0.0f;
        inverseLength = (float)(1.0f / global::System.Math.Sqrt(upward.X * upward.X + upward.Y * upward.Y + upward.Z * upward.Z));
        upward.X *= inverseLength;
        upward.Y *= inverseLength;
        upward.Z *= inverseLength;
        Vector right = Vector.Cross(upward, new Vector(0.0f, 0.0f, 1.0f));
        inverseLength = (float)(1.0f / global::System.Math.Sqrt(right.X * right.X + right.Y * right.Y + right.Z * right.Z));
        right.X *= inverseLength;
        right.Y *= inverseLength;
        right.Z *= inverseLength;

        global::System.Span<Vector> corners = stackalloc Vector[6];
        global::System.Span<float> textureCoordinates = stackalloc float[6 * 2];

        float outerSquared = Spread * Spread;
        float innerRadius = Spread * 0.7f;
        float innerSquared = innerRadius * innerRadius;
        float fadeScale = 1.0f / (outerSquared - innerSquared);
        float nearScale = 1.0f / (NearFadeDistances[1] - NearFadeDistances[0]);
        for (int puffIndex = 0; puffIndex < BuiltPuffCount; puffIndex++)
        {
            float alpha = PuffMaxAlpha * FogFade;
            CloudPuff puff = Puffs![puffIndex]!;
            if (!puff.Placed || puff.Hidden)
            {
                continue;
            }

            Vector position = view.InverseRotateTranslate(puff.Position);
            puff.Depth = -position.Z;
            if (puff.Depth <= NearFadeDistances[0])
            {
                continue;
            }
            if (puff.Depth > fadeStart)
            {
                float distance = (new Vector(0.0f, 0.0f, -CenterDistance) - position).MagnitudeSquared();
                if (distance > outerSquared)
                {
                    continue;
                }
                if (distance > innerSquared)
                {
                    alpha = (outerSquared - distance) * alpha * fadeScale;
                }
            }
            if (alpha < 0.02)
            {
                continue;
            }

            float fade = alpha;
            if (puff.Depth < NearFadeDistances[1])
            {
                fade = (puff.Depth - NearFadeDistances[0]) * alpha * nearScale;
            }
            if (fade < 0.02)
            {
                continue;
            }

            Vector color = puff.Color;
            if (!DisableLightningFlash && LightningIntensity > 0.0f && puff.FlashTime >= 0.0f)
            {
                color = color + LightningColor * puff.FlashBrightness * LightningIntensity;
                ColorMath.Saturate(ref color);
            }
            uint diffuse;
            if (alphaTexture)
            {
                diffuse = VertexBatch.PackArgb(color.X, color.Y, color.Z, fade);
            }
            else
            {
                diffuse = VertexBatch.PackArgb(color.X * fade, color.Y * fade, color.Z * fade, 1.0f);
            }

            if (!locked)
            {
                if (RenderHost.Pipeline.AcquireVertexBuffer(global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse | global::Liberty.Graphics.VertexFormat.Texture1,
                    (uint)vertexCount, out acquired) != global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    break;
                }
                locked = true;
                VertexStream.SetStreams(positions, colors, uvs, acquired, acquired.VertexFormat);
            }

            Shape? shape = PuffShapes[puff.Shape];
            if (shape == null)
            {
                continue;
            }

            Vector upExtent = upward * puff.Size;
            Vector rightExtent = right * puff.Size;
            corners[0] = position - rightExtent - upExtent;
            corners[1] = position + rightExtent - upExtent;
            corners[2] = position + rightExtent + upExtent;
            corners[3] = position + rightExtent + upExtent;
            corners[4] = position - rightExtent + upExtent;
            corners[5] = position - rightExtent - upExtent;
            textureCoordinates[0 * 2 + 0] = shape.U0;
            textureCoordinates[0 * 2 + 1] = shape.V0;
            textureCoordinates[1 * 2 + 0] = shape.U1;
            textureCoordinates[1 * 2 + 1] = shape.V0;
            textureCoordinates[2 * 2 + 0] = shape.U1;
            textureCoordinates[2 * 2 + 1] = shape.V1;
            textureCoordinates[3 * 2 + 0] = shape.U1;
            textureCoordinates[3 * 2 + 1] = shape.V1;
            textureCoordinates[4 * 2 + 0] = shape.U0;
            textureCoordinates[4 * 2 + 1] = shape.V1;
            textureCoordinates[5 * 2 + 0] = shape.U0;
            textureCoordinates[5 * 2 + 1] = shape.V0;
            for (int cornerIndex = 0; cornerIndex < 6; cornerIndex++)
            {
                uvs.AsFloats()[0] = textureCoordinates[cornerIndex * 2 + 0];
                uvs.AsFloats()[1] = textureCoordinates[cornerIndex * 2 + 1];
                uvs.Next();
                positions.AsVector() = corners[cornerIndex];
                positions.Next();
                colors.AsColor() = diffuse;
                colors.Next();
            }
            writtenVertexCount += 6;
        }

        if (locked)
        {
            RenderHost.Pipeline.ReleaseVertexBuffer(acquired.VertexBuffer);
            pipeline.DrawVertexBuffer(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, acquired.VertexBuffer, acquired.Offset, (uint)writtenVertexCount);
        }
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaFunction, global::Liberty.Graphics.D3D8Values.CompareGreater);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaReference);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, lighting);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, cullMode);
        RenderStateLists.Apply(pipeline, RenderStateLists.NoVertexColor);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 0u);
    }

    public void SetIntensity(float intensity)
    {
        ReleasePuffs();
        ApplyIntensity(intensity);
        Build();
    }

    public void ApplyIntensity(float intensity)
    {
        float rest = 1.0f - intensity;
        Density = rest * 0.5f + intensity;
        float scale = 1.0f - rest * rest;
        RadiusScale = (1.0f - scale) * 0.707f + scale;
    }
}
