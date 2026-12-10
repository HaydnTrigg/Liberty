
namespace Liberty.Client;
using static Liberty.Client.CliAsteroid_cpp;

public static partial class CliAsteroid
{
    public partial class MedAsteroid : GameObject
    {
        public MedAsteroid() : base((uint)OBJDB_ASTEROID)
        {
        }

        public bool mine;
    }

    public partial class DynamicAsteroid : GameObject
    {
        public DynamicAsteroid(DynamicAsteroidManager? owner) : base((uint)OBJDB_DYNAMIC_ASTEROID)
        {
            manager = owner;
            alive = false;
            validPos = false;
            alpha = 0.0f;
            archId = 0;
        }

        public override bool find_cobject(uint id)
        {
            return false;
        }

        public void set_collisions(bool on)
        {
            if (CBase_state.cobj != null)
            {
                PhySys.SetCollisionState(CBase_state.cobj, on);
            }
        }

        public void set_strength(float strength)
        {
            if (effect.effect != null)
            {
                effect.effect.set_strength(strength);
            }
        }

        public DynamicAsteroidManager? manager;
        public bool alive;
        public bool validPos;
        public float alpha;
        public uint archId;
        public EffectInstance effect = new();

        protected override void Destruct()
        {
            effect.Delete();
            base.Destruct();
        }
    }
}

public partial struct FieldUV
{
    public float u;
    public float v;
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)]
public partial struct FieldVertex
{
    public Vector position;
    public Vector normal;
    public uint diffuse;
    public FieldVertex.UVs uv;

    [global::System.Runtime.CompilerServices.InlineArray(2)]
    public struct UVs
    {
        private FieldUV element0;
    }
}

public partial class ManagerBuffers
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public FieldVertex[]? vertices;
    public uint vertexCount = 0;
    public ushort[]? indices;
    public uint indexCount = 0;
}

public partial class DynamicAsteroidManager
{
    public void make_asteroids()
    {
        made = FloatToInt(count * density + 0.5f);
        asteroids = new CliAsteroid.DynamicAsteroid?[made];
        for (int i = 0; i < made; i++)
        {
            asteroids[i] = null;
        }
    }

    public void release_asteroid(int i)
    {
        asteroids[i].set_vanished(true);
        asteroids[i] = null;
    }

    public void set_detail(float detail)
    {
        if (asteroids != null)
        {
            release_asteroids();
        }
        asteroids = null;
        density = (1.0f - detail) * 0.5f + detail;
        inverse = 1.0f / density;
        make_asteroids();
    }

    public void set_lighting(in Vector diffuseColor, in Vector ambientColor)
    {
        diffuse = modulate(colorShift, diffuseColor);
        ambient = modulate(colorShift, ambientColor);
        saturate(ref diffuse);
        saturate(ref ambient);
    }

    public Universe.IZone? zone;
    public CmnAsteroid.CAsteroidField? field;
    public Archetype.Root? arch;
    public CliAsteroid.DynamicAsteroid?[]? asteroids;
    public int count;
    public int made;
    public float maxVelocity;
    public float maxAngularVelocity;
    public float placementRadius;
    public float placementOffset;
    public Vector cameraPosition;
    public bool active;
    public bool visible;
    public global::Liberty.Graphics.VertexBufferDescription desc = new();
    public global::Liberty.Rendering.Materials.IMaterial? material;
    public uint primitiveType;
    public ManagerBuffers? buffers;
    public int vertexCount;
    public int indexCount;
    public Vector diffuse;
    public Vector ambient;
    public Vector colorShift;
    public float density;
    public float inverse;
}

