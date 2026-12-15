using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Platform;
using static System.FormattableString;

namespace Liberty.Client.Flight;

public static class Nebulae
{
    public class Nebula : INebula
    {
        public float GetSunBurnthroughIntensity()
        {
            return SunBurnthroughIntensity;
        }

        public float GetSunBurnthroughScaler()
        {
            return SunBurnthroughScaler;
        }

        public ShapeMap Shapes = new();
        public float FrameTime;
        public Universe.Zone? Zone;
        internal ZoneShell _zoneShell = new();
        public Exclusion.NebulaExclusionZoneManager? Exclusions;
        internal Dictionary<uint, ShellModel> _shellModels = [];
        public float Age;
        public float SortTimer;
        public float TurnTimer;
        public Shape? FillShape;
        public Shape?[] PuffShapes = new Shape?[Shape.MaxPuffShapes];
        public float[] PuffShapeWeights = new float[Shape.MaxPuffShapes];
        public int ShapeCount;
        public float BitRadius;
        public Vector ExteriorColor;
        public float Opacity;
        public float DetailOpacity;
        public int PlaneSlices;
        public int MinBits;
        public int MaxBits;
        public float MinRadiusScale;
        public float MaxRadiusScale;
        public float EquatorBias;
        public float MoveBitPercent;
        public bool EdgeFade;
        public int PuffCount;
        internal Puff[] _puffs = [];
        public EffectInstance Effect = new();
        public List<RingClouds> Clouds = [];
        public NebulaLightning Lightning = new();
        public float FogFlashGap;
        public float FogFlashDuration;
        public float FogFlashTimer;
        public Vector FogFlashTint;
        public float FogFlashIntensity;
        public bool FogFlashing;
        public GameLight? LightningLight;
        public float LightGap;
        public float LightDuration;
        public float LightTimer;
        public Vector LightColor;
        public float LightIntensity;
        public float LightFlashBonus;
        public float FogAmount;
        public float FogDistance;
        public float FogNear;
        public Vector FogColor;
        public float FogStart;
        public float FadeDistance;
        public bool FogDrawnFull;
        public float MinFarClip;
        public bool Loaded;
        public float SunBurnthroughIntensity;
        public float SunBurnthroughScaler;
        public bool HasAmbient;
        public global::Liberty.Client.Common.Rgb Ambient;

        internal const float LowDetailRadius = 0.707f;
        internal const float LowDetailBits = 0.35f;
        internal const float LowDetailAlpha = 0.5f;

        internal static void ClipColor(ref Vector color)
        {
            color.X = color.X < 1.0f ? color.X : 1.0f;
            color.Y = color.Y < 1.0f ? color.Y : 1.0f;
            color.Z = color.Z < 1.0f ? color.Z : 1.0f;
        }

        internal static void LightOff(GameLight light)
        {
            if (light.Enabled)
            {
                light.Disable();
            }
        }

        internal static void GlBlendedNoDepth()
        {
            OpenGl.Disable(GlCapability.CullFace);
            OpenGl.DepthMask(false);
            OpenGl.Disable(GlCapability.DepthTest);
            OpenGl.Enable(GlCapability.Blend);
        }

        internal static void GlRestoreDepth()
        {
            OpenGl.Enable(GlCapability.DepthTest);
            OpenGl.DepthMask(true);
            OpenGl.Disable(GlCapability.Blend);
            OpenGl.Enable(GlCapability.CullFace);
        }

        public Nebula()
        {
            ShapeCount = 0;
            PuffCount = 0;
            _puffs = [];
            Zone = null;
            Loaded = false;
            HasAmbient = false;
            MinBits = 4;
            MaxBits = 8;
            EquatorBias = 0.0f;
            MinRadiusScale = 1.0f;
            MaxRadiusScale = 1.0f;
            MoveBitPercent = 0.75f;
            EdgeFade = true;
            FogAmount = 0.0f;
            FogDrawnFull = false;
            SunBurnthroughIntensity = 0.5f;
            SunBurnthroughScaler = 1.75f;
            MinFarClip = 5000.0f;
            FillShape = null;
            Exclusions = null;
            Age = 0.1f;
            TurnTimer = 0.2f;
            SortTimer = 10.0f;
            FogFlashGap = 10.0f;
            FogFlashTimer = -1.0f;
            FogFlashDuration = 0.5f;
            FogFlashTint = new Vector(0.25f, 0.25f, 0.25f);
            FogFlashIntensity = 1.0f;
            FogFlashing = false;
            LightningLight = null;
            LightTimer = -1.0f;
            LightGap = 3.0f;
            LightDuration = 0.5f;
            LightColor = new Vector(1.0f, 1.0f, 1.0f);
            LightIntensity = 0.25f;
            FrameTime = 0.0f;
            LightFlashBonus = 0.75f;
        }

        public void Delete()
        {
            Unload();
            Lightning.Delete();
            Effect.Delete();
            Shapes.Clear();
        }

