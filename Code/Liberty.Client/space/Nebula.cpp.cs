
namespace Liberty.Client;
using static Liberty.Client.Nebula_cpp;

public static partial class Nebulae
{
    public partial class Nebula : INebula
    {
        public override float get_sun_burnthrough_intensity()
        {
            return sunBurnthroughIntensity;
        }

        public override float get_sun_burnthrough_scaler()
        {
            return sunBurnthroughScaler;
        }

        public ShapeMap shapes = new();
        public float dt;
        public Universe.IZone? zone;
        internal ZoneShell zoneShell = new();
        public Exclusion.NebulaExclusionZoneMgr? exclusions;
        internal StdMap<uint, NebulaModel?> models = new();
        public bool cloudsChanged;
        public float age;
        public float sortTimer;
        public float turnTimer;
        public Shape? exteriorShape;
        public Shape?[] puffShapes = new Shape?[8];
        public float[] weights = new float[8];
        public int shapeCount;
        public float bitRadius;
        public Vector exteriorColor;
        public float opacity;
        public float alpha;
        public int planeSlices;
        public int minBits;
        public int maxBits;
        public float radiusMin;
        public float radiusMax;
        public float equatorBias;
        public float moveBitPercent;
        public int edgeFade;
        public int puffCount;
        internal NebulaPuff[]? puffs;
        public EffectInstance effect = new();
        public StdList<RingClouds?> clouds = new();
        public NebulaLightning lightning = new();
        public float lightningGap;
        public float lightningDuration;
        public float lightningTimer;
        public Vector lightningTint;
        public float lightningIntensity;
        public bool lightningFlash;
        public GameLight? lightningLight;
        public float lightGap;
        public float lightDuration;
        public float lightTimer;
        public Vector lightColor;
        public float lightIntensity;
        public float lightFlashBonus;
        public float fogAmount;
        public float fogDistance;
        public float fogNear;
        public Vector color;
        public float fogStart;
        public float fadeDistance;
        public float cloudReach;
        public bool fogDrawnFull;
        public float minFarClip;
        public bool loaded;
        public float sunBurnthroughIntensity;
        public float sunBurnthroughScaler;
        public bool hasAmbient;
        public global::Liberty.Client.RGB ambient;
    }
}

public static partial class Nebulae
{
    public partial class Nebula
    {
        public Nebula()
        {
            shapeCount = 0;
            puffCount = 0;
            puffs = null;
            zone = null;
            loaded = false;
            hasAmbient = false;
            minBits = 4;
            maxBits = 8;
            equatorBias = 0.0f;
            radiusMin = 1.0f;
            radiusMax = 1.0f;
            moveBitPercent = 0.75f;
            edgeFade = 1;
            fogAmount = 0.0f;
            fogDrawnFull = false;
            sunBurnthroughIntensity = 0.5f;
            sunBurnthroughScaler = 1.75f;
            minFarClip = 5000.0f;
            cloudReach = 0.0f;
            exteriorShape = null;
            exclusions = null;
            age = 0.1f;
            turnTimer = 0.2f;
            sortTimer = 10.0f;
            lightningGap = 10.0f;
            lightningTimer = -1.0f;
            lightningDuration = 0.5f;
            lightningTint = new Vector(0.25f, 0.25f, 0.25f);
            lightningIntensity = 1.0f;
            lightningFlash = false;
            lightningLight = null;
            lightTimer = -1.0f;
            lightGap = 3.0f;
            lightDuration = 0.5f;
            lightColor = new Vector(1.0f, 1.0f, 1.0f);
            lightIntensity = 0.25f;
            dt = 0.0f;
            lightFlashBonus = 0.75f;
        }

        protected override void Destruct()
        {
            unload();
            lightning.Delete();
            effect.Delete();
            shapes.clear();
            base.Destruct();
        }

        public override void load(string? file, string? zoneName)
        {
            if (loaded)
            {
                unload();
            }
            cloudsChanged = true;
            uint system = StarSys_GetSystem();
            zone = Universe.get_zone(system, zoneName);
            if (zone == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Nebula linked to missing Zone (%s)", "Lancer/space/Nebula.cpp", 337,
                    zoneName);
                return;
            }
            zone.get_shape();

            alpha = 0.75f;
            opacity = 0.75f;
            shapeCount = 0;
            for (int w = 0; w < weights.Length; w++)
            {
                weights[w] = 1.0f;
            }
            fogDistance = 10000.0f;
            fogNear = 0.0f;
            zoneShell.clear();
            lightningTimer = -1.0f;
            planeSlices = 1;