public partial class AsteroidField
{
    public AsteroidField()
    {
        diffuseColor = new Vector(1.0f, 1.0f, 1.0f);
        ambientColor = new Vector(1.0f, 1.0f, 1.0f);
        cmnField = CmnAsteroid.CreateAsteroidField(StarSys_GetSystem());
        if (cmnField != null)
        {
            cmnField.AddRef();
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/space/CliAsteroid.cpp", 489,
                "NO cmn field created for client asteroid field");
        }
        cubeSize = 400;
        fillDist = 1200;
        maxAlpha = 1.0f;
        scale = 1.0f;
        loaded = false;
        containsFog = false;
        emptyFreq = 0.0f;
        ambientIncrease.r = 0;
        ambientIncrease.g = 0;
        ambientIncrease.b = 0;
        exclusions = null;
        material = null;
        vertices = null;
        indices = null;
        indexCount = 0;
        nebula = null;
        exclusionTimer = 100.0f;
        groupPieces = 0;
        zone = null;
        hasBand = false;
        hasExclusionBands = false;
        hasBillboards = false;
        piecesEnabled = true;
        findNebula = true;
    }

    protected virtual void Destruct()
    {
        if (cmnField != null)
        {
            cmnField.Release();
            cmnField = null;
        }
        if (material != null)
        {
            material = null;
        }
        vertices = null;
        indices = null;
        shapes.unload();
        foreach (PieceGroup? group in groups)
        {
            group.Delete();
        }
        groups.clear();
        foreach (DynamicAsteroidManager? manager in managers)
        {
            manager.Delete();
        }
        managers.clear();
        exclusions = null;

        billboards.Delete();
        pieces.Delete();
        for (StdMap<uint, CliAsteroid.AsteroidCube>.ReverseIterator it = cubes.rbegin(); it != cubes.rend(); ++it)
        {
            it.Value.second.Delete();
        }
    }

    public void Delete() => Destruct();

    public void load(string? file)
    {
        using INI_Reader ini = new();
        string path = "";
        GetFileSysPath(ref path, file, DALib.Data);
        cubeSize = 250;
        emptyFreq = 0.0f;
        int lod = 0;
        maxAlpha = 1.0f;
        hasBand = false;
        hasBillboards = false;
        hasExclusionBands = false;
        testPlacement = false;
        if (zone == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Asteroid field (%s) must be hooked up to a zone",
                "Lancer/space/CliAsteroid.cpp", 563, file);
        }
        foreach (PieceGroup? group in groups)
        {
            group.Delete();
        }
        groups.clear();
        foreach (DynamicAsteroidManager? manager in managers)
        {
            manager.Delete();
        }
        managers.clear();

        if (ini.open(path, false))
        {
            loaded = true;
            INI_Reader.State start = new();
            ini.get_state(start);
            while (ini.read_header())
            {
                if (ini.is_header("TexturePanels"))
                {
                    while (ini.read_value())
                    {
                        if (ini.is_value("file"))
                        {
                            shapes.load(GetFullFilename(ini.get_value_string()), null);
                        }
                    }
                }
                else if (ini.is_header("Field"))
                {
                    while (ini.read_value())
                    {
                        if (ini.is_value("cube_size"))
                        {
                            cubeSize = FloatToInt(ini.get_value_float(0));
                        }
                        else if (ini.is_value("fill_dist"))
                        {
                            fillDist = FloatToInt(ini.get_value_float(0));
                        }
                        else if (ini.is_value("LOD"))
                        {
                            lod = FloatToInt(ini.get_value_float(0));
                        }
                        else if (ini.is_value("tint_field"))
                        {
                            float z = ini.get_value_float(2);
                            float y = ini.get_value_float(1);
                            float x = ini.get_value_float(0);
                            Vector color = new Vector(x, y, z);
                            ambientColor = diffuseColor = color / 255.0f;
                        }
                        else if (ini.is_value("diffuse_color"))
                        {
                            float z = ini.get_value_float(2);
                            float y = ini.get_value_float(1);
                            float x = ini.get_value_float(0);
                            Vector color = new Vector(x, y, z);
                            diffuseColor = color / 255.0f;
                        }
                        else if (ini.is_value("ambient_color"))
                        {
                            float z = ini.get_value_float(2);
                            float y = ini.get_value_float(1);
                            float x = ini.get_value_float(0);
                            Vector color = new Vector(x, y, z);
                            ambientColor = color / 255.0f;
                        }
                        else if (ini.is_value("ambient_increase"))
                        {
                            ambientIncrease.r = (byte)FloatToInt(ini.get_value_float(0));
                            ambientIncrease.g = (byte)FloatToInt(ini.get_value_float(1));
                            ambientIncrease.b = (byte)FloatToInt(ini.get_value_float(2));
                        }
                        else if (ini.is_value("empty_cube_frequency"))
                        {
                            emptyFreq = ini.get_value_float(0);
                        }
                        else if (ini.is_value("max_alpha"))
                        {
                            maxAlpha = ini.get_value_float(0);
                        }
                        else if (ini.is_value("test_asteroid_placement"))
                        {
                            testPlacement = true;
                        }
                        else if (ini.is_value("contains_fog_zone"))
                        {
                            containsFog = true;
                        }
                    }
                }
                else if (ini.is_header("Band"))
                {
                    hasBand = true;
                    pieces.load(ini, shapes);
                    pieces.set_lighting(diffuseColor, ambientColor);
                    pieces.set_color(new Vector(ambientIncrease.r / 255.0f, ambientIncrease.g / 255.0f, ambientIncrease.b / 255.0f));
                }
                else if (ini.is_header("ExclusionBand"))
                {
                    INI_Reader.State state = new();
                    ini.get_state(state);
                    PieceGroup group = new PieceGroup();
                    groups.push_back(group);
                    group.load(ini, shapes);
                    ini.set_state(state);
                    while (ini.read_value())
                    {
                        if (ini.is_value("zone"))
                        {
                            string? name = ini.get_value_string();
                            Universe.IZone? bandZone = Universe.get_zone(StarSys_GetSystem(), name);
                            if (bandZone == null)
                            {
                                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR),
                                    "%s(%d) : *** ERROR: Exband (exclusion zone band) linked to missing Zone (%s)", "Lancer/space/CliAsteroid.cpp", 672,
                                    name);
                            }
                            else
                            {
                                group.zone = bandZone;
                            }
                        }
                    }
                }
                else if (ini.is_header("AsteroidBillboards"))
                {
                    hasBillboards = true;
                    billboards.set_intensity(detail);
                    billboards.load(ini, shapes);
                    billboards.set_lighting(diffuseColor, ambientColor);
                }
                else if (ini.is_header("DynamicAsteroids"))
                {
                    INI_Reader.State state = new();
                    ini.get_state(state);
                    DynamicAsteroidManager manager = new DynamicAsteroidManager(cmnField);
                    managers.push_back(manager);
                    manager.density = (1.0f - detail) * 0.5f + detail;
                    manager.inverse = 1.0f / manager.density;
                    manager.load(ini);
                    ini.set_state(state);
                    bool hasZone = false;
                    while (ini.read_value())
                    {
                        if (ini.is_value("zone"))
                        {
                            string? name = ini.get_value_string();
                            Universe.IZone? managerZone = Universe.get_zone(StarSys_GetSystem(), name);
                            if (managerZone == null)
                            {
                                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR),
                                    "%s(%d) : *** ERROR: DynamicAsteroids, linked to missing Zone (%s)", "Lancer/space/CliAsteroid.cpp", 709, name);
                            }
                            else
                            {
                                manager.zone = managerZone;
                                hasZone = true;
                            }
                        }
                    }
                    if (!hasZone && zone != null)
                    {
                        manager.zone = zone;
                    }
                    manager.set_lighting(diffuseColor, ambientColor);
                }
            }

            if (cmnField != null)
            {
                ini.set_state(start);
                cmnField.load(ini, cubeSize);
                cmnField.set_fill_dist(FloatToInt(fillDist * scale));
                cmnField.set_empty_freq(emptyFreq);
                exclusions = cmnField.get_exclusion_mgr();
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR),
                    "%s(%d) : *** ERROR: client asteroid field (%s) must be connected to common asteroid field before calling load",
                    "Lancer/space/CliAsteroid.cpp", 739, file);
            }

            if (hasBillboards)
            {
                int count = billboards.count;
                if (exclusions != null)
                {
                    int maximum = exclusions.get_max_billboard_count();
                    if (count < maximum)
                    {
                        count = maximum;
                    }
                    billboards.fieldShare = (float)billboards.count / count;
                    billboards.count = count;
                    exclusions.normalize_billboard_density(count);
                }
                else
                {
                    billboards.fieldShare = 1.0f;
                }
            }
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: asteroid field ini file (%s) could not be opened",
                "Lancer/space/CliAsteroid.cpp", 767, file);
        }

        int first = 0;
        if (hasBand)
        {
            pieces.zone = zone;
            pieces.build();
            first = pieces.count;
        }
        groupPieces = 0;
        if (!groups.empty())
        {
            hasExclusionBands = true;
            foreach (PieceGroup? group in groups)
            {
                group.set_lighting(diffuseColor, ambientColor);
                group.set_color(new Vector(ambientIncrease.r / 255.0f, ambientIncrease.g / 255.0f, ambientIncrease.b / 255.0f));
                group.build();
                group.first = first;
                first += group.count;
                groupPieces += group.count;
            }
        }
        if (hasBillboards)
        {
            billboards.zone = zone;
            billboards.build();
            float closest = fillDist * scale;
            billboards.set_range(closest, cubeSize * 1.25f + closest);
        }
        if (exclusions != null)
        {
            exclusions.set_max_cliasteroid_exclusion_distance(fillDist * scale * 1.25f);
            exclusions.set_max_dynamicasteroid_exclusion_distance(100.0f);
        }

        StdList<ManagerBuffers> meshes = new(() => new ManagerBuffers());
        int vertexCount = 0;
        int totalIndices = 0;
        if (cmnField != null)
        {
            if (material != null)
            {
            }
            foreach (CmnAsteroid.CubeAsteroid asteroid in cmnField.cubeArch.asteroids)
            {
                using ComPtr<global::Liberty.Rendering.Meshes.IMesh> mesh = new();
                using ComPtr<global::Liberty.Rendering.Meshes.IRenderableMesh> renderable = new();
                int index = asteroid.arch.engineIndex;
                if (QueryArchetype(index, "IMesh", mesh) < global::Liberty.Files.FileSystems.GenResult.Ok)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: IMesh query failed, on asteroid arch (%s)",
                        "Lancer/space/CliAsteroid.cpp", 826, asteroid.arch.archID.get_string());
                }
                if (mesh.ptr == null)
                {
                    continue;
                }

                mesh.ptr.LockFaceGroup(0);
                if (material == null)
                {
                    mesh.ptr.GetFaceGroupMaterial(out material);
                }
                mesh.ptr.GetFaceGroupPrimitiveType(out primitiveType);
                mesh.ptr.UnlockFaceGroup();

                ClientDALib.Renderer.GetArchetypeLodCount(index, out int lods);
                if (lod + 1 > lods)
                {
                    lod = lods - 1;
                }
                if (lod < 0)
                {
                    lod = 0;
                }
                ClientDALib.Renderer.SetArchetypeLod(index, lod);

                if (QueryArchetype(index, "IRenderableMesh", renderable) < global::Liberty.Files.FileSystems.GenResult.Ok)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR),
                        "%s(%d) : *** ERROR: IRenderableMesh query failed, on asteroid arch (%s)", "Lancer/space/CliAsteroid.cpp", 856,
                        asteroid.arch.archID.get_string());
                }
                if (renderable.ptr == null)
                {
                    continue;
                }

                ManagerBuffers buffers = new ManagerBuffers();
                meshes.push_back(buffers);
                buffers.vertexCount = (uint)renderable.ptr.VertexCount;
                buffers.vertices = new FieldVertex[buffers.vertexCount];
                vertexCount += (int)buffers.vertexCount;
                renderable.ptr.CopyVertices(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(buffers.vertices)),
                    FIELD_VERTEX_FORMAT, 0, (int)buffers.vertexCount);
                buffers.indexCount = (uint)renderable.ptr.IndexCount;
                buffers.indices = new ushort[buffers.indexCount];
                renderable.ptr.CopyIndices(global::System.MemoryExtensions.AsSpan(buffers.indices, 0, (int)buffers.indexCount), (int)buffers.indexCount);
                totalIndices += (int)buffers.indexCount;
                for (uint i = 0; i < buffers.vertexCount; i++)
                {
                    ref FieldVertex vertex = ref buffers.vertices[i];
                    vertex.position = asteroid.orient * vertex.position;
                    vertex.normal = asteroid.orient * vertex.normal;
                    vertex.position += asteroid.pos;
                }
            }
        }
        if (material == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: no material found for asteroids in field (%s)",
                "Lancer/space/CliAsteroid.cpp", 885, file);
        }

        vertices = new FieldVertex[vertexCount];
        indices = new ushort[totalIndices];
        int @base = 0;
        int offset = 0;
        foreach (ManagerBuffers buffers in meshes)
        {
            global::System.Array.Copy(buffers.vertices, 0, vertices, @base, (int)buffers.vertexCount);
            for (uint j = 0; j < buffers.indexCount; j++)
            {
                indices[(uint)offset + j] = (ushort)(buffers.indices[j] + @base);
            }
            @base += (int)buffers.vertexCount;
            offset += (int)buffers.indexCount;
        }
        SetVertexDesc(desc, vertices, (ushort)vertexCount);
        indexCount = (uint)totalIndices;
    }

    public void update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
    {
        if (findNebula && zone != null)
        {
            nebula = StarSys_FindZone(zone.get_position(), ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>(), null);
        }
        findNebula = false;

        Vector position = camera.Position;
        if (GetConfigOption((int)CONFIG_ASTEROIDS) == 0)
        {
            return;
        }

        exclusionTimer += dt;
        if (exclusionTimer > exclusionInterval || ((EngineCamera)camera).cut)
        {
            exclusionTimer = 0.0f;
            if (exclusions != null)
            {
                exclusions.sort(position);
            }
        }

        if (GetConfigOption((int)CONFIG_OBJECTS) != 0 && cmnField != null)
        {
            for (CmnAsteroid.asteroid_marker? marker = cmnField.get_changes(); marker != null; marker = marker.next)
            {
                StdPair<StdMap<uint, CliAsteroid.AsteroidCube>.Iterator, bool> emplaced = cubes.try_emplace(marker.cube);
                CliAsteroid.AsteroidCube cube = emplaced.first.Value.second;
                if (emplaced.second)
                {
                    CmnAsteroid.CAsteroidCube? cmnCube = cmnField.find_cube(marker.cube);
                    if (cmnCube != null)
                    {
                        cube.cmnCube = cmnCube;
                        cube.id = cmnCube.get_id();
                        cube.orient = cmnCube.orient;
                        cube.pos = cmnCube.pos;
                        cube.cubeSize = cubeSize;
                    }
                    else
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 952,
                            "no cmn cube found");
                    }
                }
                cube.update(marker);
            }

            for (StdMap<uint, CliAsteroid.AsteroidCube>.Iterator it = cubes.begin(); it != cubes.end();)
            {
                if (it.Value.second.asteroids.empty())
                {
                    it.Value.second.Delete();
                    it = cubes.erase(it);
                }
                else
                {
                    ++it;
                }
            }

            foreach (DynamicAsteroidManager? manager in managers)
            {
                manager.update(camera, dt, exclusions);
            }
        }

        int terrain = GetConfigOption((int)CONFIG_ASTEROID_EXT);
        if (GetConfigOption((int)CONFIG_EFFECTS) != 0 && cmnField != null && terrain > 0 && terrain < 3)
        {
            if (hasBand)
            {
                pieces.update(position);
            }
            if (hasExclusionBands)
            {
                float fraction = cmnField.near_field_fraction(position, 1000.0f);
                foreach (PieceGroup? group in groups)
                {
                    group.nearFraction = fraction;
                    group.update(position);
                }
            }
        }
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        bool lit = false;
        Vector position = camera.Position;
        if (hasBillboards && GetConfigOption((int)CONFIG_ASTEROID_EXT) > 1 && GetConfigOption((int)CONFIG_EFFECTS) != 0 &&
            billboards.in_range(position))
        {
            set_lights(camera, 100.0f);
            lit = true;
            billboards.draw(camera, exclusions, 2);
        }
        if (GetConfigOption((int)CONFIG_ASTEROIDS) != 0 && GetConfigOption((int)CONFIG_OBJECTS) != 0 && cmnField != null && cmnField.near_field(position))
        {
            if (!lit)
            {
                set_lights(camera, 100.0f);
                lit = true;
            }
            draw_cubes(camera);
            if (maxAlpha < 1.0f)
            {
                lit = false;
            }
        }
        foreach (DynamicAsteroidManager? manager in managers)
        {
            manager.draw(camera, ref lit, this);
        }
    }

    public void set_lights(global::Liberty.Engine.Cameras.IRenderCamera? camera, float distance)
    {
        Vector offset = camera.Orientation.GetK() * distance;
        float fog = 1.0f;
        if (containsFog)
        {
            if (cameraNebula != null && cameraNebulaState != 0)
            {
                nebula = cameraNebula;
                fog = cameraNebula.get_fog_amount();
            }
            else
            {
                nebula = null;
            }
        }
        StarSys_LightObject(offset + camera.Position, 250.0f, camera, nebula, fog, true);

        global::Liberty.Client.RGB color = default;
        byte[] ambient = new byte[3];
        EngineLight.get_ambient(ambient);
        color.r = ambient[0];
        color.g = ambient[1];
        color.b = ambient[2];
        int r = ambientIncrease.r + color.r;
        int g = ambientIncrease.g + color.g;
        int b = ambientIncrease.b + color.b;
        color.r = (byte)(r > 255 ? 255 : r);
        color.g = (byte)(g > 255 ? 255 : g);
        color.b = (byte)(b > 255 ? 255 : b);
        EngineLight.set_ambient(color);
    }

    public void draw_cube(global::Liberty.Engine.Cameras.IRenderCamera? camera, int cube)
    {
        int terrain = GetConfigOption((int)CONFIG_ASTEROID_EXT);
        if (!(hasBand || hasExclusionBands) || terrain == 0 || GetConfigOption((int)CONFIG_EFFECTS) == 0 || terrain >= 3 || !piecesEnabled)
        {
            return;
        }

        EngineCamera engineCamera = (EngineCamera)camera;
        Vector position = camera.Position;
        float znear = camera.ZNear;
        float zfar = camera.ZFar;
        engineCamera.set_clip(znear, cameraMaxZFar);
        if (drawPieces)
        {
            glDisable(GL_LIGHTING);
            glDisable(GL_CULL_FACE);
            glDepthMask(0);
            glDisable(GL_DEPTH_TEST);
            glEnable(GL_BLEND);
            glCamera(camera);
            glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
            uint alphaRef = 0;
            ClientDALib.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaRef);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 5);
            if (cube < pieces.first + pieces.count)
            {
                pieces.draw_piece(position, cube);
            }
            else
            {
                foreach (PieceGroup? group in groups)
                {
                    if (cube >= group.first && cube < group.first + group.count)
                    {
                        group.draw_piece(position, cube);
                        break;
                    }
                }
            }
            glDisable(GL_BLEND);
            glEnable(GL_DEPTH_TEST);
            glDepthMask(1);
            glEnable(GL_CULL_FACE);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaRef);
        }
        engineCamera.set_clip(znear, zfar);
        glCamera(camera);
    }

    private static Matrix3 draw_cubes_frozenOrientation;

    private static Vector draw_cubes_frozenPosition;

    public void draw_cubes(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (cmnField == null || testPlacement)
        {
            return;
        }

        Transform view = camera.InverseTransform;
        float fovx = camera.FovX * MathConstants.Pi / 180.0f;
        float fovy = camera.FovY * MathConstants.Pi / 180.0f;
        float sinx = global::System.MathF.Sin(MathConstants.Pi / 2 - fovx);
        float cosx = global::System.MathF.Cos(MathConstants.Pi / 2 - fovx);
        float siny = global::System.MathF.Sin(MathConstants.Pi / 2 - fovy);
        float cosy = global::System.MathF.Cos(MathConstants.Pi / 2 - fovy);
        Matrix3 orientation = camera.Orientation;
        Vector cameraPosition = camera.Position;

        Vector i, j, k, position;
        if (freezeCubes)
        {
            i = draw_cubes_frozenOrientation.GetI();
            j = draw_cubes_frozenOrientation.GetJ();
            k = draw_cubes_frozenOrientation.GetK();
            position = draw_cubes_frozenPosition;
        }
        else
        {
            draw_cubes_frozenOrientation = orientation;
            draw_cubes_frozenPosition = cameraPosition;
            i = orientation.GetI();
            j = orientation.GetJ();
            k = orientation.GetK();
            position = cameraPosition;
        }

        Vector left = i * -sinx - k * cosx;
        Vector right = i * sinx - k * cosx;
        Vector bottom = j * -siny - k * cosy;
        Vector top = j * siny - k * cosy;

        float reach = cubeSize * 1.25f;
        Vector behind = position + k * reach;
        float tanx = global::System.MathF.Tan(fovx);
        float tany = global::System.MathF.Tan(fovy);
        double dist = fillDist * scale;
        int halfWidth = DoubleToInt(tanx * dist);
        int halfHeight = DoubleToInt(tany * dist);
        Vector closest = cmnField.closest_cube_pos(position + k * (float)cubeSize);
        int minX, maxX, minY, maxY, minZ, maxZ;
        minX = maxX = CubeCoordinate(closest.X);
        minY = maxY = CubeCoordinate(closest.Y);
        minZ = maxZ = CubeCoordinate(closest.Z);
        Vector ahead = -k * (fillDist * scale);
        Vector across = i * (float)halfWidth;
        Vector up = j * (float)halfHeight;
        Vector farCenter = ahead + position;
        global::System.Span<Vector> corners = stackalloc Vector[4]
        {
            farCenter + across + up,
            farCenter + across - up,
            farCenter - across - up,
            farCenter - across + up,
        };
        foreach (Vector corner in corners)
        {
            Vector cube = cmnField.closest_cube_pos(corner);
            Widen(CubeCoordinate(cube.X), ref minX, ref maxX);
            Widen(CubeCoordinate(cube.Y), ref minY, ref maxY);
            Widen(CubeCoordinate(cube.Z), ref minZ, ref maxZ);
        }

        int drawn = 0;
        int visited = 0;
        uint alphaRef = 0;
        ClientDALib.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaRef);
        bool blending = maxAlpha < 1.0f;
        bool translucent = maxAlpha < 1.0f;
        uint zwrite = 0;
        ClientDALib.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, out zwrite);
        if (translucent)
        {
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
            EngineLight.disable_all();
            global::Liberty.Client.RGB white = new global::Liberty.Client.RGB { r = 255, g = 255, b = 255 };
            EngineLight.set_ambient(white);
        }

        global::Liberty.Graphics.Material mat = default;
        mat.Diffuse.X = diffuseColor.X;
        mat.Diffuse.Y = diffuseColor.Y;
        mat.Diffuse.Z = diffuseColor.Z;
        if (GetConfigOption((int)CONFIG_LIGHTING) != 0 && !translucent)
        {
            mat.Ambient.X = ambientColor.X;
            mat.Ambient.Y = ambientColor.Y;
            mat.Ambient.Z = ambientColor.Z;
        }
        else
        {
            mat.Ambient = mat.Diffuse;
        }

        float halfCube = cubeSize * 0.5f;
        float fadeEnd = fillDist * scale + reach;
        float fadeStart = fadeEnd - halfCube;
        uint cameraCube = CmnAsteroid.compute_cube_id(cmnField.closest_cube_pos(cameraPosition));
        bool inside = false;
        bool first = true;
        global::Liberty.Graphics.VertexAcquire vb = default;

        double depth = 0.0;

        for (int x = minX; x <= maxX; x += cubeSize)
        {
            for (int y = minY; y <= maxY; y += cubeSize)
            {
                for (int z = minZ; z <= maxZ; z += cubeSize)
                {
                    Vector center = cmnField.closest_cube_pos(new Vector((float)x, (float)y,
                        (float)z));
                    Vector offset = center - behind;
                    visited++;
                    if (cullCubes)
                    {
                        depth = global::System.Math.Abs(Vector.Dot(offset, -k));
                        if (depth > fadeEnd)
                        {
                            continue;
                        }
                        double inverse = 1.0 / depth;
                        float h = (float)(Vector.Dot(offset, i) * inverse);
                        if (!(global::System.MathF.Abs(h) <= tanx))
                        {
                            if (h > 0.0f)
                            {
                                if (Vector.Dot(left, offset) < 0.0f)
                                {
                                    continue;
                                }
                            }
                            else if (Vector.Dot(right, offset) < 0.0f)
                            {
                                continue;
                            }
                        }
                        float v = (float)(Vector.Dot(offset, j) * inverse);
                        if (!(global::System.MathF.Abs(v) <= tany))
                        {
                            if (v > 0.0f)
                            {
                                if (Vector.Dot(bottom, offset) < 0.0f)
                                {
                                    continue;
                                }
                            }
                            else if (Vector.Dot(top, offset) < 0.0f)
                            {
                                continue;
                            }
                        }
                    }
                    if (!(zone.get_immersion(center) > 0.001f))
                    {
                        continue;
                    }
                    bool allowed = true;
                    float frequency = emptyFreq;
                    if (exclusions != null)
                    {
                        float value = -1.0f;
                        allowed = !exclusions.is_excluded(center, (Exclusion.ExcludeObjectType)0, ref value);
                        if (allowed && value >= 0.0f)
                        {
                            frequency = value;
                        }
                    }
                    uint id = CmnAsteroid.compute_cube_id(center);
                    if (id == 0 || !allowed)
                    {
                        continue;
                    }
                    if (id == cameraCube)
                    {
                        inside = true;
                    }
                    orientation = Matrix3.Identity;
                    if (!CmnAsteroid.compute_cube_orientation(id, ref orientation, cmnField.get_axis_rotations(), frequency))
                    {
                        continue;
                    }

                    if (first)
                    {
                        first = false;
                        if (FillVertexBuffer(desc, ref vb) < global::Liberty.Graphics.GraphicsResult.Ok)
                        {
                            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp",
                                1349, "Vertex buffer copy in asteroid field failed");
                            return;
                        }
                        if (material != null)
                        {
                            material.Apply(null);
                        }
                        set_render_states(ClientDALib.Pipeline, no_vertex_color_states);
                        SetLitStates(maxAlpha < 1.0);
                    }

                    SetWorldTransform(view, new Transform(orientation, center));

                    if (fadeStart < depth)
                    {
                        float alpha = (float)((fadeEnd - depth) / halfCube * maxAlpha);
                        if (alpha > maxAlpha)
                        {
                            alpha = maxAlpha;
                        }
                        else if (alpha < 0.0f)
                        {
                            alpha = 0.0f;
                        }
                        mat.Diffuse.W = alpha;
                        if (mat.Diffuse.W <= 0.001f)
                        {
                            continue;
                        }
                    }
                    else
                    {
                        mat.Diffuse.W = maxAlpha;
                    }

                    if (fadeCubes)
                    {
                        if (1.0 > mat.Diffuse.W)
                        {
                            if (!blending)
                            {
                                SetLitStates(true);
                                blending = true;
                            }
                        }
                        else
                        {
                            SetLitStates(false);
                            blending = false;
                        }
                    }
                    ClientDALib.Pipeline.SetMaterial(mat);
                    if (!noDrawCubes)
                    {
                        ClientDALib.Pipeline.DrawIndexedVertexBuffer(primitiveType, vb.VertexBuffer, vb.Offset, (uint)desc.VertexCount,
                            indices, indexCount);
                    }
                    drawn++;
                }
            }
        }

        if (!inside && cameraCube != 0)
        {
            Vector center = cmnField.closest_cube_pos(cameraPosition);
            bool allowed = zone.get_immersion(center) > 0.001f;
            float frequency = emptyFreq;
            if (allowed && exclusions != null)
            {
                float value = -1.0f;
                allowed = !exclusions.is_excluded(center, (Exclusion.ExcludeObjectType)0, ref value);
                if (allowed && value >= 0.0f)
                {
                    frequency = value;
                }
            }
            orientation = Matrix3.Identity;
            if (allowed && CmnAsteroid.compute_cube_orientation(cameraCube, ref orientation, cmnField.get_axis_rotations(), frequency))
            {
                if (first)
                {
                    if (FillVertexBuffer(desc, ref vb) < global::Liberty.Graphics.GraphicsResult.Ok)
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp",
                            1433, "Vertex buffer copy in asteroid field failed");
                        return;
                    }
                    if (material != null)
                    {
                        material.Apply(null);
                    }
                    set_render_states(ClientDALib.Pipeline, no_vertex_color_states);
                    SetLitStates(maxAlpha < 1.0);
                }

                SetWorldTransform(view, new Transform(orientation, center));

                mat.Diffuse.W = maxAlpha;
                if (fadeCubes)
                {
                    if (1.0 > mat.Diffuse.W)
                    {
                        if (!blending)
                        {
                            SetLitStates(true);
                        }
                    }
                    else
                    {
                        SetLitStates(false);
                    }
                }
                ClientDALib.Pipeline.SetMaterial(mat);
                if (!noDrawCubes)
                {
                    ClientDALib.Pipeline.DrawIndexedVertexBuffer(primitiveType, vb.VertexBuffer, vb.Offset, (uint)desc.VertexCount,
                        indices, indexCount);
                }
                drawn++;
            }
        }
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaRef);
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, zwrite);
        cubesDrawn += drawn;
        cubesVisited += visited;
        trianglesDrawn += (int)(indexCount / 3 * (uint)drawn);
    }

    public int get_cube_count()
    {
        return groupPieces + pieces.count;
    }

    public Vector get_piece_pos(int piece)
    {
        if (piece < pieces.count && piece >= 0)
        {
            return pieces.get_piece_pos(piece);
        }
        foreach (PieceGroup? group in groups)
        {
            if (piece >= group.first && piece < group.first + group.count)
            {
                return group.get_piece_pos(piece);
            }
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 1495,
            "bad piece number supplied to get_piece_pos in asteroid field");
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public float get_piece_radius(int piece)
    {
        if (piece < pieces.count && piece >= 0)
        {
            return pieces.get_piece_radius(piece);
        }
        foreach (PieceGroup? group in groups)
        {
            if (piece >= group.first && piece < group.first + group.count)
            {
                return group.get_piece_radius(piece);
            }
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 1512,
            "bad piece number supplied to get_piece_radius in asteroid field");
        return 1.0f;
    }

    public void set_detail(float value)
    {
        scale = (1.0f - value) * 0.65f + value;
        if (loaded && cmnField != null)
        {
            cmnField.set_fill_dist(FloatToInt(fillDist * scale));
            if (hasBillboards)
            {
                float closest = fillDist * scale;
                billboards.set_range(closest, cubeSize * 1.25f + closest);
                billboards.set_intensity(value);
            }
            if (exclusions != null)
            {
                exclusions.set_max_cliasteroid_exclusion_distance(fillDist * scale * 1.25f);
            }
            foreach (DynamicAsteroidManager? manager in managers)
            {
                manager.set_detail(value);
            }
        }
    }
}