        public void Load(string file, string zoneName)
        {
            if (Loaded)
            {
                Unload();
            }
            Zone = Universe.GetZone(zoneName);
            if (Zone == null)
            {
                GameLog.Error($"Nebula linked to missing Zone ({zoneName})");
                return;
            }
            Zone.GetShape();

            DetailOpacity = 0.75f;
            Opacity = 0.75f;
            ShapeCount = 0;
            for (int weightIndex = 0; weightIndex < PuffShapeWeights.Length; weightIndex++)
            {
                PuffShapeWeights[weightIndex] = 1.0f;
            }
            FogDistance = 10000.0f;
            FogNear = 0.0f;
            _zoneShell.Clear();
            FogFlashTimer = -1.0f;
            PlaneSlices = 1;

            IniFileReader ini = new();
            string path = "";
            GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);
            if (ini.Open(path))
            {
                while (ini.ReadHeader())
                {
                    if (ini.IsHeader("Exterior"))
                    {
                        while (ini.ReadValue())
                        {
                            if (ini.IsValue("bit_radius"))
                            {
                                BitRadius = ini.GetValueFloat(0);
                            }
                            else if (ini.IsValue("color"))
                            {
                                ExteriorColor = ini.GetVector() / 255.0f;
                            }
                            else if (ini.IsValue("shape"))
                            {
                                if (ShapeCount < Shape.MaxPuffShapes)
                                {
                                    PuffShapes[ShapeCount] = Shapes.FindShape(ini.GetValueString());
                                    ShapeCount++;
                                }
                            }
                            else if (ini.IsValue("shape_weights"))
                            {
                                for (int shapeIndex = 0; shapeIndex < ShapeCount; shapeIndex++)
                                {
                                    PuffShapeWeights[shapeIndex] = ini.GetValueFloat((uint)shapeIndex);
                                }
                            }
                            else if (ini.IsValue("fill_shape"))
                            {
                                FillShape = Shapes.FindShape(ini.GetValueString());
                            }
                            else if (ini.IsValue("plane_slices"))
                            {
                                PlaneSlices = FloatToInt(ini.GetValueFloat(0));
                            }
                            else if (ini.IsValue("min_bits"))
                            {
                                MinBits = FloatToInt(ini.GetValueFloat(0));
                            }
                            else if (ini.IsValue("max_bits"))
                            {
                                MaxBits = FloatToInt(ini.GetValueFloat(0));
                            }
                            else if (ini.IsValue("bit_radius_random_variation"))
                            {
                                float variation = ini.GetValueFloat(0);
                                if (variation > 0.9999f)
                                {
                                    variation = 0.9999f;
                                }
                                if (variation < 0.0f)
                                {
                                    variation = 0.0f;
                                }
                                MinRadiusScale = 1.0f - variation;
                                MaxRadiusScale = variation + 1.0f;
                            }
                            else if (ini.IsValue("equator_bias"))
                            {
                                EquatorBias = 1.0f - ini.GetValueFloat(0);
                            }
                            else if (ini.IsValue("move_bit_percent"))
                            {
                                MoveBitPercent = ini.GetValueFloat(0);
                            }
                            else if (ini.IsValue("opacity"))
                            {
                                DetailOpacity = Opacity = ini.GetValueFloat(0);
                            }
                        }
                    }
                    else if (ini.IsHeader("Clouds"))
                    {
                        RingClouds cloud = new RingClouds();
                        cloud.ApplyIntensity(s_detail);
                        cloud.Load(ini, Shapes);
                        cloud.Owner = Zone;
                        Clouds.Add(cloud);
                    }
                    else if (ini.IsHeader("ObjectFog"))
                    {
                    }
                    else if (ini.IsHeader("Fog"))
                    {
                        while (ini.ReadValue())
                        {
                            if (ini.IsValue("distance"))
                            {
                                FogDistance = ini.GetValueFloat(0);
                            }
                            else if (ini.IsValue("near"))
                            {
                                FogNear = ini.GetValueFloat(0);
                            }
                            else if (ini.IsValue("color"))
                            {
                                FogColor = ini.GetVector() / 255.0f;
                                ClipColor(ref FogColor);
                            }
                        }
                    }
                    else if (ini.IsHeader("TexturePanels"))
                    {
                        while (ini.ReadValue())
                        {
                            if (ini.IsValue("file"))
                            {
                                Shapes.Load(GamePaths.GetFullFileName(ini.GetValueString()), null);
                            }
                        }
                    }
                    else if (ini.IsHeader("Lightning"))
                    {
                        Lightning.Load(ini);
                    }
                    else if (ini.IsHeader("BackgroundLightning"))
                    {
                        while (ini.ReadValue())
                        {
                            if (ini.IsValue("gap"))
                            {
                                FogFlashGap = ini.GetValueFloat(0);
                                FogFlashTimer = -FogFlashGap;
                            }
                            else if (ini.IsValue("duration"))
                            {
                                FogFlashDuration = ini.GetValueFloat(0);
                            }
                            else if (ini.IsValue("color"))
                            {
                                FogFlashTint = ini.GetVector() / 255.0f;
                            }
                            else if (ini.IsValue("intensity"))
                            {
                                FogFlashIntensity = ini.GetValueFloat(0);
                            }
                        }
                    }
                    else if (ini.IsHeader("DynamicLightning"))
                    {
                        while (ini.ReadValue())
                        {
                            if (ini.IsValue("gap"))
                            {
                                LightGap = ini.GetValueFloat(0);
                            }
                            else if (ini.IsValue("duration"))
                            {
                                LightDuration = ini.GetValueFloat(0);
                            }
                            else if (ini.IsValue("color"))
                            {
                                LightColor = ini.GetVector() / 255.0f;
                            }
                            else if (ini.IsValue("ambient_intensity"))
                            {
                                LightIntensity = ini.GetValueFloat(0);
                            }
                            else if (ini.IsValue("intensity_increase"))
                            {
                                LightFlashBonus = ini.GetValueFloat(0);
                            }
                        }
                    }
                    else if (ini.IsHeader("NebulaLight"))
                    {
                        while (ini.ReadValue())
                        {
                            if (ini.IsValue("ambient"))
                            {
                                HasAmbient = true;
                                Ambient.R = (byte)FloatToInt(ini.GetValueFloat(0));
                                Ambient.G = (byte)FloatToInt(ini.GetValueFloat(1));
                                Ambient.B = (byte)FloatToInt(ini.GetValueFloat(2));
                            }
                            else if (ini.IsValue("sun_burnthrough_intensity"))
                            {
                                SunBurnthroughIntensity = ini.GetValueFloat(0);
                            }
                            else if (ini.IsValue("sun_burnthrough_scaler"))
                            {
                                SunBurnthroughScaler = ini.GetValueFloat(0);
                            }
                        }
                    }
                    else if (ini.IsHeader("Exclusion Zones"))
                    {
                        if (Exclusions == null)
                        {
                            Exclusions = new Exclusion.NebulaExclusionZoneManager();
                        }

                        ShellModel? model = null;
                        int exclusionCount = 0;
                        while (ini.ReadValue())
                        {
                            if (ini.IsValue("exclusion"))
                            {
                                string? name = ini.GetValueString();
                                Universe.Zone? excluded = Universe.GetZone(name);
                                if (excluded == null)
                                {
                                    GameLog.Error($"AsteroidField linked to missing Exclusion Zone ({name})");
                                }
                                else
                                {
                                    Exclusions.PushBack(excluded, Zone);
                                    exclusionCount++;
                                }
                            }
                            else if (ini.IsValue("fog_far"))
                            {
                                if (exclusionCount != 0)
                                {
                                    Exclusions.Back().FogFar = ini.GetValueFloat(0);
                                }
                            }
                            else if (ini.IsValue("zone_shell"))
                            {
                                model = null;
                                if (exclusionCount != 0)
                                {
                                    Exclusion.NebulaExclusionZone last = Exclusions.Back();
                                    string? shell = ini.GetValueString();
                                    last.SetZoneShellName(shell);
                                    if (_shellModels.TryGetValue(NicknameId.Create(shell), out ShellModel? found))
                                    {
                                        model = found;
                                    }
                                    else
                                    {
                                        model = new ShellModel();
                                        if (!model.Handle.LoadModel(shell, null))
                                        {
                                            model.Delete();
                                            model = null;
                                        }
                                        else
                                        {
                                            EngineHost.Engine.SetUserObject(model.Handle.Instance, model);
                                            model.Color = new Vector(1.0f, 1.0f, 1.0f);
                                            _shellModels.TryAdd(last.GetZoneShellName().Id, model);
                                        }
                                    }
                                }
                            }
                            else if (ini.IsValue("shell_scalar"))
                            {
                                if (exclusionCount != 0 && model != null)
                                {
                                    float scale = ini.GetValueFloat(0);
                                    model.Scale = scale < 1.0f ? 1.0f : scale;
                                }
                            }
                            else if (ini.IsValue("max_alpha"))
                            {
                                if (exclusionCount != 0 && model != null)
                                {
                                    float maxAlpha = ini.GetValueFloat(0);
                                    model.BaseAlpha = maxAlpha > 1.0f ? 1.0f : maxAlpha;
                                }
                            }
                            else if (ini.IsValue("exclusion_tint"))
                            {
                                if (exclusionCount != 0 && model != null)
                                {
                                    Vector tint = ini.GetVector() / 255.0f;
                                    ClipColor(ref tint);
                                    model.BaseColor = tint;
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                GameLog.Error($"unable to open nebula file {path}");
            }

            MakePuffs();
            if (LightDuration > 0.0f)
            {
                LightningLight = new GameLight();
                LightningLight.SetType(LightType.Directional, false);
                LightningLight.SetPosition(new Vector(0.0f, 0.0f, 0.0f));
                global::Liberty.Client.Common.Rgb white = new global::Liberty.Client.Common.Rgb { R = 255, G = 255, B = 255 };
                LightningLight.SetColor(white);
                const float Range = 500000.0f;
                LightningLight.SetRange(Range);
                if (!LightningLight.Enable())
                {
                    LightningLight.Release();
                    LightningLight = null;
                    GameLog.Warning(Invariant($"Could not create nebula light of range {(double)Range:G6}"));
                }
                else
                {
                    LightOff(LightningLight);
                }
            }
            Loaded = true;
        }

        public void MakePuffs()
        {
            _puffs = [];
            PuffCount = 0;
            if (s_detail < 0.05f || Zone == null || ShapeCount <= 0)
            {
                return;
            }

            Vector center = Zone.GetPosition();
            float inverse = 1.0f - s_detail;
            float lod = 1.0f - inverse * inverse;
            float radius = ((1.0f - lod) * LowDetailRadius + lod) * BitRadius;
            float bitScale = (1.0f - s_detail) * LowDetailBits + s_detail;
            DetailOpacity = ((1.0f - lod) * LowDetailAlpha + lod) * Opacity;
            int maxRingPuffs = FloatToInt(MaxBits * bitScale + 0.5f);
            int minRingPuffs = FloatToInt(MinBits * bitScale + 0.5f);
            if (PlaneSlices <= 0)
            {
                return;
            }

            float total = 0.0f;
            for (int shapeIndex = 0; shapeIndex < ShapeCount; shapeIndex++)
            {
                total += PuffShapeWeights[shapeIndex];
            }
            for (int shapeIndex = 0; shapeIndex < ShapeCount && total > 0.0f; shapeIndex++)
            {
                PuffShapeWeights[shapeIndex] *= 1.0f / total;
            }

            float middle = (PlaneSlices - 1) * 0.5f;
            int RingSize(int slice)
            {
                float sliceNumber = (float)slice;
                float towardMiddle = sliceNumber > middle ? 1.0f - (sliceNumber - middle) / middle : sliceNumber / middle;
                return DoubleToInt(global::System.Math.Floor((1.0 - towardMiddle) * minRingPuffs + maxRingPuffs * towardMiddle + 0.5));
            }

            int ringPuffTotal = 0;
            if (PlaneSlices == 1)
            {
                ringPuffTotal = maxRingPuffs;
            }
            else
            {
                for (int slice = 0; slice < PlaneSlices; slice++)
                {
                    ringPuffTotal += RingSize(slice);
                }
            }

            PuffCount = ringPuffTotal + 2;
            _puffs = Arrays.New<Puff>(PuffCount);
            for (int puffIndex = 0; puffIndex < PuffCount; puffIndex++)
            {
                Puff puff = _puffs[puffIndex];
                puff.Radius = SpaceRandom.Range(MinRadiusScale, MaxRadiusScale) * radius;
                float roll = (float)(SpaceRandom.NextFraction() * (2.0 * MathConstants.Pi));
                puff.UpDirection = new Vector((float)global::System.Math.Sin(roll), (float)global::System.Math.Cos(roll), 0.0f);
                float pick = (float)SpaceRandom.NextFraction();
                puff.Shape = PuffShapes[ShapeCount - 1];
                float sum = 0.0f;
                for (int shapeIndex = 0; shapeIndex < ShapeCount; shapeIndex++)
                {
                    sum += PuffShapeWeights[shapeIndex];
                    if (pick < sum)
                    {
                        puff.Shape = PuffShapes[shapeIndex];
                        break;
                    }
                }
            }

            int nextPuff = 0;
            float offset = 0.0f;
            for (int slice = 0; slice < PlaneSlices; slice++)
            {
                int ringPuffCount;
                if (PlaneSlices == 1)
                {
                    ringPuffCount = maxRingPuffs;
                }
                else
                {
                    ringPuffCount = RingSize(slice);
                    if (slice > middle)
                    {
                        offset = MathConstants.Pi / ringPuffCount;
                    }
                }
                double latitude = global::System.Math.Acos(((slice + 1.0f) / (PlaneSlices + 1.0f) * 2.0f - 1.0f) * EquatorBias);
                for (int ringPuffIndex = 0; ringPuffIndex < ringPuffCount; ringPuffIndex++, nextPuff++)
                {
                    Puff puff = _puffs[nextPuff];
                    double angle = ((2.0 * MathConstants.Pi * ringPuffIndex) / ringPuffCount) + offset;
                    puff.Position.X = (float)(global::System.Math.Cos(angle) * global::System.Math.Sin(latitude));
                    puff.Position.Y = (float)global::System.Math.Cos(latitude);
                    puff.Position.Z = (float)(global::System.Math.Sin(angle) * global::System.Math.Sin(latitude));
                    puff.Position = Zone.GetEdgePoint(center + puff.Position) - center;
                    puff.Position.Resize(puff.Position.Magnitude() - MoveBitPercent * BitRadius);
                }
            }

            _puffs[nextPuff].Position = Zone.GetEdgePoint(center + new Vector(0.0f, 1.0f, 0.0f)) - center;
            _puffs[nextPuff].Position.Resize(_puffs[nextPuff].Position.Magnitude() - MoveBitPercent * BitRadius);
            nextPuff++;
            _puffs[nextPuff].Position = Zone.GetEdgePoint(center + new Vector(0.0f, -1.0f, 0.0f)) - center;
            _puffs[nextPuff].Position.Resize(_puffs[nextPuff].Position.Magnitude() - MoveBitPercent * BitRadius);
        }

        public void Unload()
        {
            if (!Loaded)
            {
                return;
            }

            ShapeCount = 0;
            _puffs = [];
            PuffCount = 0;

            foreach (RingClouds? cloud in Clouds)
            {
                cloud?.Delete();
            }
            Clouds.Clear();

            Exclusions?.Delete();
            Exclusions = null;

            foreach (ShellModel model in _shellModels.Values)
            {
                model.Delete();
            }
            _shellModels.Clear();

            Lightning.Stop();
            Effect.Stop();
            if (LightningLight != null)
            {
                LightOff(LightningLight);
                LightningLight.Release();
                LightningLight = null;
            }
            Shapes.Unload();
            Zone = null;
            Loaded = false;
        }

        public void Update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float seconds)
        {
            ArgumentNullException.ThrowIfNull(camera);
            this.FrameTime = seconds;

            Vector position = camera.Position;
            bool cut = ((EngineCamera)camera).Cut;
            if (FogAmount < 1.0f && (TurnTimer > 1.0f || cut))
            {
                TurnPuffs(position);
                TurnTimer = 0.0f;
            }
            if (FogAmount > 0.0f && (cut || (Age > 0.25f && TurnTimer != 0.0f)))
            {
                if (Exclusions != null)
                {
                    Exclusions.Sort(position);
                }
            }

            Vector offset = position - RequiredZone.GetPosition();
            float distance = offset.Magnitude();
            float depthRange = FogDistance + FogNear;
            offset *= 1.0f / distance;
            float outside = distance - RequiredZone.GetEdgeDistance(offset);
            if (outside > 0.0f)
            {
                FogAmount = 0.0f;
            }
            else if (-outside > depthRange)
            {
                FogAmount = 1.0f;
            }
            else
            {
                FogAmount = -outside / depthRange;
            }

            if (FogAmount > 0.0f)
            {
                FadeDistance = FogDistance + FogNear;
                FogStart = FogNear;
                if (_zoneShell.Zone != null)
                {
                    _zoneShell.Immersion = _zoneShell.Zone.Zone.GetImmersion(position);
                    if (_zoneShell.Immersion < 0.0001f)
                    {
                        _zoneShell.Clear();
                    }
                }
                if (_zoneShell.Zone == null && Exclusions != null)
                {
                    Exclusions.IsInExclusionZone(position, ref _zoneShell.Zone, ref _zoneShell.Immersion, true);
                    if (_zoneShell.Zone != null)
                    {
                        if (_shellModels.TryGetValue(_zoneShell.Zone.GetZoneShellName().Id, out ShellModel? found))
                        {
                            _zoneShell.HasModel = true;
                            _zoneShell._model = found;
                        }
                    }
                }
                if (_zoneShell.Zone != null && _zoneShell.Immersion > 0.0f)
                {
                    float fogFar = _zoneShell.Zone.FogFar;
                    if (fogFar > FogStart)
                    {
                        FadeDistance = (1.0f - _zoneShell.Immersion) * FadeDistance + fogFar * _zoneShell.Immersion;
                    }
                }
            }
            else
            {
                FogStart = outside + FogNear;
                FadeDistance = FogStart + FogDistance;
                if (LightningLight != null)
                {
                    LightOff(LightningLight);
                }
            }

            if (outside < 300.0f)
            {
                foreach (RingClouds cloud in Clouds)
                {
                    cloud.Update(camera, seconds, FogAmount, Exclusions);
                }
            }
            if (FogAmount >= 1.0f)
            {
                UpdateLightning(position);
            }
            TurnTimer += seconds;
            Age += seconds;
            SortTimer += seconds;
        }

        public void TurnPuffs(in Vector position)
        {
            Vector camera = position - RequiredZone.GetPosition();
            for (int puffIndex = 0; puffIndex < PuffCount; puffIndex++)
            {
                Puff puff = _puffs[puffIndex];
                Vector direction = camera - puff.Position;
                direction.Normalize();
                if (global::System.MathF.Abs(Vector.Dot(direction, puff.UpDirection)) > 0.25f)
                {
                    Vector side = Vector.Cross(direction, puff.UpDirection);
                    side.Normalize();
                    puff.UpDirection = Vector.Cross(side, direction);
                }
            }
        }

        public void DrawBillboards(in Vector position)
        {
            if (FillShape == null)
            {
                return;
            }
            Vector size = RequiredZone.GetSize();
            Vector center = RequiredZone.GetPosition();
            Matrix3 orientation = RequiredZone.GetOrientation();
            Vector axisI = orientation.GetI();
            Vector axisJ = orientation.GetJ();
            Vector axisK = orientation.GetK();
            Vector axis;
            Vector otherAxis;
            float radius;
            if (size.X > size.Z)
            {
                axis = axisI;
                radius = size.X;
                otherAxis = axisK;
            }
            else
            {
                axis = axisK;
                radius = size.Z;
                otherAxis = axisI;
            }
            Vector direction = center - position;
            float inverseLength = (float)(1.0f / global::System.Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y + direction.Z * direction.Z));
            direction.X *= inverseLength;
            direction.Y *= inverseLength;
            direction.Z *= inverseLength;

            float alpha = 1.0f - global::System.MathF.Abs(Vector.Dot(direction, axis));
            alpha = (alpha - 0.0001f) / 0.0049f;
            alpha = alpha > 1.0f ? 1.0f : alpha < 0.0f ? 0.0f : alpha;
            Vector side = Vector.Cross(direction, axis);
            inverseLength = (float)(1.0f / global::System.Math.Sqrt(side.X * side.X + side.Y * side.Y + side.Z * side.Z));
            side.X *= inverseLength;
            side.Y *= inverseLength;
            side.Z *= inverseLength;
            side.Resize(RequiredZone.GetEdgeDistance(side) * 1.15f);
            axis *= radius * 1.15f;

            float heightAlpha = 1.0f - global::System.MathF.Abs(Vector.Dot(axisJ, direction));
            heightAlpha = (heightAlpha - 0.2f) * 5.0f;
            heightAlpha = heightAlpha > 1.0f ? 1.0f : heightAlpha < 0.0f ? 0.0f : heightAlpha;
            if (heightAlpha > 0.0f)
            {
                float otherAlpha = 1.0f - global::System.MathF.Abs(Vector.Dot(otherAxis, direction));
                heightAlpha = (otherAlpha - 0.2f) * heightAlpha * 5.0f;
                if (heightAlpha < 0.0f)
                {
                    heightAlpha = 0.0f;
                }
            }
            Vector heightSide = Vector.Cross(direction, axisJ);
            inverseLength = (float)(1.0f / global::System.Math.Sqrt(heightSide.X * heightSide.X + heightSide.Y * heightSide.Y + heightSide.Z * heightSide.Z));
            heightSide.X *= inverseLength;
            heightSide.Y *= inverseLength;
            heightSide.Z *= inverseLength;
            heightSide.Resize(RequiredZone.GetEdgeDistance(heightSide) * 1.15f);
            axisJ *= size.Y * 1.15f;

            OpenGl.Disable(GlCapability.Lighting);
            GlBlendedNoDepth();
            OpenGl.BindTexture(FillShape.GetPipelineHandle(0));
            OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
            OpenGl.Begin(PrimitiveMode.Quads);
            if (alpha > 0.0f)
            {
                OpenGl.Color4f(FogColor.X, FogColor.Y, FogColor.Z, alpha);
                OpenGl.TexCoord2f(FillShape.U0, FillShape.V0);
                OpenGl.Vertex3fv(center + side - axis);
                OpenGl.TexCoord2f(FillShape.U1, FillShape.V0);
                OpenGl.Vertex3fv(center + side + axis);
                OpenGl.TexCoord2f(FillShape.U1, FillShape.V1);
                OpenGl.Vertex3fv(center - side + axis);
                OpenGl.TexCoord2f(FillShape.U0, FillShape.V1);
                OpenGl.Vertex3fv(center - side - axis);
            }
            if (heightAlpha > 0.0f)
            {
                OpenGl.Color4f(FogColor.X, FogColor.Y, FogColor.Z, heightAlpha);
                OpenGl.TexCoord2f(FillShape.U0, FillShape.V0);
                OpenGl.Vertex3fv(center + heightSide - axisJ);
                OpenGl.TexCoord2f(FillShape.U1, FillShape.V0);
                OpenGl.Vertex3fv(center + heightSide + axisJ);
                OpenGl.TexCoord2f(FillShape.U1, FillShape.V1);
                OpenGl.Vertex3fv(center - heightSide + axisJ);
                OpenGl.TexCoord2f(FillShape.U0, FillShape.V1);
                OpenGl.Vertex3fv(center - heightSide - axisJ);
            }
            OpenGl.End();
            GlRestoreDepth();
        }

        public void DrawPuffs(global::Liberty.Engine.Cameras.IRenderCamera camera)
        {
            if (PuffCount <= 0 || PuffShapes[0] == null || !(FogAmount < 1.0f))
            {
                return;
            }

            Transform view = new Transform(camera.Orientation, camera.Position);
            Vector eye = view.Translation;
            Vector center = RequiredZone.GetPosition();
            Vector local = view.InverseRotateTranslate(center);
            if (camera.ObjectVisibility(local, RequiredZone.GetRadius()) < global::Liberty.Engine.Cameras.Visibility.PartiallyVisible)
            {
                return;
            }

            if (SortTimer > 1.15f)
            {
                int swaps;
                do
                {
                    swaps = 0;
                    for (int puffIndex = 1; puffIndex < PuffCount; puffIndex++)
                    {
                        double previous = (center + _puffs[puffIndex - 1].Position - eye).MagnitudeSquared();
                        double distance = (center + _puffs[puffIndex].Position - eye).MagnitudeSquared();
                        if (previous < distance && global::System.Math.Abs(previous - distance) > 10.0)
                        {
                            swaps++;
                            Puff saved = _puffs[puffIndex - 1].Clone();
                            _puffs[puffIndex - 1].CopyFrom(_puffs[puffIndex]);
                            _puffs[puffIndex].CopyFrom(saved);
                        }
                    }
                }
                while (swaps > 0);
                SortTimer = 0.0f;
            }

            OpenGl.Disable(GlCapability.Lighting);
            GlBlendedNoDepth();
            OpenGl.SetCamera(camera);
            Shape shape = Require(PuffShapes[0]);
            OpenGl.BindTexture(shape.GetPipelineHandle(0));

            bool alphaTexture = LibraryTexture.QueryAlpha(shape);
            if (alphaTexture)
            {
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
            }
            else
            {
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.One);
            }
            global::Liberty.Graphics.StateValue alphaReference = default;
            RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaReference);
            RenderHost.Pipeline.SetAlphaReference(4u);

            float puffAlpha = DetailOpacity;
            if (FogAmount > 0.5f)
            {
                puffAlpha *= 1.0f - (FogAmount - 0.5f) * 2.0f;
            }

            float fade = 0.0f;
            if (FogAmount <= 0.0f)
            {
                float distance = FogStart - FogNear;
                if (!(distance < 7000.0f))
                {
                    fade = distance < 10000.0f ? (float)(1.0 - (10000.0f - distance) / 3000.0f) : 1.0f;
                }
            }

            OpenGl.Begin(PrimitiveMode.Quads);
            Vector look = eye - center;
            look.Normalize();
            for (int puffIndex = 0; puffIndex < PuffCount; puffIndex++)
            {
                Puff puff = _puffs[puffIndex];
                float intensity = puffAlpha;
                Vector position = center + puff.Position;
                Vector offset = position - eye;
                float depth = -view.InverseRotateTranslate(position).Z;
                if (depth <= 0.0f)
                {
                    continue;
                }
                if (EdgeFade || fade < 1.0f)
                {
                    Vector direction = puff.Position;
                    direction.Normalize();
                    float cosine = Vector.Dot(direction, look);
                    if (EdgeFade)
                    {
                        if (cosine < 0.0f)
                        {
                            continue;
                        }
                        if (cosine < 0.05f)
                        {
                            intensity = cosine * puffAlpha * 20.0f;
                        }
                    }
                    else if (cosine < 0.1f)
                    {
                        intensity = fade * puffAlpha;
                    }
                }
                float radius = puff.Radius;
                Vector side = Vector.Cross(offset, puff.UpDirection);
                side.Resize(radius);
                Vector upward = Vector.Cross(side, offset);
                upward.Resize(radius);
                if (depth < radius)
                {
                    intensity = depth / radius * intensity;
                }
                Shape? puffShape = puff.Shape;
                if (intensity < 0.01f || puffShape == null)
                {
                    continue;
                }
                if (alphaTexture)
                {
                    OpenGl.Color4f(ExteriorColor.X, ExteriorColor.Y, ExteriorColor.Z, intensity);
                }
                else
                {
                    Vector scaled = ExteriorColor * intensity;
                    OpenGl.Color3f(scaled.X, scaled.Y, scaled.Z);
                }
                OpenGl.TexCoord2f(puffShape.U0, puffShape.V0);
                OpenGl.Vertex3fv(position + side + upward);
                OpenGl.TexCoord2f(puffShape.U1, puffShape.V0);
                OpenGl.Vertex3fv(position + side - upward);
                OpenGl.TexCoord2f(puffShape.U1, puffShape.V1);
                OpenGl.Vertex3fv(position - side - upward);
                OpenGl.TexCoord2f(puffShape.U0, puffShape.V1);
                OpenGl.Vertex3fv(position - side + upward);
            }
            OpenGl.End();
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaReference);
            GlRestoreDepth();
            Effect.SetStrength(1.0f - FogAmount);
        }