            using INI_Reader ini = new();
            string path = "";
            GetFileSysPath(ref path, file, DALib.Data);
            if (ini.open(path, false))
            {
                while (ini.read_header())
                {
                    if (ini.is_header("Exterior"))
                    {
                        while (ini.read_value())
                        {
                            if (ini.is_value("bit_radius"))
                            {
                                bitRadius = ini.get_value_float(0);
                            }
                            else if (ini.is_value("color"))
                            {
                                exteriorColor = ini.get_vector() / 255.0f;
                            }
                            else if (ini.is_value("shape"))
                            {
                                if (shapeCount < 8)
                                {
                                    puffShapes[shapeCount] = shapes.find_shape(ini.get_value_string());
                                    shapeCount++;
                                }
                            }
                            else if (ini.is_value("shape_weights"))
                            {
                                for (int i = 0; i < shapeCount; i++)
                                {
                                    weights[i] = ini.get_value_float((uint)i);
                                }
                            }
                            else if (ini.is_value("fill_shape"))
                            {
                                exteriorShape = shapes.find_shape(ini.get_value_string());
                            }
                            else if (ini.is_value("plane_slices"))
                            {
                                planeSlices = FloatToInt(ini.get_value_float(0));
                            }
                            else if (ini.is_value("min_bits"))
                            {
                                minBits = FloatToInt(ini.get_value_float(0));
                            }
                            else if (ini.is_value("max_bits"))
                            {
                                maxBits = FloatToInt(ini.get_value_float(0));
                            }
                            else if (ini.is_value("bit_radius_random_variation"))
                            {
                                float variation = ini.get_value_float(0);
                                if (variation > 0.9999f)
                                {
                                    variation = 0.9999f;
                                }
                                if (variation < 0.0f)
                                {
                                    variation = 0.0f;
                                }
                                radiusMin = 1.0f - variation;
                                radiusMax = variation + 1.0f;
                            }
                            else if (ini.is_value("equator_bias"))
                            {
                                equatorBias = 1.0f - ini.get_value_float(0);
                            }
                            else if (ini.is_value("move_bit_percent"))
                            {
                                moveBitPercent = ini.get_value_float(0);
                            }
                            else if (ini.is_value("opacity"))
                            {
                                alpha = opacity = ini.get_value_float(0);
                            }
                        }
                    }
                    else if (ini.is_header("Clouds"))
                    {
                        RingClouds cloud = new RingClouds();
                        cloud.apply_intensity(nebulaDetail);
                        cloud.load(ini, shapes);
                        cloud.owner = zone;
                        clouds.push_back(cloud);
                    }
                    else if (ini.is_header("ObjectFog"))
                    {
                    }
                    else if (ini.is_header("Fog"))
                    {
                        while (ini.read_value())
                        {
                            if (ini.is_value("distance"))
                            {
                                fogDistance = ini.get_value_float(0);
                            }
                            else if (ini.is_value("near"))
                            {
                                fogNear = ini.get_value_float(0);
                            }
                            else if (ini.is_value("color"))
                            {
                                color = ini.get_vector() / 255.0f;
                                ClipColor(ref color);
                            }
                        }
                    }
                    else if (ini.is_header("TexturePanels"))
                    {
                        while (ini.read_value())
                        {
                            if (ini.is_value("file"))
                            {
                                shapes.load(GetFullFilename(ini.get_value_string()), null);
                            }
                        }
                    }
                    else if (ini.is_header("Lightning"))
                    {
                        lightning.load(ini);
                        lightning.zone = zone;
                    }
                    else if (ini.is_header("BackgroundLightning"))
                    {
                        while (ini.read_value())
                        {
                            if (ini.is_value("gap"))
                            {
                                lightningGap = ini.get_value_float(0);
                                lightningTimer = -lightningGap;
                            }
                            else if (ini.is_value("duration"))
                            {
                                lightningDuration = ini.get_value_float(0);
                            }
                            else if (ini.is_value("color"))
                            {
                                lightningTint = ini.get_vector() / 255.0f;
                            }
                            else if (ini.is_value("intensity"))
                            {
                                lightningIntensity = ini.get_value_float(0);
                            }
                        }
                    }
                    else if (ini.is_header("DynamicLightning"))
                    {
                        while (ini.read_value())
                        {
                            if (ini.is_value("gap"))
                            {
                                lightGap = ini.get_value_float(0);
                            }
                            else if (ini.is_value("duration"))
                            {
                                lightDuration = ini.get_value_float(0);
                            }
                            else if (ini.is_value("color"))
                            {
                                lightColor = ini.get_vector() / 255.0f;
                            }
                            else if (ini.is_value("ambient_intensity"))
                            {
                                lightIntensity = ini.get_value_float(0);
                            }
                            else if (ini.is_value("intensity_increase"))
                            {
                                lightFlashBonus = ini.get_value_float(0);
                            }
                        }
                    }
                    else if (ini.is_header("NebulaLight"))
                    {
                        while (ini.read_value())
                        {
                            if (ini.is_value("ambient"))
                            {
                                hasAmbient = true;
                                ambient.r = (byte)FloatToInt(ini.get_value_float(0));
                                ambient.g = (byte)FloatToInt(ini.get_value_float(1));
                                ambient.b = (byte)FloatToInt(ini.get_value_float(2));
                            }
                            else if (ini.is_value("sun_burnthrough_intensity"))
                            {
                                sunBurnthroughIntensity = ini.get_value_float(0);
                            }
                            else if (ini.is_value("sun_burnthrough_scaler"))
                            {
                                sunBurnthroughScaler = ini.get_value_float(0);
                            }
                        }
                    }
                    else if (ini.is_header("Exclusion Zones"))
                    {
                        if (exclusions == null)
                        {
                            exclusions = new Exclusion.NebulaExclusionZoneMgr();
                        }

                        NebulaModel? model = null;
                        int count = 0;
                        while (ini.read_value())
                        {
                            if (ini.is_value("exclusion"))
                            {
                                string? name = ini.get_value_string();
                                Universe.IZone? excluded = Universe.get_zone(system, name);
                                if (excluded == null)
                                {
                                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: AsteroidField linked to missing Exclusion Zone (%s)",
                                        "Lancer/space/Nebula.cpp", 571, name);
                                }
                                else
                                {
                                    exclusions.push_back(excluded, zone);
                                    count++;
                                }
                            }
                            else if (ini.is_value("fog_far"))
                            {
                                if (count != 0)
                                {
                                    exclusions.back()!.fogFar = ini.get_value_float(0);
                                }
                            }
                            else if (ini.is_value("zone_shell"))
                            {
                                model = null;
                                if (count != 0)
                                {
                                    Exclusion.NebulaExclusionZone? last = exclusions.back();
                                    string? shell = ini.get_value_string();
                                    last!.set_zone_shell_name(shell);
                                    StdMap<uint, NebulaModel?>.Iterator found = models.find(CreateID(shell));
                                    if (found != models.end())
                                    {
                                        model = found.Value.second;
                                    }
                                    else
                                    {
                                        model = new NebulaModel();
                                        if (!model.handle.load(shell, null))
                                        {
                                            model.Delete();
                                            model = null;
                                        }
                                        else
                                        {
                                            DALib.Engine.SetUserObject(model.handle.instance, model);
                                            model.color = new Vector(1.0f, 1.0f, 1.0f);
                                            models.insert(new StdPair<uint, NebulaModel?>(last.get_zone_shell_name().id, model));
                                        }
                                    }
                                }
                            }
                            else if (ini.is_value("shell_scalar"))
                            {
                                if (count != 0 && model != null)
                                {
                                    float scale = ini.get_value_float(0);
                                    model.scale = scale < 1.0f ? 1.0f : scale;
                                }
                            }
                            else if (ini.is_value("max_alpha"))
                            {
                                if (count != 0 && model != null)
                                {
                                    float maxAlpha = ini.get_value_float(0);
                                    model.baseAlpha = maxAlpha > 1.0f ? 1.0f : maxAlpha;
                                }
                            }
                            else if (ini.is_value("exclusion_tint"))
                            {
                                if (count != 0 && model != null)
                                {
                                    Vector tint = ini.get_vector() / 255.0f;
                                    ClipColor(ref tint);
                                    model.baseColor = tint;
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: unable to open nebula file %s", "Lancer/space/Nebula.cpp", 648, path);
            }

            make_puffs();
            if (lightDuration > 0.0f)
            {
                lightningLight = new GameLight();
                lightningLight.set_type(EngineLight.DIRECTIONAL, false);
                lightningLight.set_position(new Vector(0.0f, 0.0f, 0.0f));
                global::Liberty.Client.RGB white = new global::Liberty.Client.RGB { r = 255, g = 255, b = 255 };
                lightningLight.set_color(white);
                const float range = 500000.0f;
                lightningLight.set_range(range);
                if (!lightningLight.enable())
                {
                    lightningLight.release();
                    lightningLight = null;
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Could not create nebula light of range %g", "Lancer/space/Nebula.cpp",
                        666, (double)range);
                }
                else
                {
                    LightOff(lightningLight);
                }
            }
            loaded = true;
        }

        public void make_puffs()
        {
            puffs = null;
            puffCount = 0;
            if (nebulaDetail < 0.05f || zone == null || shapeCount <= 0)
            {
                return;
            }

            Vector center = zone.get_position();
            float inverse = 1.0f - nebulaDetail;
            float lod = 1.0f - inverse * inverse;
            float radius = ((1.0f - lod) * LOW_DETAIL_RADIUS + lod) * bitRadius;
            float bits = (1.0f - nebulaDetail) * LOW_DETAIL_BITS + nebulaDetail;
            alpha = ((1.0f - lod) * LOW_DETAIL_ALPHA + lod) * opacity;
            int most = FloatToInt(maxBits * bits + 0.5f);
            int least = FloatToInt(minBits * bits + 0.5f);
            if (planeSlices <= 0)
            {
                return;
            }

            float total = 0.0f;
            for (int i = 0; i < shapeCount; i++)
            {
                total += weights[i];
            }
            for (int i = 0; i < shapeCount && total > 0.0f; i++)
            {
                weights[i] *= 1.0f / total;
            }

            float middle = (planeSlices - 1) * 0.5f;
            int ringSize(int slice)
            {
                float s = (float)slice;
                float t = s > middle ? 1.0f - (s - middle) / middle : s / middle;
                return DoubleToInt(global::System.Math.Floor((1.0 - t) * least + most * t + 0.5));
            }

            int count = 0;
            if (planeSlices == 1)
            {
                count = most;
            }
            else
            {
                for (int slice = 0; slice < planeSlices; slice++)
                {
                    count += ringSize(slice);
                }
            }

            puffCount = count + 2;
            puffs = Arrays.New<NebulaPuff>(puffCount);
            for (int n = 0; n < puffCount; n++)
            {
                NebulaPuff puff = puffs[n];
                puff.radius = RandRange(radiusMin, radiusMax) * radius;
                float roll = (float)(frand() * (2.0 * MathConstants.Pi));
                puff.up = new Vector((float)global::System.Math.Sin(roll), (float)global::System.Math.Cos(roll), 0.0f);
                float pick = (float)frand();
                puff.shape = puffShapes[shapeCount - 1];
                float sum = 0.0f;
                for (int k = 0; k < shapeCount; k++)
                {
                    sum += weights[k];
                    if (pick < sum)
                    {
                        puff.shape = puffShapes[k];
                        break;
                    }
                }
            }

            int p = 0;
            float offset = 0.0f;
            for (int slice = 0; slice < planeSlices; slice++)
            {
                int ring;
                if (planeSlices == 1)
                {
                    ring = most;
                }
                else
                {
                    ring = ringSize(slice);
                    if (slice > middle)
                    {
                        offset = MathConstants.Pi / ring;
                    }
                }
                double latitude = global::System.Math.Acos(((slice + 1.0f) / (planeSlices + 1.0f) * 2.0f - 1.0f) * equatorBias);
                for (int j = 0; j < ring; j++, p++)
                {
                    NebulaPuff puff = puffs[p];
                    double angle = ((2.0 * MathConstants.Pi * j) / ring) + offset;
                    puff.position.X = (float)(global::System.Math.Cos(angle) * global::System.Math.Sin(latitude));
                    puff.position.Y = (float)global::System.Math.Cos(latitude);
                    puff.position.Z = (float)(global::System.Math.Sin(angle) * global::System.Math.Sin(latitude));
                    puff.position = zone.get_edge_point(center + puff.position) - center;
                    puff.position.Resize(puff.position.Magnitude() - moveBitPercent * bitRadius);
                }
            }

            puffs[p].position = zone.get_edge_point(center + new Vector(0.0f, 1.0f, 0.0f)) - center;
            puffs[p].position.Resize(puffs[p].position.Magnitude() - moveBitPercent * bitRadius);
            p++;
            puffs[p].position = zone.get_edge_point(center + new Vector(0.0f, -1.0f, 0.0f)) - center;
            puffs[p].position.Resize(puffs[p].position.Magnitude() - moveBitPercent * bitRadius);
        }

        public override void unload()
        {
            if (!loaded)
            {
                return;
            }

            shapeCount = 0;
            puffs = null;
            puffCount = 0;

            foreach (RingClouds? cloud in clouds)
            {
                cloud?.Delete();
            }
            clouds.clear();

            exclusions?.Delete();
            exclusions = null;

            foreach (ref var model in models)
            {
                model.second?.Delete();
            }
            models.clear();

            lightning.stop();
            effect.stop();
            if (lightningLight != null)
            {
                LightOff(lightningLight);
                lightningLight.release();
                lightningLight = null;
            }
            shapes.unload();
            zone = null;
            loaded = false;
        }

        public override void update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
        {
            this.dt = dt;
            if (cloudsChanged)
            {
                cloudReach = 0.0f;
                foreach (RingClouds? cloud in clouds)
                {
                    float reach = cloud!.maxDistance * 0.5f + cloud.puffRadius;
                    if (reach > cloudReach)
                    {
                        cloudReach = reach;
                    }
                }
                if (exclusions != null)
                {
                    exclusions.set_max_distance(cloudReach);
                }
                cloudsChanged = false;
            }

            Vector position = camera!.Position;
            bool cut = ((EngineCamera)camera).cut;
            if (fogAmount < 1.0f && (turnTimer > 1.0f || cut))
            {
                turn_puffs(position);
                turnTimer = 0.0f;
            }
            if (fogAmount > 0.0f && (cut || (age > 0.25f && turnTimer != 0.0f)))
            {
                if (exclusions != null)
                {
                    exclusions.sort(position);
                }
            }

            Vector offset = position - zone!.get_position();
            float distance = offset.Magnitude();
            float depthRange = fogDistance + fogNear;
            offset *= 1.0f / distance;
            float outside = distance - zone.get_edge_distance(offset);
            if (outside > 0.0f)
            {
                fogAmount = 0.0f;
            }
            else if (-outside > depthRange)
            {
                fogAmount = 1.0f;
            }
            else
            {
                fogAmount = -outside / depthRange;
            }

            if (fogAmount > 0.0f)
            {
                fadeDistance = fogDistance + fogNear;
                fogStart = fogNear;
                if (zoneShell.zone != null)
                {
                    zoneShell.fade = zoneShell.zone.zone!.get_immersion(position);
                    if (zoneShell.fade < 0.0001f)
                    {
                        zoneShell.clear();
                    }
                }
                if (zoneShell.zone == null && exclusions != null)
                {
                    exclusions.is_in_exclusion_zone(position, ref zoneShell.zone, ref zoneShell.fade, true);
                    if (zoneShell.zone != null)
                    {
                        StdMap<uint, NebulaModel?>.Iterator found = models.find(zoneShell.zone.get_zone_shell_name().id);
                        if (found != models.end())
                        {
                            zoneShell.active = true;
                            zoneShell.model = found.Value.second;
                        }
                    }
                }
                if (zoneShell.zone != null && zoneShell.fade > 0.0f)
                {
                    float fogFar = zoneShell.zone.fogFar;
                    if (fogFar > fogStart)
                    {
                        fadeDistance = (1.0f - zoneShell.fade) * fadeDistance + fogFar * zoneShell.fade;
                    }
                }
            }
            else
            {
                fogStart = outside + fogNear;
                fadeDistance = fogStart + fogDistance;
                if (lightningLight != null)
                {
                    LightOff(lightningLight);
                }
            }

            if (outside < 300.0f)
            {
                foreach (RingClouds? cloud in clouds)
                {
                    cloud!.update(camera, dt, fogAmount, exclusions);
                }
            }
            if (fogAmount >= 1.0f)
            {
                update_lightning(position);
            }
            turnTimer += dt;
            age += dt;
            sortTimer += dt;
        }

        public void turn_puffs(in Vector position)
        {
            Vector camera = position - zone!.get_position();
            for (int i = 0; i < puffCount; i++)
            {
                NebulaPuff puff = puffs![i];
                Vector direction = camera - puff.position;
                direction.Normalize();
                if (global::System.MathF.Abs(Vector.Dot(direction, puff.up)) > 0.25f)
                {
                    Vector side = Vector.Cross(direction, puff.up);
                    side.Normalize();
                    puff.up = Vector.Cross(side, direction);
                }
            }
        }

        public void draw_billboards(in Vector position)
        {
            if (exteriorShape == null)
            {
                return;
            }
            Vector size = zone!.get_size();
            Vector center = zone.get_position();
            Matrix3 orientation = zone.get_orientation();
            Vector i = orientation.GetI();
            Vector j = orientation.GetJ();
            Vector k = orientation.GetK();
            Vector axis;
            Vector other;
            float radius;
            if (size.X > size.Z)
            {
                axis = i;
                radius = size.X;
                other = k;
            }
            else
            {
                axis = k;
                radius = size.Z;
                other = i;
            }
            Vector direction = center - position;
            float inv_m = (float)(1.0f / global::System.Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y + direction.Z * direction.Z));
            direction.X *= inv_m;
            direction.Y *= inv_m;
            direction.Z *= inv_m;

            float alpha = 1.0f - global::System.MathF.Abs(Vector.Dot(direction, axis));
            alpha = (alpha - 0.0001f) / 0.0049f;
            alpha = alpha > 1.0f ? 1.0f : alpha < 0.0f ? 0.0f : alpha;
            Vector side = Vector.Cross(direction, axis);
            inv_m = (float)(1.0f / global::System.Math.Sqrt(side.X * side.X + side.Y * side.Y + side.Z * side.Z));
            side.X *= inv_m;
            side.Y *= inv_m;
            side.Z *= inv_m;
            side.Resize(zone.get_edge_distance(side) * 1.15f);
            axis *= radius * 1.15f;

            float alpha2 = 1.0f - global::System.MathF.Abs(Vector.Dot(j, direction));
            alpha2 = (alpha2 - 0.2f) * 5.0f;
            alpha2 = alpha2 > 1.0f ? 1.0f : alpha2 < 0.0f ? 0.0f : alpha2;
            if (alpha2 > 0.0f)
            {
                float alpha3 = 1.0f - global::System.MathF.Abs(Vector.Dot(other, direction));
                alpha2 = (alpha3 - 0.2f) * alpha2 * 5.0f;
                if (alpha2 < 0.0f)
                {
                    alpha2 = 0.0f;
                }
            }
            Vector up = Vector.Cross(direction, j);
            inv_m = (float)(1.0f / global::System.Math.Sqrt(up.X * up.X + up.Y * up.Y + up.Z * up.Z));
            up.X *= inv_m;
            up.Y *= inv_m;
            up.Z *= inv_m;
            up.Resize(zone.get_edge_distance(up) * 1.15f);
            j *= size.Y * 1.15f;

            glDisable(GL_LIGHTING);
            glBlendedNoDepth();
            glBindTexture(exteriorShape.get_rp_handle(0));
            glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
            glBegin(GL_QUADS);
            if (alpha > 0.0f)
            {
                glColor4f(color.X, color.Y, color.Z, alpha);
                glTexCoord2f(exteriorShape.u0, exteriorShape.v0);
                glVertex3fv(center + side - axis);
                glTexCoord2f(exteriorShape.u1, exteriorShape.v0);
                glVertex3fv(center + side + axis);
                glTexCoord2f(exteriorShape.u1, exteriorShape.v1);
                glVertex3fv(center - side + axis);
                glTexCoord2f(exteriorShape.u0, exteriorShape.v1);
                glVertex3fv(center - side - axis);
            }
            if (alpha2 > 0.0f)
            {
                glColor4f(color.X, color.Y, color.Z, alpha2);
                glTexCoord2f(exteriorShape.u0, exteriorShape.v0);
                glVertex3fv(center + up - j);
                glTexCoord2f(exteriorShape.u1, exteriorShape.v0);
                glVertex3fv(center + up + j);
                glTexCoord2f(exteriorShape.u1, exteriorShape.v1);
                glVertex3fv(center - up + j);
                glTexCoord2f(exteriorShape.u0, exteriorShape.v1);
                glVertex3fv(center - up - j);
            }
            glEnd();
            glRestoreDepth();
        }

        public void draw_puffs(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            if (puffCount <= 0 || puffShapes[0] == null || !(fogAmount < 1.0f))
            {
                return;
            }

            Transform view = new Transform(camera!.Orientation, camera.Position);
            Vector eye = view.Translation;
            Vector center = zone!.get_position();
            Vector local = view.InverseRotateTranslate(center);
            if (camera.ObjectVisibility(local, zone.get_radius()) < global::Liberty.Engine.Cameras.Visibility.PartiallyVisible)
            {
                return;
            }

            if (sortTimer > 1.15f)
            {
                int swaps;
                do
                {
                    swaps = 0;
                    for (int i = 1; i < puffCount; i++)
                    {
                        double previous = (center + puffs![i - 1].position - eye).MagnitudeSquared();
                        double distance = (center + puffs[i].position - eye).MagnitudeSquared();
                        if (previous < distance && global::System.Math.Abs(previous - distance) > 10.0)
                        {
                            swaps++;
                            NebulaPuff saved = puffs[i - 1].Clone();
                            puffs[i - 1].CopyFrom(puffs[i]);
                            puffs[i].CopyFrom(saved);
                        }
                    }
                }
                while (swaps > 0);
                sortTimer = 0.0f;
            }

            glDisable(GL_LIGHTING);
            glBlendedNoDepth();
            glCamera(camera);
            Shape shape = puffShapes[0]!;
            glBindTexture(shape.get_rp_handle(0));

            bool alphaTexture = TextureHasAlpha(shape);
            if (alphaTexture)
            {
                glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
            }
            else
            {
                glBlendFunc(GL_ONE, GL_ONE);
            }
            uint alphaRef = 0;
            ClientDALib.Pipeline!.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaRef);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 4u);