public static partial class CliAsteroid
{
    public partial class AsteroidCube
    {
        public AsteroidCube()
        {
            id = 0;
            cubeSize = 250;
        }

        protected virtual void Destruct()
        {
            foreach (ref StdPair<uint, GameObject?> asteroid in asteroids)
            {
                asteroid.second.set_vanished(true);
            }
            asteroids.clear();
        }

        public void Delete() => Destruct();

        public void update(CmnAsteroid.asteroid_marker? marker)
        {
            StdMap<uint, GameObject?>.Iterator it = asteroids.find(marker.id);
            if (marker.active)
            {
                if (it == asteroids.end())
                {
                    MedAsteroid asteroid = new MedAsteroid();
                    asteroids.emplace(marker.id, asteroid);
                    asteroid.find_cobject(marker.@object);
                    asteroid.on_created();
                    asteroid.mine = marker.instantKill;
                    ObjDB_Add(asteroid, false);
                }
                else
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 1577,
                        "asteroid cube told to create asteroid that already exists");
                }
            }
            else if (it != asteroids.end())
            {
                it.Value.second.set_vanished(true);
                asteroids.erase(it);
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 1587,
                    "asteroid cube told to delete asteroid that does not exist");
            }
        }
    }
}

public static partial class CliAsteroid
{
    public partial class MedAsteroid
    {
        public override bool find_cobject(uint id)
        {
            ((CBase)this).cobject(CObject.Find(id, CObject.Class.CASTEROID_OBJECT));
            if (CBase_state.cobj != null)
            {
                ((CBase)this).advise(true);
            }
            return CBase_state.cobj != null;
        }