        public void DrawFog(global::Liberty.Engine.Cameras.IRenderCamera camera)
        {
            if (!Loaded)
            {
                return;
            }

            if (FogAmount < 1.0f)
            {
                FogDrawnFull = false;
            }
            if ((FogAmount < 1.0f || !FogDrawnFull) && FogAmount > 0.0f)
            {
                if (FogAmount >= 1.0f)
                {
                    FogDrawnFull = true;
                }
                OpenGl.OrthoCamera(camera);
                OpenGl.Disable(GlCapability.Lighting);
                OpenGl.DepthMask(false);
                OpenGl.Disable(GlCapability.DepthTest);
                OpenGl.Disable(GlCapability.Texture2D);
                OpenGl.Enable(GlCapability.Blend);
                OpenGl.Disable(GlCapability.CullFace);
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
                OpenGl.Begin(PrimitiveMode.Quads);
                OpenGl.Color4f(FogColor.X, FogColor.Y, FogColor.Z, FogAmount);
                global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
                float width = (float)(pane.Right - pane.Left);
                float height = (float)(pane.Bottom - pane.Top);
                OpenGl.Vertex3f(0.0f, 0.0f, 0.0f);
                OpenGl.Vertex3f(width, 0.0f, 0.0f);
                OpenGl.Vertex3f(width, height, 0.0f);
                OpenGl.Vertex3f(0.0f, height, 0.0f);
                OpenGl.End();
                OpenGl.DepthMask(true);
                OpenGl.Enable(GlCapability.DepthTest);
                OpenGl.Disable(GlCapability.Blend);
                OpenGl.Enable(GlCapability.CullFace);
                OpenGl.PerspectiveCamera(camera);
            }
            if (FogAmount > 0.0f)
            {
                Lightning.Draw(camera);
            }
        }