            float puffAlpha = alpha;
            if (fogAmount > 0.5f)
            {
                puffAlpha *= 1.0f - (fogAmount - 0.5f) * 2.0f;
            }

            float fade = 0.0f;
            if (fogAmount <= 0.0f)
            {
                float distance = fogStart - fogNear;
                if (!(distance < 7000.0f))
                {
                    fade = distance < 10000.0f ? (float)(1.0 - (10000.0f - distance) / 3000.0f) : 1.0f;
                }
            }

            glBegin(GL_QUADS);
            Vector look = eye - center;
            look.Normalize();
            for (int i = 0; i < puffCount; i++)
            {
                NebulaPuff puff = puffs![i];
                float intensity = puffAlpha;
                Vector position = center + puff.position;
                Vector offset = position - eye;
                float depth = -view.InverseRotateTranslate(position).Z;
                if (depth <= 0.0f)
                {
                    continue;
                }
                if (edgeFade != 0 || fade < 1.0f)
                {
                    Vector direction = puff.position;
                    direction.Normalize();
                    float cosine = Vector.Dot(direction, look);
                    if (edgeFade != 0)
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
                float radius = puff.radius;
                Vector side = Vector.Cross(offset, puff.up);
                side.Resize(radius);
                Vector up = Vector.Cross(side, offset);
                up.Resize(radius);
                if (depth < radius)
                {
                    intensity = depth / radius * intensity;
                }
                Shape? puffShape = puff.shape;
                if (intensity < 0.01f || puffShape == null)
                {
                    continue;
                }
                if (alphaTexture)
                {
                    glColor4f(exteriorColor.X, exteriorColor.Y, exteriorColor.Z, intensity);
                }
                else
                {
                    Vector scaled = exteriorColor * intensity;
                    glColor3f(scaled.X, scaled.Y, scaled.Z);
                }
                glTexCoord2f(puffShape.u0, puffShape.v0);
                glVertex3fv(position + side + up);
                glTexCoord2f(puffShape.u1, puffShape.v0);
                glVertex3fv(position + side - up);
                glTexCoord2f(puffShape.u1, puffShape.v1);
                glVertex3fv(position - side - up);
                glTexCoord2f(puffShape.u0, puffShape.v1);
                glVertex3fv(position - side + up);
            }
            glEnd();
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaRef);
            glRestoreDepth();
            effect.set_strength(1.0f - fogAmount);
        }