        public override void hit_by_object(CollisionInfo info, ushort sub_obj, GameObject? other, ushort other_sub_obj)
        {
            if (mine && CShip.cast(other) != null)
            {
                explode(info.position);
            }
            else
            {
                base.hit_by_object(info, sub_obj, other, other_sub_obj);
            }
        }

        public override void hit_object(CollisionInfo info, ushort sub_obj, GameObject? other, ushort other_sub_obj)
        {
            if (mine)
            {
                if (other.get_id() != 0 && (SinglePlayer() || other.owner_player() == clientID))
                {
                    SSPBadLandsObjCollisionInfo hit = default;
                    hit.unknown00 = get_id();
                    hit.unknown04 = other.get_id();
                    hit.unknown08 = other_sub_obj;
                    Globals.g_pServer.SPBadLandsObjCollision(hit, clientID);
                }
            }
            else
            {
                base.hit_object(info, sub_obj, other, other_sub_obj);
            }
        }

        public override void explode(in Vector position)
        {
            if (actions.get_action_count() != 0)
            {
                return;
            }
            if (explosion == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 1647,
                    "asteroid_mine told to explode but has no explosion archetype");
                return;
            }
            if (explosion.process != 2)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 1652,
                    "Explosion process for asteroid should be set to none");
                return;
            }
            actions.add(Explosion_CreateAction(explosion, this,
                !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in position) ? position : get_position()));
        }
    }
}