        public void DrawExterior(global::Liberty.Engine.Cameras.IRenderCamera camera)
        {
            if (Loaded && FogAmount < 1.0f)
            {
                RenderHost.Batcher.SetBinPriority(1, -1);
                RenderHost.Pipeline.SetLighting(false);
                OpenGl.DepthMask(false);
                OpenGl.Disable(GlCapability.DepthTest);
                EngineLight.DisableAll();
                RenderHost.Pipeline.SetAmbient(0xFFFFFFFF);
                Transform view = new Transform(camera.Orientation, camera.Position);
                OpenGl.SetCamera(camera);
                DrawBillboards(view.Translation);
                RenderHost.Batcher.SetBinPriority(1, 1);
                RenderHost.Pipeline.SetLighting(true);
                OpenGl.DepthMask(true);
                OpenGl.Enable(GlCapability.DepthTest);
            }
        }

        public void DrawInterior(global::Liberty.Engine.Cameras.IRenderCamera camera)
        {
            if (Loaded)
            {
                float depth = (FogStart - FogNear) * 20.0f / FogDistance;
                if (depth < 0.0f)
                {
                    depth = 0.0f;
                }
                OpenGl.SetFog([FogColor.X, FogColor.Y, FogColor.Z], FogStart, (depth + 1.0f) * FogDistance + FogStart);
                RenderHost.Batcher.SetBinPriority(1, -1);
                RenderHost.Pipeline.SetLighting(false);
                OpenGl.DepthMask(false);
                OpenGl.Disable(GlCapability.DepthTest);
                EngineLight.DisableAll();
                RenderHost.Pipeline.SetAmbient(0xFFFFFFFF);
                DrawPuffs(camera);
                RenderHost.Batcher.SetBinPriority(1, 1);
                RenderHost.Pipeline.SetLighting(true);
                OpenGl.DepthMask(true);
                OpenGl.Enable(GlCapability.DepthTest);
                OpenGl.Disable(GlCapability.Fog);
            }
        }