        public override void draw_fog(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            if (!loaded)
            {
                return;
            }

            if (fogAmount < 1.0f)
            {
                fogDrawnFull = false;
            }
            if ((fogAmount < 1.0f || !fogDrawnFull) && fogAmount > 0.0f)
            {
                if (fogAmount >= 1.0f)
                {
                    fogDrawnFull = true;
                }
                glOrthoCamera(camera);
                glDisable(GL_LIGHTING);
                glDepthMask(0);
                glDisable(GL_DEPTH_TEST);
                glDisable(GL_TEXTURE_2D);
                glEnable(GL_BLEND);
                glDisable(GL_CULL_FACE);
                glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
                glBegin(GL_QUADS);
                glColor4f(color.X, color.Y, color.Z, fogAmount);
                global::Liberty.Engine.Cameras.ViewPane pane = camera!.Pane;
                float width = (float)(pane.X1 - pane.X0);
                float height = (float)(pane.Y1 - pane.Y0);
                glVertex3f(0.0f, 0.0f, 0.0f);
                glVertex3f(width, 0.0f, 0.0f);
                glVertex3f(width, height, 0.0f);
                glVertex3f(0.0f, height, 0.0f);
                glEnd();
                glDepthMask(1);
                glEnable(GL_DEPTH_TEST);
                glDisable(GL_BLEND);
                glEnable(GL_CULL_FACE);
                glPerspectiveCamera(camera);
            }
            if (fogAmount > 0.0f)
            {
                lightning.draw(camera);
            }
        }