public static partial class CliAsteroid
{
    public partial class DynamicAsteroid
    {
        public override int get_type(ref uint type)
        {
            type = OBJ_ASTEROID;
            return 0;
        }

        public override void make_cobject(Archetype.Root? arch)
        {
            create_cobject(CObject.Class.CDYNAMICASTEROID_OBJECT, arch);
            CBase_state.cobj.open(arch);
            archId = arch.get_id();
        }

        public void place(in Vector position, float velocity, float angularVelocity)
        {
            Matrix3 orientation = Matrix3.Identity;
            PhySys.BeamR(CBase_state.cobj, position, orientation, true);

            float x = (float)(frand() * 2.0 - 1.0);
            float y = (float)(frand() * 2.0 - 1.0);
            float z = (float)(frand() * 2.0 - 1.0);
            Vector direction = default;
            direction.X = x > 0.0f ? x * x : -(x * x);
            direction.Y = y > 0.0f ? y * y : -(y * y);
            direction.Z = z > 0.0f ? z * z : -(z * z);
            direction *= velocity;
            Vector current = PhySys.GetVelocity(CBase_state.cobj);
            PhySys.AddToVelocity(CBase_state.cobj, direction - current);

            Vector spin = PhySys.GetAngularVelocityOS(CBase_state.cobj);
            float r = (float)frand();
            float s = (float)frand();
            Vector target = default;
            target.X = s * angularVelocity * 2.0f - angularVelocity;
            target.Y = r * angularVelocity * 2.0f - angularVelocity;
            target.Z = CRuntime.rand() * angularVelocity * (2.0f / 32768) - angularVelocity;
            PhySys.AddToAngularVelocityOS(CBase_state.cobj, target - spin);

            set_strength(0.0f);
        }