        public void DrawZoneShell(global::Liberty.Engine.Cameras.IRenderCamera camera)
        {
            if (!Loaded || !_zoneShell.HasModel)
            {
                return;
            }

            RenderHost.Batcher.SetBinPriority(1, -1);
            RenderHost.Pipeline.SetLighting(false);
            EngineLight.DisableAll();
            global::Liberty.Graphics.StateValue oldAmbient = default;
            RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.Ambient, out oldAmbient);
            RenderHost.Pipeline.SetAmbient(0xFFFFFFFF);
            OpenGl.DepthMask(false);
            OpenGl.Disable(GlCapability.Fog);

            float fade = (_zoneShell.Immersion - 0.2f) * 1.25f;
            if (fade < 0.0f)
            {
                fade = 0.0f;
            }
            else if (fade > 1.0f)
            {
                fade = 1.0f;
            }
            ShellModel model = _zoneShell.Model;
            model.Color = model.BaseColor;
            model.Alpha = fade * model.BaseAlpha;

            Universe.Zone shellZone = _zoneShell.RequiredZone.Zone;
            Transform transform = Transform.Identity;
            float scale = shellZone.GetRadius() * model.Scale * 0.001f;
            transform.Orientation.M00 = transform.Orientation.M11 = transform.Orientation.M22 = scale;
            transform = shellZone.GetTransform() * transform;
            EngineHost.Engine.SetTransform(model.Handle.Instance, transform);
            if (model.Handle.Instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                RenderHost.Renderer.RenderInstance(camera, model.Handle.Instance, 1.0f, new global::Liberty.Rendering.Meshes.RenderOptions { SkipCulling = true, Lod = global::Liberty.Rendering.Meshes.LodMode.Relative }, null,
                    null);
            }