        public override void draw_exterior(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            if (loaded && fogAmount < 1.0f)
            {
                ClientDALib.MaterialBatcher!.SetBinPriority(1, -1);
                ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 0u);
                glDepthMask(0);
                glDisable(GL_DEPTH_TEST);
                EngineLight.disable_all();
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
                Transform view = new Transform(camera!.Orientation, camera.Position);
                glCamera(camera);
                draw_billboards(view.Translation);
                ClientDALib.MaterialBatcher.SetBinPriority(1, 1);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 1u);
                glDepthMask(1);
                glEnable(GL_DEPTH_TEST);
            }
        }

        public override void draw_interior(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            if (loaded)
            {
                float depth = (fogStart - fogNear) * 20.0f / fogDistance;
                if (depth < 0.0f)
                {
                    depth = 0.0f;
                }
                glFog([color.X, color.Y, color.Z], fogStart, (depth + 1.0f) * fogDistance + fogStart);
                ClientDALib.MaterialBatcher!.SetBinPriority(1, -1);
                ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 0u);
                glDepthMask(0);
                glDisable(GL_DEPTH_TEST);
                EngineLight.disable_all();
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
                draw_puffs(camera);
                ClientDALib.MaterialBatcher.SetBinPriority(1, 1);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 1u);
                glDepthMask(1);
                glEnable(GL_DEPTH_TEST);
                glDisable(GL_FOG);
            }
        }

        public override void draw_zone_shell(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            if (!loaded || !zoneShell.active)
            {
                return;
            }

            ClientDALib.MaterialBatcher!.SetBinPriority(1, -1);
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 0u);
            EngineLight.disable_all();
            uint oldAmbient = 0;
            ClientDALib.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.Ambient, out oldAmbient);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
            glDepthMask(0);
            glDisable(GL_FOG);

            float fade = (zoneShell.fade - 0.2f) * 1.25f;
            if (fade < 0.0f)
            {
                fade = 0.0f;
            }
            else if (fade > 1.0f)
            {
                fade = 1.0f;
            }
            NebulaModel model = zoneShell.model!;
            model.color = model.baseColor;
            model.alpha = fade * model.baseAlpha;

            Universe.IZone shellZone = zoneShell.zone!.zone!;
            Transform transform = Transform.Identity;
            float scale = shellZone.get_radius() * model.scale * 0.001f;
            transform.Orientation.M00 = transform.Orientation.M11 = transform.Orientation.M22 = scale;
            transform = shellZone.get_transform() * transform;
            DALib.Engine.SetTransform(model.handle.instance, transform);
            if (model.handle.instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                ClientDALib.Renderer!.RenderInstance(camera!, model.handle.instance, 1.0f, global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum | global::Liberty.Rendering.Meshes.RenderFlags.RelativeLod, null,
                    null);
            }

            ClientDALib.MaterialBatcher.SetBinPriority(1, 1);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullClockwise);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 1u);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, oldAmbient);
            glDepthMask(1);
        }

        public override void draw_clouds(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            if (!loaded)
            {
                return;
            }

            ClientDALib.MaterialBatcher!.SetBinPriority(1, -1);
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 0u);
            EngineLight.disable_all();
            uint oldAmbient = 0;
            ClientDALib.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.Ambient, out oldAmbient);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
            glDepthMask(0);
            glFog([color.X, color.Y, color.Z], fogStart, fadeDistance);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);

            foreach (RingClouds? cloud in clouds)
            {
                cloud!.draw(camera, exclusions);
            }

            ClientDALib.MaterialBatcher.SetBinPriority(1, 1);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullClockwise);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 1u);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, oldAmbient);
            glDepthMask(1);
            glDisable(GL_FOG);
        }

        public override float get_immersion(in Vector position)
        {
            Vector offset = position - zone!.get_position();
            float radius = zone.get_radius();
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
            float depth = zone.get_edge_distance(offset) - distance;
            if (depth < 0.0f)
            {
                return 0.0f;
            }
            if (depth > fogDistance)
            {
                return 1.0f;
            }
            return depth / fogDistance;
        }

        public override float get_fog_amount()
        {
            return fogAmount;
        }

        public override Vector get_color()
        {
            return color;
        }

        public override Vector get_fog_color()
        {
            if (lightningDuration <= 0.0f)
            {
                return color;
            }

            lightningFlash = false;
            if (lightningTimer > 0.0f)
            {
                lightningTimer += dt;
                lightningFlash = true;
                if (lightningTimer > lightningDuration)
                {
                    lightningTimer = (float)((frand() * 0.7f - 1.5) * lightningGap);
                }
            }
            else
            {
                lightningTimer += dt;
                if (lightningTimer > 0.0f)
                {
                    lightningFlash = true;
                }
            }

            if (!lightningFlash)
            {
                return color;
            }

            float random = CRuntime.rand() * (1.0f / 32768.0f);
            Vector flash = lightningTint * (CRuntime.rand() * lightningIntensity * random * (1.0f / 32768.0f)) + color;
            ClipColor(ref flash);
            return flash;
        }

        public override float get_fog_start()
        {
            return fogStart;
        }

        public override float get_fade_distance()
        {
            return fadeDistance;
        }

        public override float get_fog_end(in Vector position)
        {
            if (zoneShell.zone != null)
            {
                float immersion = zoneShell.zone.zone!.get_immersion(position);
                return (fogNear + fogDistance) * (1.0f - immersion) + immersion * fadeDistance;
            }
            float immersion2 = get_immersion(position);
            if (immersion2 < 1.0f)
            {
                float square = immersion2 * immersion2;
                if (square < 0.0001f)
                {
                    square = 0.0001f;
                }
                return fadeDistance / square;
            }
            return fadeDistance;
        }

        public override float get_far_clip(float farClip)
        {
            float clip = get_fade_distance() + 500.0f;
            if (clip < minFarClip)
            {
                clip = minFarClip;
            }
            if (zoneShell.zone != null)
            {
                float outer = zoneShell.zone.zone!.get_radius() * 2.0f + 500.0f;
                return clip > outer ? clip : outer;
            }
            return clip;
        }

        public override global::Liberty.Client.RGB? get_ambient()
        {
            return hasAmbient ? ambient : null;
        }

        public override Universe.IZone? get_zone()
        {
            return zone;
        }

        public override float get_sphere(ref Vector center)
        {
            center = zone!.get_position();
            return zone.get_radius();
        }

        public void update_lightning(in Vector position)
        {
            if (lightningLight == null || lightDuration <= 0.0f)
            {
                return;
            }

            lightningLight.set_position(position);
            if (lightTimer > 0.0f)
            {
                lightTimer += dt;
                if (lightTimer > lightDuration)
                {
                    lightTimer = (float)((frand() * 0.7f - 1.5) * lightGap);
                    double z = frand();
                    double y = frand();
                    double x = frand();
                    Vector direction = new Vector((float)(x * 2 - 1.0), (float)(y * 2 - 1.0), (float)(z * 2 - 1.0));
                    direction.Normalize();
                    lightningLight.set_direction(direction);
                    LightOff(lightningLight);
                    return;
                }
            }
            else
            {
                lightTimer += dt;
                if (!(lightTimer > 0.0f))
                {
                    return;
                }
            }

            float intensity = lightIntensity;
            if (lightningFlash)
            {
                intensity += lightFlashBonus;
            }
            float random = CRuntime.rand() * (1.0f / 32768.0f);
            Vector flash = lightColor * (CRuntime.rand() * random * intensity * (1.0f / 32768.0f));
            ClipColor(ref flash);
            lightningLight.set_color(new RGBA(flash * 255.0f));
            if (!lightningLight.on)
            {
                lightningLight.enable();
            }
        }

        public override void set_detail(float detail)
        {
            foreach (RingClouds? cloud in clouds)
            {
                cloud!.set_intensity(detail);
            }
            make_puffs();
        }
    }
}