        public override void collide(CollisionInfo info, ushort sub_obj, GameObject? other, ushort other_sub_obj)
        {
            other.hit_by_object(info, other_sub_obj, this, SUBOBJ_ID_NONE);
            if (!alive)
            {
                return;
            }
            CProjectile? projectile = CProjectile.cast(other);
            if (projectile == null)
            {
                return;
            }
            explode(info.position);
            if (projectile.owner != playerShip || manager == null)
            {
                return;
            }
            Universe.IZone? lootZone = manager.field.get_lootable_zone(manager.cameraPosition);
            if (lootZone == null)
            {
                return;
            }
            CmnAsteroid.LootableZone? loot = lootZone.get_lootable();
            if (loot != null && frand() < 1.0f / loot.dynamicLootDifficulty)
            {
                float min = (float)loot.dynamicLootCountMin;
                float range = loot.dynamicLootCountMax - min;
                float scale = manager.inverse;
                int count = FloatToInt(CRuntime.rand() * scale * range * (1.0f / 32768) + min + 0.5f);
                Globals.g_pServer.MineAsteroid(StarSys_GetSystem(), get_position(), loot.dynamicLootContainer.id,
                    loot.dynamicLootCommodity.id, (uint)count, clientID);
            }
        }

        public override void explode(in Vector position)
        {
            alive = false;
            set_collisions(false);
            effects.remove(effect);
            Vector pos = !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in position) ? position : get_position();
            if (explosion != null)
            {
                if (explosion.process != 2)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 1753,
                        "Explosion process for dynamic asteroid should be set to NONE");
                    return;
                }
                actions.add(Explosion_CreateAction(explosion, this, pos));
            }
        }

        public void start_effect(Archetype.Root? arch)
        {
            if (effect.alive())
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 1764,
                    "dynamic asteroid effect already created");
                effects.remove(effect);
            }
            Archetype_Client.CliDynamicAsteroid? cli = (Archetype_Client.CliDynamicAsteroid?)arch.cliObj;
            if (cli != null && cli.hasParticleEffect)
            {
                Transform transform = Transform.Identity;
                basicEffectFactory.create(cli.particleEffect, this, get_index(), transform, effect);
            }
        }
    }
}