            RenderHost.Batcher.SetBinPriority(1, 1);
            RenderHost.Pipeline.SetCullMode(global::Liberty.Graphics.CullMode.Clockwise);
            RenderHost.Pipeline.SetLighting(true);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, oldAmbient);
            OpenGl.DepthMask(true);
        }

        public void DrawClouds(global::Liberty.Engine.Cameras.IRenderCamera camera)
        {
            if (!Loaded)
            {
                return;
            }

            RenderHost.Batcher.SetBinPriority(1, -1);
            RenderHost.Pipeline.SetLighting(false);
            EngineLight.DisableAll();
            global::Liberty.Graphics.StateValue oldAmbient = default;
            RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.Ambient, out oldAmbient);
            RenderHost.Pipeline.SetAmbient(0xFFFFFFFF);
            OpenGl.DepthMask(false);
            OpenGl.SetFog([FogColor.X, FogColor.Y, FogColor.Z], FogStart, FadeDistance);
            RenderHost.Pipeline.SetCullMode(global::Liberty.Graphics.CullMode.None);

            foreach (RingClouds cloud in Clouds)
            {
                cloud.Draw(camera, Exclusions);
            }

            RenderHost.Batcher.SetBinPriority(1, 1);
            RenderHost.Pipeline.SetCullMode(global::Liberty.Graphics.CullMode.Clockwise);
            RenderHost.Pipeline.SetLighting(true);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, oldAmbient);
            OpenGl.DepthMask(true);
            OpenGl.Disable(GlCapability.Fog);
        }

        public float GetImmersion(in Vector position)
        {
            Vector offset = position - RequiredZone.GetPosition();
            float radius = RequiredZone.GetRadius();
            float distance = offset.MagnitudeSquared();
            if (distance > radius * radius)
            {
                return 0.0f;
            }
            if (distance < 0.1f)
            {
                return 1.0f;
            }
            distance = global::System.MathF.Sqrt(distance);
            offset *= 1.0f / distance;
            float depth = RequiredZone.GetEdgeDistance(offset) - distance;
            if (depth < 0.0f)
            {
                return 0.0f;
            }
            if (depth > FogDistance)
            {
                return 1.0f;
            }
            return depth / FogDistance;
        }

        public float GetFogAmount()
        {
            return FogAmount;
        }

        public Vector GetColor()
        {
            return FogColor;
        }

        public Vector GetFlashingFogColor()
        {
            if (FogFlashDuration <= 0.0f)
            {
                return FogColor;
            }

            FogFlashing = false;
            if (FogFlashTimer > 0.0f)
            {
                FogFlashTimer += FrameTime;
                FogFlashing = true;
                if (FogFlashTimer > FogFlashDuration)
                {
                    FogFlashTimer = (float)((SpaceRandom.NextFraction() * 0.7f - 1.5) * FogFlashGap);
                }
            }
            else
            {
                FogFlashTimer += FrameTime;
                if (FogFlashTimer > 0.0f)
                {
                    FogFlashing = true;
                }
            }

            if (!FogFlashing)
            {
                return FogColor;
            }

            float random = GameRandom.NextSingle();
            Vector flash = FogFlashTint * (GameRandom.NextSingle() * FogFlashIntensity * random) + FogColor;
            ClipColor(ref flash);
            return flash;
        }

        public float GetFogStart()
        {
            return FogStart;
        }

        public float GetFadeDistance()
        {
            return FadeDistance;
        }

        public float GetFogEnd(in Vector position)
        {
            if (_zoneShell.Zone != null)
            {
                float immersion = _zoneShell.Zone.Zone.GetImmersion(position);
                return (FogNear + FogDistance) * (1.0f - immersion) + immersion * FadeDistance;
            }
            float nebulaImmersion = GetImmersion(position);
            if (nebulaImmersion < 1.0f)
            {
                float square = nebulaImmersion * nebulaImmersion;
                if (square < 0.0001f)
                {
                    square = 0.0001f;
                }
                return FadeDistance / square;
            }
            return FadeDistance;
        }

        public float GetFarClip()
        {
            float clip = GetFadeDistance() + 500.0f;
            if (clip < MinFarClip)
            {
                clip = MinFarClip;
            }
            if (_zoneShell.Zone != null)
            {
                float outer = _zoneShell.Zone.Zone.GetRadius() * 2.0f + 500.0f;
                return clip > outer ? clip : outer;
            }
            return clip;
        }

        public global::Liberty.Client.Common.Rgb? GetAmbient()
        {
            return HasAmbient ? Ambient : null;
        }

        public Universe.Zone RequiredZone => Zone ?? throw new InvalidOperationException("The nebula has no zone.");

        public Universe.Zone? GetZone()
        {
            return Zone;
        }

        public void UpdateLightning(in Vector position)
        {
            if (LightningLight == null || LightDuration <= 0.0f)
            {
                return;
            }

            LightningLight.SetPosition(position);
            if (LightTimer > 0.0f)
            {
                LightTimer += FrameTime;
                if (LightTimer > LightDuration)
                {
                    LightTimer = (float)((SpaceRandom.NextFraction() * 0.7f - 1.5) * LightGap);
                    double randomZ = SpaceRandom.NextFraction();
                    double randomY = SpaceRandom.NextFraction();
                    double randomX = SpaceRandom.NextFraction();
                    Vector direction = new Vector((float)(randomX * 2 - 1.0), (float)(randomY * 2 - 1.0), (float)(randomZ * 2 - 1.0));
                    direction.Normalize();
                    LightningLight.SetDirection(direction);
                    LightOff(LightningLight);
                    return;
                }
            }
            else
            {
                LightTimer += FrameTime;
                if (!(LightTimer > 0.0f))
                {
                    return;
                }
            }

            float intensity = LightIntensity;
            if (FogFlashing)
            {
                intensity += LightFlashBonus;
            }
            float random = GameRandom.NextSingle();
            Vector flash = LightColor * (GameRandom.NextSingle() * random * intensity);
            ClipColor(ref flash);
            LightningLight.SetColor(new Rgba(flash * 255.0f));
            if (!LightningLight.Enabled)
            {
                LightningLight.Enable();
            }
        }

        public void SetDetail(float detail)
        {
            foreach (RingClouds cloud in Clouds)
            {
                cloud.SetIntensity(detail);
            }
            MakePuffs();
        }
    }

    public static INebula Create()
    {
        Nebulae.Nebula nebula = new Nebulae.Nebula();
        nebula.SetDetail(s_detail);
        return nebula;
    }

    public static void Destroy(INebula? nebula)
    {
        nebula?.Delete();
    }

    public static void SetDetail(float value)
    {
        Space.SetCameraCut();
        s_detail = value;
        foreach (INebula nebula in CurrentSystem.GetNebulae())
        {
            nebula.SetDetail(value);
        }
        PlanetaryRings.SetIntensity(value);
    }

    public class Puff
    {
        public Vector Position;
        public float Radius;
        public Shape? Shape;
        public Vector UpDirection;

        public Puff Clone()
        {
            Puff copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Puff other)
        {
            Position = other.Position;
            Radius = other.Radius;
            Shape = other.Shape;
            UpDirection = other.UpDirection;
        }
    }

    public class ShellModel : global::Liberty.Rendering.Materials.IAppearanceColor
    {
        public global::Liberty.Rendering.Materials.AppearanceColor AppearanceColor =>
            new(new global::System.Numerics.Vector4(Color.X, Color.Y, Color.Z, 1.0f), Alpha);

        public ShellModel()
        {
            Color.X = Color.Y = Color.Z = 1.0f;
            Alpha = 1.0f;
            Scale = 1.0f;
            BaseAlpha = 1.0f;
        }

        protected virtual void Destruct()
        {
            Handle.Unload();
        }

        public void Delete() => Destruct();

        public ObjectHandle Handle = new();
        public Vector Color;
        public float Alpha;
        public float Scale;
        public float BaseAlpha;
        public Vector BaseColor;
    }

    public class ZoneShell
    {
        public ZoneShell()
        {
            Clear();
        }

        public void Clear()
        {
            Zone = null;
            Immersion = 0.0f;
            HasModel = false;
            _model = null;
        }

        public Exclusion.NebulaExclusionZone? Zone;
        public float Immersion;
        public bool HasModel;
        internal ShellModel? _model;

        internal ShellModel Model => _model ?? throw new InvalidOperationException("The zone shell has no model.");

        internal Liberty.Game.Common.Exclusion.NebulaExclusionZone RequiredZone =>
            Zone ?? throw new InvalidOperationException("The camera is in no exclusion zone.");
    }

    internal static float s_detail = 1.0f;
}