public static partial class Globals
{
    public static INebula? Nebula_Create()
    {
        Nebulae.Nebula nebula = new Nebulae.Nebula();
        nebula.set_detail(nebulaDetail);
        return nebula;
    }

    public static void Nebula_Destroy(INebula? nebula)
    {
        nebula?.Delete();
    }

    public static void Nebula_SetDetail(float value)
    {
        Space_SetCameraCut();
        nebulaDetail = value;
        foreach (INebula? nebula in StarSys_GetNebulae())
        {
            nebula!.set_detail(value);
        }
        PlanetRing_SetIntensity(value);
    }
}

internal static partial class Nebula_cpp
{
    public partial class NebulaPuff : IClone<NebulaPuff>
    {
        public Vector position;
        public float radius;
        public Shape? shape;
        public Vector up;

        public NebulaPuff Clone()
        {
            NebulaPuff copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(NebulaPuff other)
        {
            position = other.position;
            radius = other.radius;
            shape = other.shape;
            up = other.up;
        }
    }

    public partial class NebulaModel : global::Liberty.Rendering.Materials.IAppearanceColor
    {
        public global::Liberty.Rendering.Materials.AppearanceColor AppearanceColor =>
            new(new global::System.Numerics.Vector4(color.X, color.Y, color.Z, unknown1C), alpha);