public partial class DynamicAsteroidManager
{
    public DynamicAsteroidManager(CmnAsteroid.CAsteroidField? cmnField)
    {
        field = cmnField;
        diffuse = new Vector(1.0f, 1.0f, 1.0f);
        ambient = new Vector(1.0f, 1.0f, 1.0f);
        colorShift = new Vector(1.0f, 1.0f, 1.0f);
        maxVelocity = 50.0f;
        maxAngularVelocity = 5.0f;
        count = 10;
        placementRadius = 150.0f;
        placementOffset = 75.0f;
        arch = null;
        asteroids = null;
        active = false;
        visible = false;
        zone = null;
        material = null;
        buffers = null;
        density = 1.0f;
        if (field == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/space/CliAsteroid.cpp", 1795,
                "NULL common field passed to dynamic asteroid manager");
        }
    }

    protected virtual void Destruct()
    {
        if (arch != null)
        {
            arch.Release();
        }
        if (asteroids != null)
        {
            release_asteroids();
        }
        asteroids = null;
        if (material != null)
        {
            material = null;
        }
        buffers?.Delete();
    }

    public void Delete() => Destruct();

    public void load(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("asteroid"))
            {
                string? name = ini.get_value_string(0);
                arch = Archetype.GetDynamicAsteroid(Archetype.GetDynamicAsteroidID(new ID_String(name)));
                if (arch == null)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: dynamic asteroid archetype (%s) not found",
                        "Lancer/space/CliAsteroid.cpp", 1830, name);
                }
                else
                {
                    arch.load();
                    if (arch.cliObj != null)
                    {
                        arch.cliObj.load(false);
                    }
                }
            }
            else if (ini.is_value("count"))
            {
                count = FloatToInt(ini.get_value_float(0));
            }
            else if (ini.is_value("placement_radius"))
            {
                placementRadius = ini.get_value_float(0);
                placementOffset = (float)(placementRadius * 0.7);
            }
            else if (ini.is_value("max_velocity"))
            {
                maxVelocity = ini.get_value_float(0);
            }
            else if (ini.is_value("max_angular_velocity"))
            {
                maxAngularVelocity = ini.get_value_float(0);
            }
            else if (ini.is_value("color_shift"))
            {
                float z = ini.get_value_float(2);
                float y = ini.get_value_float(1);
                float x = ini.get_value_float(0);
                colorShift = new Vector(x, y, z);
            }
        }

        release_asteroids();
        asteroids = null;
        make_asteroids();

        if (material != null)
        {
            material = null;
        }
        buffers?.Delete();
        buffers = null;
        vertexCount = 0;
        indexCount = 0;
        if (arch != null)
        {
            using ComPtr<global::Liberty.Rendering.Meshes.IMesh> mesh = new();
            using ComPtr<global::Liberty.Rendering.Meshes.IRenderableMesh> renderable = new();
            int index = arch.engineIndex;
            if (QueryArchetype(index, "IMesh", mesh) < global::Liberty.Files.FileSystems.GenResult.Ok)
            {
                return;
            }
            mesh.ptr.LockFaceGroup(0);
            if (material == null)
            {
                mesh.ptr.GetFaceGroupMaterial(out material);
            }
            mesh.ptr.GetFaceGroupPrimitiveType(out primitiveType);
            mesh.ptr.UnlockFaceGroup();
            ClientDALib.Renderer.SetArchetypeLod(index, 0);

            if (QueryArchetype(index, "IRenderableMesh", renderable) < global::Liberty.Files.FileSystems.GenResult.Ok)
            {
                return;
            }
            buffers = new ManagerBuffers();
            buffers.vertexCount = (uint)renderable.ptr.VertexCount;
            buffers.vertices = new FieldVertex[buffers.vertexCount];
            vertexCount += (int)buffers.vertexCount;
            renderable.ptr.CopyVertices(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(buffers.vertices)),
                FIELD_VERTEX_FORMAT, 0, (int)buffers.vertexCount);
            buffers.indexCount = (uint)renderable.ptr.IndexCount;
            buffers.indices = new ushort[buffers.indexCount];
            renderable.ptr.CopyIndices(global::System.MemoryExtensions.AsSpan(buffers.indices, 0, (int)buffers.indexCount), (int)buffers.indexCount);
            indexCount += (int)buffers.indexCount;
        }

        if (buffers == null)
        {
            return;
        }
        SetVertexDesc(desc, buffers.vertices, (ushort)vertexCount);
    }

    public void release_asteroids()
    {
        if (asteroids != null)
        {
            for (int i = 0; i < made; i++)
            {
                if (asteroids[i] != null)
                {
                    release_asteroid(i);
                }
            }
        }
    }

    public void update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt, Exclusion.AsteroidExclusionZoneMgr? exclusions)
    {
        if (GetConfigOption((int)CONFIG_DYN_ASTEROIDS) == 0)
        {
            if (asteroids != null)
            {
                release_asteroids();
                asteroids = null;
            }
            return;
        }

        if (asteroids == null)
        {
            make_asteroids();
        }

        Vector center = camera.Position + camera.Orientation.GetK() * -placementOffset;

        CShip? ship = CShip.cast(Space_GetPlayer());
        if (ship != null && ship.is_using_tradelane())
        {
            active = false;
        }
        else if (buffers == null || (zone != null && !(zone.get_immersion(center) > 0.001f)))
        {
            active = false;
        }
        else
        {
            active = true;
        }
        if (active && exclusions != null)
        {
            active = !exclusions.is_excluded(center, (Exclusion.ExcludeObjectType)3, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>());
        }

        float radiusSq = placementRadius * placementRadius;
        double outerSq = 1.05f * radiusSq;
        double fadeSq = radiusSq * fadeRange;
        double innerSq = outerSq - fadeSq;
        visible = false;

        for (int i = 0; i < made; i++)
        {
            CliAsteroid.DynamicAsteroid? asteroid = asteroids[i];
            if (asteroid != null && asteroid.validPos)
            {
                float distSq = (asteroid.get_position() - center).MagnitudeSquared();
                if (distSq > outerSq)
                {
                    asteroid.validPos = false;
                }
                else
                {
                    if (asteroid.alive)
                    {
                        float alpha = 1.0f;
                        if (distSq > innerSq)
                        {
                            alpha = (float)((outerSq - distSq) / fadeSq);
                        }
                        asteroid.alpha = alpha;
                        if (alpha > 0.005f)
                        {
                            visible = true;
                        }
                    }
                    continue;
                }
            }

            if (active)
            {
                if (asteroids[i] == null)
                {
                    asteroids[i] = create_asteroid();
                }
                asteroid = asteroids[i];
                if (asteroid == null)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 2020,
                        "dynamic asteroid not created");
                }
                if (asteroid.validPos)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 2024,
                        "dynamic asteroid should be flagged as !valid_pos");
                }

                Vector position = center + random_on_unit_sphere() * placementRadius;
                asteroid.effects.remove(asteroid.effect);
                asteroid.set_collisions(false);
                asteroid.place(position, maxVelocity, maxAngularVelocity);
                asteroid.set_collisions(true);
                asteroid.start_effect(arch);
                asteroid.validPos = true;
                asteroid.alive = true;
                asteroid.alpha = (float)((outerSq - radiusSq) / fadeSq);
                visible = true;
            }
            else if (asteroid != null)
            {
                release_asteroid(i);
            }
        }
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ref bool lit, AsteroidField? owner)
    {
        if (GetConfigOption((int)CONFIG_DYN_ASTEROIDS) == 0 || asteroids == null || camera == null)
        {
            return;
        }
        cameraPosition = camera.Position;
        if (!visible)
        {
            return;
        }

        global::Liberty.Graphics.VertexAcquire vb = default;
        if (FillVertexBuffer(desc, ref vb) < global::Liberty.Graphics.GraphicsResult.Ok)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/CliAsteroid.cpp", 2065,
                "could not lock the vertex buffer for dynamic asteroids");
            return;
        }

        if (material != null)
        {
            material.Apply(null);
        }
        set_render_states(ClientDALib.Pipeline, lit_opaque_states);
        uint alphaRef = 0;
        ClientDALib.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaRef);
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 5);

        bool translucent = false;
        global::Liberty.Graphics.Material mat = default;
        mat.Diffuse.X = diffuse.X;
        mat.Diffuse.Y = diffuse.Y;
        mat.Diffuse.Z = diffuse.Z;
        if (GetConfigOption((int)CONFIG_LIGHTING) != 0)
        {
            mat.Ambient.X = ambient.X;
            mat.Ambient.Y = ambient.Y;
            mat.Ambient.Z = ambient.Z;
        }
        else
        {
            mat.Ambient = mat.Diffuse;
        }

        Transform view = camera.InverseTransform;
        for (int i = 0; i < made; i++)
        {
            CliAsteroid.DynamicAsteroid? asteroid = asteroids[i];
            if (asteroid == null || !asteroid.alive || asteroid.alpha <= 0.005f)
            {
                continue;
            }

            if (!lit)
            {
                owner.set_lights(camera, 100.0f);
                lit = true;
            }

            SetWorldTransform(view, asteroid.get_transform());

            mat.Diffuse.W = asteroid.alpha;
            if (1.0 > mat.Diffuse.W)
            {
                if (!translucent)
                {
                    SetLitStates(true);
                    translucent = true;
                }
            }
            else
            {
                SetLitStates(false);
                translucent = false;
            }
            ClientDALib.Pipeline.SetMaterial(mat);
            ClientDALib.Pipeline.DrawIndexedVertexBuffer(primitiveType, vb.VertexBuffer, vb.Offset, (uint)desc.VertexCount,
                buffers.indices, buffers.indexCount);
            asteroid.set_strength(mat.Diffuse.W);
            asteroid.effects.purge();
        }
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaRef);
        set_render_states(ClientDALib.Pipeline, lit_opaque_states);
    }

    public CliAsteroid.DynamicAsteroid? create_asteroid()
    {
        CliAsteroid.DynamicAsteroid asteroid = new CliAsteroid.DynamicAsteroid(this);
        asteroid.make_cobject(arch);
        CDynamicAsteroid.CreateParms parms = new();
        parms.velocity = new Vector(0.0f, 0.0f, 0.0f);
        parms.angularVelocity = new Vector(0.0f, 0.0f, 0.0f);
        parms.system = StarSys_GetSystem();
        CDynamicAsteroid.cast(asteroid).init(parms);
        asteroid.set_collisions(false);
        asteroid.on_created();
        ObjDB_Add(asteroid, false);
        asteroid.alive = false;
        asteroid.validPos = false;
        return asteroid;
    }
}