        public NebulaModel()
        {
            color.X = color.Y = color.Z = unknown1C = 1.0f;
            alpha = 1.0f;
            scale = 1.0f;
            baseAlpha = 1.0f;
        }

        protected virtual void Destruct()
        {
            handle.release();
        }

        public void Delete() => Destruct();

        public ObjectHandle handle = new();
        public Vector color;
        public float unknown1C;
        public float alpha;
        public float scale;
        public float baseAlpha;
        public Vector baseColor;
    }

    public partial class ZoneShell
    {
        public ZoneShell()
        {
            clear();
        }

        public void clear()
        {
            zone = null;
            fade = 0.0f;
            active = false;
            model = null;
        }

        public Exclusion.NebulaExclusionZone? zone;
        public float fade;
        public bool active;
        internal NebulaModel? model;
    }

    internal static float nebulaDetail = 1.0f;
    internal const float LOW_DETAIL_RADIUS = 0.707f;
    internal const float LOW_DETAIL_BITS = 0.35f;
    internal const float LOW_DETAIL_ALPHA = 0.5f;

    internal static void ClipColor(ref Vector color)
    {
        color.X = color.X < 1.0f ? color.X : 1.0f;
        color.Y = color.Y < 1.0f ? color.Y : 1.0f;
        color.Z = color.Z < 1.0f ? color.Z : 1.0f;
    }

    internal static void LightOff(GameLight? light)
    {
        if (light!.on)
        {
            light.disable();
        }
    }

    internal static void glBlendedNoDepth()
    {
        glDisable(GL_CULL_FACE);
        glDepthMask(0);
        glDisable(GL_DEPTH_TEST);
        glEnable(GL_BLEND);
    }

    internal static void glRestoreDepth()
    {
        glEnable(GL_DEPTH_TEST);
        glDepthMask(1);
        glDisable(GL_BLEND);
        glEnable(GL_CULL_FACE);
    }

    internal static PerfOptions.Registrar nebulaOption;
}