public static partial class Globals
{
    public static global::Liberty.Files.FileSystems.GenResult QueryArchetype<T>(int index, string? iid, global::Liberty.Game.Runtime.ComPtr<T> @out) where T : class
    {
        @out.ptr = ClientDALib.Renderer.QueryArchetype(index, typeof(T)) as T;
        return @out.ptr != null ? global::Liberty.Files.FileSystems.GenResult.Ok : global::Liberty.Files.FileSystems.GenResult.Generic;
    }

    public static bool CliAsteroid_CreateField(string? file, string? zoneName)
    {
        Universe.IZone? zone = Universe.get_non_const_zone(StarSys_GetSystem(), zoneName);
        if (zone == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: AsteroidField (%s) linked to missing Zone (%s)",
                "Lancer/space/CliAsteroid.cpp", 402, file, zoneName);
            return false;
        }
        ZoneShape shape = zone.get_shape();
        if (shape != ZS_SPHERE && shape != ZS_ELLIPSOID)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                "%s(%d) : *** WARNING: Asteroid field (%s) hooked up to zone (%s) which is not a valid shape", "Lancer/space/CliAsteroid.cpp", 409,
                file, zoneName);
        }
        AsteroidField field = new AsteroidField();
        fields.push_back(field);
        field.set_zone(zone);
        field.set_detail(detail);
        field.load(file);
        return true;
    }

    public static bool CliAsteroid_DestroyFields()
    {
        foreach (AsteroidField? field in fields)
        {
            field.Delete();
        }
        fields.clear();
        return true;
    }

    public static void CliAsteroid_Update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
    {
        if (GetConfigOption((int)CONFIG_ASTEROIDS) != 0)
        {
            foreach (AsteroidField? field in fields)
            {
                field.update(camera, dt);
            }
        }
    }

    public static void CliAsteroid_Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (GetConfigOption((int)CONFIG_ASTEROIDS) != 0)
        {
            trianglesDrawn = 0;
            cubesVisited = 0;
            cubesDrawn = 0;
            foreach (AsteroidField? field in fields)
            {
                field.draw(camera);
            }
        }
    }

    public static int CliAsteroid_GetFieldCount()
    {
        return fields.size();
    }

    public static StdList<AsteroidField?> Asteroid_GetFields()
    {
        return fields;
    }
}

internal static partial class CliAsteroid_cpp
{
    internal const uint FIELD_VERTEX_FORMAT = 594;
    internal static StdList<AsteroidField?> fields = new();
    internal static float detail = 1.0f;
    internal static float exclusionInterval = 0.5f;
    internal static float fadeRange = 0.35f;
    internal static bool drawPieces = true;
    internal static bool cullCubes = true;
    internal static bool fadeCubes = true;
    internal static bool freezeCubes = false;
    internal static bool noDrawCubes = false;
    internal static int cubesDrawn;
    internal static int cubesVisited;
    internal static int trianglesDrawn;

    internal static void SetVertexDesc(global::Liberty.Graphics.VertexBufferDescription? desc, FieldVertex[]? vertices, ushort count)
    {
        int stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<FieldVertex>();
        desc.Flags = global::Liberty.Graphics.VertexBufferDescription.ArrayOfStructures;
        desc.Positions = new global::Liberty.Graphics.VertexItem(vertices.Length != 0 ? global::Liberty.Graphics.VertexItem.Bytes(vertices, 0) : default,
            12, stride, default, count);
        desc.Normals = new global::Liberty.Graphics.VertexItem(vertices.Length != 0 ? global::Liberty.Graphics.VertexItem.Bytes(vertices, 12) : default,
            12, stride, default, count);
        desc.Colors = new global::Liberty.Graphics.VertexItem(vertices.Length != 0 ? global::Liberty.Graphics.VertexItem.Bytes(vertices, 24) : default,
            sizeof(uint), stride, default, count);
        for (int i = 0; i < 2; i++)
        {
            desc.MapCoordinates[i] = new global::Liberty.Graphics.VertexItem(
                vertices.Length != 0 ? global::Liberty.Graphics.VertexItem.Bytes(vertices, 28 + 8 * i) : default,
                global::System.Runtime.CompilerServices.Unsafe.SizeOf<FieldUV>(), stride, default, count);
        }
        desc.Format = FIELD_VERTEX_FORMAT;
        desc.VertexCount = count;
    }

    internal static global::Liberty.Graphics.GraphicsResult FillVertexBuffer(global::Liberty.Graphics.VertexBufferDescription? vertices,
        ref global::Liberty.Graphics.VertexAcquire vb)
    {
        global::Liberty.Graphics.GraphicsResult result = ClientDALib.Pipeline.AcquireVertexBuffer(vertices.Format, (uint)vertices.VertexCount, out vb);
        if (result >= global::Liberty.Graphics.GraphicsResult.Ok)
        {
            vertices.Copy(vb.Locked<byte>(vertices.VertexCount * global::Liberty.Graphics.VertexFormat.Size(vb.VertexFormat)), vb.VertexFormat, 0,
                vertices.VertexCount);
            ClientDALib.Pipeline.ReleaseVertexBuffer(vb.VertexBuffer);
        }
        return result;
    }

    internal static void SetWorldTransform(in Transform view, in Transform world)
    {
        uint viewspaceLights = 1;
        if (ClientDALib.Pipeline.GetPipelineState(global::Liberty.Graphics.PipelineState.ViewSpaceLights, out uint value) ==
            global::Liberty.Graphics.GraphicsResult.Ok)
        {
            viewspaceLights = value;
        }
        if (viewspaceLights != 0)
        {
            Transform modelview = view * world;
            global::Liberty.Rendering.PipelineExtensions.SetModelView(ClientDALib.Pipeline!, modelview);
        }
        else
        {
            global::Liberty.Rendering.PipelineExtensions.SetWorld(ClientDALib.Pipeline!, world);
            global::Liberty.Rendering.PipelineExtensions.SetView(ClientDALib.Pipeline!, view);
        }
    }

    internal static void SetLitStates(bool translucent)
    {
        if (translucent)
        {
            set_render_states(ClientDALib.Pipeline, lit_translucent_states);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 5);
        }
        else
        {
            set_render_states(ClientDALib.Pipeline, lit_opaque_states);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 127);
        }
    }

    internal static void CliAsteroid_SetDetail(float value)
    {
        detail = value;
        Space_SetCameraCut();
        foreach (AsteroidField? field in fields)
        {
            field.set_detail(value);
        }
    }

    internal static PerfOptions.Registrar asteroidsOption;

    internal static int CubeCoordinate(float v)
    {
        return FloatToInt(v > 0.0f ? v + 0.1f : v - 0.1f);
    }

    internal static void Widen(int value, ref int low, ref int high)
    {
        if (value < low)
        {
            low = value;
        }
        else if (value > high)
        {
            high = value;
        }
    }
}
