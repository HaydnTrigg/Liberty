using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class AsteroidField
{
    public void SetZone(Universe.Zone? zone)
    {
        Zone = zone;
        if (CommonField != null)
        {
            CommonField.SetZone(zone);
        }
    }

    public bool TestPlacement;
    public CommonAsteroids.AsteroidField? CommonField;
    public SortedDictionary<uint, ClientAsteroid.AsteroidCube> Cubes = [];
    public Universe.Zone? Zone;
    internal Universe.Zone RequiredZone => Zone ?? throw new InvalidOperationException("The asteroid field has no zone.");
    public int CubeSize;
    public int FillDistance;
    public float EmptyCubeFrequency;
    public bool Loaded;
    public global::Liberty.Graphics.VertexBufferDescription VertexDescription = new();
    public global::Liberty.Rendering.Materials.IMaterial? Material;
    public FieldVertex[]? Vertices;
    public ushort[]? Indices;
    public uint IndexCount;
    public global::Liberty.Files.PrimitiveType PrimitiveType;
    public Vector DiffuseColor;
    public Vector AmbientColor;
    public float MaxAlpha;
    public global::Liberty.Client.Common.Rgb AmbientIncrease;
    public bool ContainsFog;
    public INebula? Nebula;
    public float ExclusionTimer;
    public Exclusion.AsteroidExclusionZoneManager? Exclusions;
    public ShapeMap Shapes = new();
    public bool HasBand;
    public PieceGroup Band = new();
    public bool HasExclusionBands;
    public List<PieceGroup> ExclusionBands = [];
    public int ExclusionBandPieceCount;
    public bool HasBillboards;
    public AsteroidBillboards Billboards = new();
    public bool NebulaLookupPending;
    public List<DynamicAsteroidManager> Managers = [];
    public float DetailScale;
    public bool PiecesEnabled;

    internal static float s_exclusionInterval = 0.5f;

    internal static bool s_drawPieces = true;
    internal static bool s_cullCubes = true;
    internal static bool s_fadeCubes = true;
    internal static bool s_freezeCubes = false;
    internal static bool s_noDrawCubes = false;

    internal static int CubeCoordinate(float coordinate)
    {
        return FloatToInt(coordinate > 0.0f ? coordinate + 0.1f : coordinate - 0.1f);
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

    public AsteroidField()
    {
        DiffuseColor = new Vector(1.0f, 1.0f, 1.0f);
        AmbientColor = new Vector(1.0f, 1.0f, 1.0f);
        CommonField = CommonAsteroids.CreateAsteroidField(CurrentSystem.GetId());
        if (CommonField != null)
        {
            CommonField.AddReference();
        }
        else
        {
            GameLog.Error("no common asteroid field created for the client asteroid field");
        }
        CubeSize = 400;
        FillDistance = 1200;
        MaxAlpha = 1.0f;
        DetailScale = 1.0f;
        Loaded = false;
        ContainsFog = false;
        EmptyCubeFrequency = 0.0f;
        AmbientIncrease.R = 0;
        AmbientIncrease.G = 0;
        AmbientIncrease.B = 0;
        Exclusions = null;
        Material = null;
        Vertices = null;
        Indices = null;
        IndexCount = 0;
        Nebula = null;
        ExclusionTimer = 100.0f;
        ExclusionBandPieceCount = 0;
        Zone = null;
        HasBand = false;
        HasExclusionBands = false;
        HasBillboards = false;
        PiecesEnabled = true;
        NebulaLookupPending = true;
    }

    protected virtual void Destruct()
    {
        if (CommonField != null)
        {
            CommonField.Release();
            CommonField = null;
        }
        if (Material != null)
        {
            Material = null;
        }
        Vertices = null;
        Indices = null;
        Shapes.Unload();
        foreach (PieceGroup? group in ExclusionBands)
        {
            group.Delete();
        }
        ExclusionBands.Clear();
        foreach (DynamicAsteroidManager? manager in Managers)
        {
            manager.Delete();
        }
        Managers.Clear();
        Exclusions = null;

        Billboards.Delete();
        Band.Delete();
        foreach (ClientAsteroid.AsteroidCube cube in Cubes.Values.Reverse())
        {
            cube.Delete();
        }
    }

    public void Delete() => Destruct();

    public void Load(string? file)
    {
        IniFileReader ini = new();
        string path = "";
        GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);
        CubeSize = 250;
        EmptyCubeFrequency = 0.0f;
        int lod = 0;
        MaxAlpha = 1.0f;
        HasBand = false;
        HasBillboards = false;
        HasExclusionBands = false;
        TestPlacement = false;
        if (Zone == null)
        {
            GameLog.Error($"Asteroid field ({file}) must be hooked up to a zone");
        }
        foreach (PieceGroup? group in ExclusionBands)
        {
            group.Delete();
        }
        ExclusionBands.Clear();
        foreach (DynamicAsteroidManager? manager in Managers)
        {
            manager.Delete();
        }
        Managers.Clear();

        if (ini.Open(path))
        {
            Loaded = true;
            IniFileReader.State fileStart = new();
            ini.GetState(fileStart);
            while (ini.ReadHeader())
            {
                if (ini.IsHeader("TexturePanels"))
                {
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("file"))
                        {
                            Shapes.Load(GamePaths.GetFullFileName(ini.GetValueString()), null);
                        }
                    }
                }
                else if (ini.IsHeader("Field"))
                {
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("cube_size"))
                        {
                            CubeSize = FloatToInt(ini.GetValueFloat(0));
                        }
                        else if (ini.IsValue("fill_dist"))
                        {
                            FillDistance = FloatToInt(ini.GetValueFloat(0));
                        }
                        else if (ini.IsValue("LOD"))
                        {
                            lod = FloatToInt(ini.GetValueFloat(0));
                        }
                        else if (ini.IsValue("tint_field"))
                        {
                            float blue = ini.GetValueFloat(2);
                            float green = ini.GetValueFloat(1);
                            float red = ini.GetValueFloat(0);
                            Vector color = new Vector(red, green, blue);
                            AmbientColor = DiffuseColor = color / 255.0f;
                        }
                        else if (ini.IsValue("diffuse_color"))
                        {
                            float blue = ini.GetValueFloat(2);
                            float green = ini.GetValueFloat(1);
                            float red = ini.GetValueFloat(0);
                            Vector color = new Vector(red, green, blue);
                            DiffuseColor = color / 255.0f;
                        }
                        else if (ini.IsValue("ambient_color"))
                        {
                            float blue = ini.GetValueFloat(2);
                            float green = ini.GetValueFloat(1);
                            float red = ini.GetValueFloat(0);
                            Vector color = new Vector(red, green, blue);
                            AmbientColor = color / 255.0f;
                        }
                        else if (ini.IsValue("ambient_increase"))
                        {
                            AmbientIncrease.R = (byte)FloatToInt(ini.GetValueFloat(0));
                            AmbientIncrease.G = (byte)FloatToInt(ini.GetValueFloat(1));
                            AmbientIncrease.B = (byte)FloatToInt(ini.GetValueFloat(2));
                        }
                        else if (ini.IsValue("empty_cube_frequency"))
                        {
                            EmptyCubeFrequency = ini.GetValueFloat(0);
                        }
                        else if (ini.IsValue("max_alpha"))
                        {
                            MaxAlpha = ini.GetValueFloat(0);
                        }
                        else if (ini.IsValue("test_asteroid_placement"))
                        {
                            TestPlacement = true;
                        }
                        else if (ini.IsValue("contains_fog_zone"))
                        {
                            ContainsFog = true;
                        }
                    }
                }
                else if (ini.IsHeader("Band"))
                {
                    HasBand = true;
                    Band.Load(ini, Shapes);
                    Band.SetLighting(DiffuseColor, AmbientColor);
                    Band.SetColor(new Vector(AmbientIncrease.R / 255.0f, AmbientIncrease.G / 255.0f, AmbientIncrease.B / 255.0f));
                }
                else if (ini.IsHeader("ExclusionBand"))
                {
                    IniFileReader.State state = new();
                    ini.GetState(state);
                    PieceGroup group = new PieceGroup();
                    ExclusionBands.Add(group);
                    group.Load(ini, Shapes);
                    ini.SetState(state);
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("zone"))
                        {
                            string? name = ini.GetValueString();
                            Universe.Zone? bandZone = Universe.GetZone(name);
                            if (bandZone == null)
                            {
                                GameLog.Error(
                                    $"Exband (exclusion zone band) linked to missing Zone ({name})");
                            }
                            else
                            {
                                group.Zone = bandZone;
                            }
                        }
                    }
                }
                else if (ini.IsHeader("AsteroidBillboards"))
                {
                    HasBillboards = true;
                    Billboards.SetIntensity(AsteroidFields.s_detail);
                    Billboards.Load(ini, Shapes);
                    Billboards.SetLighting(DiffuseColor, AmbientColor);
                }
                else if (ini.IsHeader("DynamicAsteroids"))
                {
                    IniFileReader.State state = new();
                    ini.GetState(state);
                    DynamicAsteroidManager manager = new DynamicAsteroidManager(CommonField);
                    Managers.Add(manager);
                    manager.Density = (1.0f - AsteroidFields.s_detail) * 0.5f + AsteroidFields.s_detail;
                    manager.InverseDensity = 1.0f / manager.Density;
                    manager.Load(ini);
                    ini.SetState(state);
                    bool hasZone = false;
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("zone"))
                        {
                            string? name = ini.GetValueString();
                            Universe.Zone? managerZone = Universe.GetZone(name);
                            if (managerZone == null)
                            {
                                GameLog.Error(
                                    $"DynamicAsteroids, linked to missing Zone ({name})");
                            }
                            else
                            {
                                manager.Zone = managerZone;
                                hasZone = true;
                            }
                        }
                    }
                    if (!hasZone && Zone != null)
                    {
                        manager.Zone = Zone;
                    }
                    manager.SetLighting(DiffuseColor, AmbientColor);
                }
            }

            if (CommonField != null)
            {
                ini.SetState(fileStart);
                CommonField.Load(ini, CubeSize);
                CommonField.SetFillDistance(FloatToInt(FillDistance * DetailScale));
                CommonField.SetEmptyFrequency(EmptyCubeFrequency);
                Exclusions = CommonField.GetExclusionManager();
            }
            else
            {
                GameLog.Error(
                    $"client asteroid field ({file}) must be connected to common asteroid field before calling load");
            }

            if (HasBillboards)
            {
                int count = Billboards.FullDensityCount;
                if (Exclusions != null)
                {
                    int maximum = Exclusions.GetMaxBillboardCount();
                    if (count < maximum)
                    {
                        count = maximum;
                    }
                    Billboards.FieldShare = (float)Billboards.FullDensityCount / count;
                    Billboards.FullDensityCount = count;
                    Exclusions.NormalizeBillboardDensity(count);
                }
                else
                {
                    Billboards.FieldShare = 1.0f;
                }
            }
        }
        else
        {
            GameLog.Error($"asteroid field ini file ({file}) could not be opened");
        }

        int nextPieceNumber = 0;
        if (HasBand)
        {
            Band.Zone = Zone;
            Band.Build();
            nextPieceNumber = Band.PieceCount;
        }
        ExclusionBandPieceCount = 0;
        if (ExclusionBands.Count != 0)
        {
            HasExclusionBands = true;
            foreach (PieceGroup? group in ExclusionBands)
            {
                group.SetLighting(DiffuseColor, AmbientColor);
                group.SetColor(new Vector(AmbientIncrease.R / 255.0f, AmbientIncrease.G / 255.0f, AmbientIncrease.B / 255.0f));
                group.Build();
                group.FirstPiece = nextPieceNumber;
                nextPieceNumber += group.PieceCount;
                ExclusionBandPieceCount += group.PieceCount;
            }
        }
        if (HasBillboards)
        {
            Billboards.Zone = Zone;
            Billboards.Build();
            float closest = FillDistance * DetailScale;
            Billboards.SetRange(closest, CubeSize * 1.25f + closest);
        }
        if (Exclusions != null)
        {
            Exclusions.SetMaxClientAsteroidExclusionDistance(FillDistance * DetailScale * 1.25f);
            Exclusions.SetMaxDynamicAsteroidExclusionDistance(100.0f);
        }

        List<MeshBuffers> meshes = [];
        int vertexCount = 0;
        int totalIndices = 0;
        if (CommonField != null)
        {
            foreach (CommonAsteroids.CubeAsteroid asteroid in CommonField.CubeArrangement.Asteroids)
            {
                global::Liberty.Rendering.Meshes.IMesh? mesh;
                global::Liberty.Rendering.Meshes.IRenderableMesh? renderable;
                int index = asteroid.RequiredArchetype.EngineIndex;
                if (AsteroidRendering.QueryArchetype(index, out mesh) < global::Liberty.Files.FileSystems.GeneralResult.Ok)
                {
                    GameLog.Error($"no mesh for asteroid archetype ({asteroid.RequiredArchetype.Nickname.GetString()})");
                }
                if (mesh == null)
                {
                    continue;
                }

                mesh.LockFaceGroup(0);
                if (Material == null)
                {
                    mesh.GetFaceGroupMaterial(out Material);
                }
                mesh.GetFaceGroupPrimitiveType(out PrimitiveType);
                mesh.UnlockFaceGroup();

                RenderHost.Renderer.GetArchetypeLodCount(index, out int lodCount);
                if (lod + 1 > lodCount)
                {
                    lod = lodCount - 1;
                }
                if (lod < 0)
                {
                    lod = 0;
                }
                RenderHost.Renderer.SetArchetypeLod(index, lod);

                if (AsteroidRendering.QueryArchetype(index, out renderable) < global::Liberty.Files.FileSystems.GeneralResult.Ok)
                {
                    GameLog.Error(
                        $"no renderable mesh for asteroid archetype ({asteroid.RequiredArchetype.Nickname.GetString()})");
                }
                if (renderable == null)
                {
                    continue;
                }

                MeshBuffers buffers = new MeshBuffers();
                meshes.Add(buffers);
                buffers.VertexCount = (uint)renderable.VertexCount;
                buffers.Vertices = new FieldVertex[buffers.VertexCount];
                vertexCount += (int)buffers.VertexCount;
                renderable.CopyVertices(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(buffers.Vertices)),
                    FieldVertex.Format, 0, (int)buffers.VertexCount);
                buffers.IndexCount = (uint)renderable.IndexCount;
                buffers.Indices = new ushort[buffers.IndexCount];
                renderable.CopyIndices(global::System.MemoryExtensions.AsSpan(buffers.Indices, 0, (int)buffers.IndexCount), (int)buffers.IndexCount);
                totalIndices += (int)buffers.IndexCount;
                for (uint vertexIndex = 0; vertexIndex < buffers.VertexCount; vertexIndex++)
                {
                    ref FieldVertex vertex = ref buffers.Vertices[vertexIndex];
                    vertex.Position = asteroid.Orientation * vertex.Position;
                    vertex.Normal = asteroid.Orientation * vertex.Normal;
                    vertex.Position += asteroid.Position;
                }
            }
        }
        if (Material == null)
        {
            GameLog.Warning($"no material found for asteroids in field ({file})");
        }

        Vertices = new FieldVertex[vertexCount];
        Indices = new ushort[totalIndices];
        int baseVertex = 0;
        int indexOffset = 0;
        foreach (MeshBuffers buffers in meshes)
        {
            global::System.Array.Copy(buffers.Vertices, 0, Vertices, baseVertex, (int)buffers.VertexCount);
            for (uint indexNumber = 0; indexNumber < buffers.IndexCount; indexNumber++)
            {
                Indices[(uint)indexOffset + indexNumber] = (ushort)(buffers.Indices[indexNumber] + baseVertex);
            }
            baseVertex += (int)buffers.VertexCount;
            indexOffset += (int)buffers.IndexCount;
        }
        FieldVertex.Describe(VertexDescription, Vertices, (ushort)vertexCount);
        IndexCount = (uint)totalIndices;
    }

    public void Update(global::Liberty.Engine.Cameras.IRenderCamera camera, float deltaTime)
    {
        if (NebulaLookupPending && Zone != null)
        {
            Nebula = CurrentSystem.FindNebula(Zone.GetPosition(), out _, null);
        }
        NebulaLookupPending = false;

        Vector position = camera.Position;
        if (!ClientConfig.IsOptionOn(ConfigOption.Asteroids))
        {
            return;
        }

        ExclusionTimer += deltaTime;
        if (ExclusionTimer > s_exclusionInterval || ((EngineCamera)camera).Cut)
        {
            ExclusionTimer = 0.0f;
            if (Exclusions != null)
            {
                Exclusions.Sort(position);
            }
        }

        if (ClientConfig.IsOptionOn(ConfigOption.Objects) && CommonField != null)
        {
            for (CommonAsteroids.AsteroidMarker? marker = CommonField.GetChanges(); marker != null; marker = marker.Next)
            {
                if (!Cubes.TryGetValue(marker.CubeId, out ClientAsteroid.AsteroidCube? cube))
                {
                    cube = new ClientAsteroid.AsteroidCube();
                    Cubes.Add(marker.CubeId, cube);
                    CommonAsteroids.AsteroidCube? commonCube = CommonField.FindCube(marker.CubeId);
                    if (commonCube == null)
                    {
                        GameLog.Warning("no common asteroid cube found");
                    }
                }
                cube.Update(marker);
            }

            foreach ((uint cubeId, ClientAsteroid.AsteroidCube cube) in Cubes.Where(entry => entry.Value.Asteroids.Count == 0).ToList())
            {
                cube.Delete();
                Cubes.Remove(cubeId);
            }

            foreach (DynamicAsteroidManager? manager in Managers)
            {
                manager.Update(camera, Exclusions);
            }
        }

        int terrain = ClientConfig.GetOption(ConfigOption.AsteroidExt);
        if (ClientConfig.IsOptionOn(ConfigOption.Effects) && CommonField != null && terrain > 0 && terrain < 3)
        {
            if (HasBand)
            {
                Band.Update(position);
            }
            if (HasExclusionBands)
            {
                float fraction = CommonField.NearFieldFraction(position, 1000.0f);
                foreach (PieceGroup? group in ExclusionBands)
                {
                    group.NearFraction = fraction;
                    group.Update(position);
                }
            }
        }
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        bool lit = false;
        Vector position = camera.Position;
        if (HasBillboards && ClientConfig.GetOption(ConfigOption.AsteroidExt) > 1 && ClientConfig.IsOptionOn(ConfigOption.Effects) &&
            Billboards.InRange(position))
        {
            SetLights(camera, 100.0f);
            lit = true;
            Billboards.Draw(camera, Exclusions, Exclusion.ExcludeObjectType.Billboards);
        }
        if (ClientConfig.IsOptionOn(ConfigOption.Asteroids) && ClientConfig.IsOptionOn(ConfigOption.Objects) && CommonField != null && CommonField.NearField(position))
        {
            if (!lit)
            {
                SetLights(camera, 100.0f);
                lit = true;
            }
            DrawCubes(camera);
            if (MaxAlpha < 1.0f)
            {
                lit = false;
            }
        }
        foreach (DynamicAsteroidManager? manager in Managers)
        {
            manager.Draw(camera, ref lit, this);
        }
    }

    public void SetLights(global::Liberty.Engine.Cameras.IRenderCamera camera, float distance)
    {
        Vector offset = camera.Orientation.GetK() * distance;
        float fogAmount = 1.0f;
        if (ContainsFog)
        {
            if (CameraNebula.Current != null && CameraNebula.State != NebulaView.None)
            {
                Nebula = CameraNebula.Current;
                fogAmount = CameraNebula.Current.GetFogAmount();
            }
            else
            {
                Nebula = null;
            }
        }
        CurrentSystem.LightObject(offset + camera.Position, 250.0f, camera, Nebula, fogAmount, true);

        global::Liberty.Client.Common.Rgb color = default;
        byte[] ambient = new byte[3];
        EngineLight.GetAmbient(ambient);
        color.R = ambient[0];
        color.G = ambient[1];
        color.B = ambient[2];
        int red = AmbientIncrease.R + color.R;
        int green = AmbientIncrease.G + color.G;
        int blue = AmbientIncrease.B + color.B;
        color.R = (byte)(red > 255 ? 255 : red);
        color.G = (byte)(green > 255 ? 255 : green);
        color.B = (byte)(blue > 255 ? 255 : blue);
        EngineLight.SetAmbient(color);
    }

    public void DrawPiece(global::Liberty.Engine.Cameras.IRenderCamera camera, int piece)
    {
        int terrain = ClientConfig.GetOption(ConfigOption.AsteroidExt);
        if (!(HasBand || HasExclusionBands) || terrain == 0 || !ClientConfig.IsOptionOn(ConfigOption.Effects) || terrain >= 3 || !PiecesEnabled)
        {
            return;
        }

        EngineCamera engineCamera = (EngineCamera)camera;
        float nearClip = camera.ZNear;
        float farClip = camera.ZFar;
        engineCamera.SetClip(nearClip, CameraDistances.MaxZFar);
        if (s_drawPieces)
        {
            OpenGl.Disable(GlCapability.Lighting);
            OpenGl.Disable(GlCapability.CullFace);
            OpenGl.DepthMask(false);
            OpenGl.Disable(GlCapability.DepthTest);
            OpenGl.Enable(GlCapability.Blend);
            OpenGl.SetCamera(camera);
            OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
            global::Liberty.Graphics.StateValue alphaReference = default;
            RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaReference);
            RenderHost.Pipeline.SetAlphaReference(5);
            if (piece < Band.FirstPiece + Band.PieceCount)
            {
                Band.DrawPiece(piece);
            }
            else
            {
                foreach (PieceGroup? group in ExclusionBands)
                {
                    if (piece >= group.FirstPiece && piece < group.FirstPiece + group.PieceCount)
                    {
                        group.DrawPiece(piece);
                        break;
                    }
                }
            }
            OpenGl.Disable(GlCapability.Blend);
            OpenGl.Enable(GlCapability.DepthTest);
            OpenGl.DepthMask(true);
            OpenGl.Enable(GlCapability.CullFace);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaReference);
        }
        engineCamera.SetClip(nearClip, farClip);
        OpenGl.SetCamera(camera);
    }

    private static Matrix3 s_drawCubesFrozenOrientation;

    private static Vector s_drawCubesFrozenPosition;

    public void DrawCubes(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        if (CommonField == null || TestPlacement)
        {
            return;
        }

        Transform view = camera.InverseTransform;
        float fovX = camera.FovX * MathConstants.Pi / 180.0f;
        float fovY = camera.FovY * MathConstants.Pi / 180.0f;
        float sineX = global::System.MathF.Sin(MathConstants.Pi / 2 - fovX);
        float cosineX = global::System.MathF.Cos(MathConstants.Pi / 2 - fovX);
        float sineY = global::System.MathF.Sin(MathConstants.Pi / 2 - fovY);
        float cosineY = global::System.MathF.Cos(MathConstants.Pi / 2 - fovY);
        Matrix3 orientation = camera.Orientation;
        Vector cameraPosition = camera.Position;

        Vector axisX, axisY, axisZ, position;
        if (s_freezeCubes)
        {
            axisX = s_drawCubesFrozenOrientation.GetI();
            axisY = s_drawCubesFrozenOrientation.GetJ();
            axisZ = s_drawCubesFrozenOrientation.GetK();
            position = s_drawCubesFrozenPosition;
        }
        else
        {
            s_drawCubesFrozenOrientation = orientation;
            s_drawCubesFrozenPosition = cameraPosition;
            axisX = orientation.GetI();
            axisY = orientation.GetJ();
            axisZ = orientation.GetK();
            position = cameraPosition;
        }

        Vector left = axisX * -sineX - axisZ * cosineX;
        Vector right = axisX * sineX - axisZ * cosineX;
        Vector bottom = axisY * -sineY - axisZ * cosineY;
        Vector top = axisY * sineY - axisZ * cosineY;

        float reach = CubeSize * 1.25f;
        Vector behind = position + axisZ * reach;
        float tangentX = global::System.MathF.Tan(fovX);
        float tangentY = global::System.MathF.Tan(fovY);
        double distance = FillDistance * DetailScale;
        int halfWidth = DoubleToInt(tangentX * distance);
        int halfHeight = DoubleToInt(tangentY * distance);
        Vector closest = CommonField.ClosestCubePosition(position + axisZ * (float)CubeSize);
        int minX, maxX, minY, maxY, minZ, maxZ;
        minX = maxX = CubeCoordinate(closest.X);
        minY = maxY = CubeCoordinate(closest.Y);
        minZ = maxZ = CubeCoordinate(closest.Z);
        Vector ahead = -axisZ * (FillDistance * DetailScale);
        Vector across = axisX * (float)halfWidth;
        Vector upward = axisY * (float)halfHeight;
        Vector farCenter = ahead + position;
        global::System.Span<Vector> corners = stackalloc Vector[4]
        {
            farCenter + across + upward,
            farCenter + across - upward,
            farCenter - across - upward,
            farCenter - across + upward,
        };
        foreach (Vector corner in corners)
        {
            Vector cube = CommonField.ClosestCubePosition(corner);
            Widen(CubeCoordinate(cube.X), ref minX, ref maxX);
            Widen(CubeCoordinate(cube.Y), ref minY, ref maxY);
            Widen(CubeCoordinate(cube.Z), ref minZ, ref maxZ);
        }

        global::Liberty.Graphics.StateValue alphaReference = default;
        RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaReference);
        bool blending = MaxAlpha < 1.0f;
        bool translucent = MaxAlpha < 1.0f;
        global::Liberty.Graphics.StateValue depthWrite = default;
        RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, out depthWrite);
        if (translucent)
        {
            RenderHost.Pipeline.SetZWriteEnable(false);
            EngineLight.DisableAll();
            global::Liberty.Client.Common.Rgb white = new global::Liberty.Client.Common.Rgb { R = 255, G = 255, B = 255 };
            EngineLight.SetAmbient(white);
        }

        global::Liberty.Graphics.Material material = default;
        material.Diffuse.X = DiffuseColor.X;
        material.Diffuse.Y = DiffuseColor.Y;
        material.Diffuse.Z = DiffuseColor.Z;
        if (ClientConfig.IsOptionOn(ConfigOption.Lighting) && !translucent)
        {
            material.Ambient.X = AmbientColor.X;
            material.Ambient.Y = AmbientColor.Y;
            material.Ambient.Z = AmbientColor.Z;
        }
        else
        {
            material.Ambient = material.Diffuse;
        }

        float halfCube = CubeSize * 0.5f;
        float fadeEnd = FillDistance * DetailScale + reach;
        float fadeStart = fadeEnd - halfCube;
        uint cameraCube = CommonAsteroids.ComputeCubeId(CommonField.ClosestCubePosition(cameraPosition));
        bool cameraCubeDrawn = false;
        bool vertexBufferPending = true;
        global::Liberty.Graphics.VertexAcquire buffer = default;

        double depth = 0.0;

        for (int cubeX = minX; cubeX <= maxX; cubeX += CubeSize)
        {
            for (int cubeY = minY; cubeY <= maxY; cubeY += CubeSize)
            {
                for (int cubeZ = minZ; cubeZ <= maxZ; cubeZ += CubeSize)
                {
                    Vector center = CommonField.ClosestCubePosition(new Vector((float)cubeX, (float)cubeY,
                        (float)cubeZ));
                    Vector offset = center - behind;
                    if (s_cullCubes)
                    {
                        depth = global::System.Math.Abs(Vector.Dot(offset, -axisZ));
                        if (depth > fadeEnd)
                        {
                            continue;
                        }
                        double inverseDepth = 1.0 / depth;
                        float horizontal = (float)(Vector.Dot(offset, axisX) * inverseDepth);
                        if (!(global::System.MathF.Abs(horizontal) <= tangentX))
                        {
                            if (horizontal > 0.0f)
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
                        float vertical = (float)(Vector.Dot(offset, axisY) * inverseDepth);
                        if (!(global::System.MathF.Abs(vertical) <= tangentY))
                        {
                            if (vertical > 0.0f)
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
                    if (!(RequiredZone.GetImmersion(center) > 0.001f))
                    {
                        continue;
                    }
                    bool allowed = true;
                    float frequency = EmptyCubeFrequency;
                    if (Exclusions != null)
                    {
                        float exclusionFrequency = -1.0f;
                        allowed = !Exclusions.IsExcluded(center, Exclusion.ExcludeObjectType.ClientAsteroids, ref exclusionFrequency);
                        if (allowed && exclusionFrequency >= 0.0f)
                        {
                            frequency = exclusionFrequency;
                        }
                    }
                    uint cubeId = CommonAsteroids.ComputeCubeId(center);
                    if (cubeId == 0 || !allowed)
                    {
                        continue;
                    }
                    if (cubeId == cameraCube)
                    {
                        cameraCubeDrawn = true;
                    }
                    orientation = Matrix3.Identity;
                    if (!CommonAsteroids.ComputeCubeOrientation(cubeId, ref orientation, CommonField.GetAxisRotations(), frequency))
                    {
                        continue;
                    }

                    if (vertexBufferPending)
                    {
                        vertexBufferPending = false;
                        if (AsteroidRendering.FillVertexBuffer(VertexDescription, ref buffer) < global::Liberty.Graphics.GraphicsResult.Ok)
                        {
                            GameLog.Warning("Vertex buffer copy in asteroid field failed");
                            return;
                        }
                        if (Material != null)
                        {
                            Material.Apply(null);
                        }
                        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.NoVertexColor);
                        AsteroidRendering.SetLitStates(MaxAlpha < 1.0);
                    }

                    AsteroidRendering.SetWorldTransform(view, new Transform(orientation, center));

                    if (fadeStart < depth)
                    {
                        float alpha = (float)((fadeEnd - depth) / halfCube * MaxAlpha);
                        if (alpha > MaxAlpha)
                        {
                            alpha = MaxAlpha;
                        }
                        else if (alpha < 0.0f)
                        {
                            alpha = 0.0f;
                        }
                        material.Diffuse.W = alpha;
                        if (material.Diffuse.W <= 0.001f)
                        {
                            continue;
                        }
                    }
                    else
                    {
                        material.Diffuse.W = MaxAlpha;
                    }

                    if (s_fadeCubes)
                    {
                        if (1.0 > material.Diffuse.W)
                        {
                            if (!blending)
                            {
                                AsteroidRendering.SetLitStates(true);
                                blending = true;
                            }
                        }
                        else
                        {
                            AsteroidRendering.SetLitStates(false);
                            blending = false;
                        }
                    }
                    RenderHost.Pipeline.SetMaterial(material);
                    if (!s_noDrawCubes)
                    {
                        RenderHost.Pipeline.DrawIndexedVertexBuffer(PrimitiveType, buffer.VertexBuffer, buffer.Offset, (uint)VertexDescription.VertexCount,
                            Indices, IndexCount);
                    }
                }
            }
        }

        if (!cameraCubeDrawn && cameraCube != 0)
        {
            Vector center = CommonField.ClosestCubePosition(cameraPosition);
            bool allowed = RequiredZone.GetImmersion(center) > 0.001f;
            float frequency = EmptyCubeFrequency;
            if (allowed && Exclusions != null)
            {
                float exclusionFrequency = -1.0f;
                allowed = !Exclusions.IsExcluded(center, Exclusion.ExcludeObjectType.ClientAsteroids, ref exclusionFrequency);
                if (allowed && exclusionFrequency >= 0.0f)
                {
                    frequency = exclusionFrequency;
                }
            }
            orientation = Matrix3.Identity;
            if (allowed && CommonAsteroids.ComputeCubeOrientation(cameraCube, ref orientation, CommonField.GetAxisRotations(), frequency))
            {
                if (vertexBufferPending)
                {
                    if (AsteroidRendering.FillVertexBuffer(VertexDescription, ref buffer) < global::Liberty.Graphics.GraphicsResult.Ok)
                    {
                        GameLog.Warning("Vertex buffer copy in asteroid field failed");
                        return;
                    }
                    if (Material != null)
                    {
                        Material.Apply(null);
                    }
                    RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.NoVertexColor);
                    AsteroidRendering.SetLitStates(MaxAlpha < 1.0);
                }

                AsteroidRendering.SetWorldTransform(view, new Transform(orientation, center));

                material.Diffuse.W = MaxAlpha;
                if (s_fadeCubes)
                {
                    if (1.0 > material.Diffuse.W)
                    {
                        if (!blending)
                        {
                            AsteroidRendering.SetLitStates(true);
                        }
                    }
                    else
                    {
                        AsteroidRendering.SetLitStates(false);
                    }
                }
                RenderHost.Pipeline.SetMaterial(material);
                if (!s_noDrawCubes)
                {
                    RenderHost.Pipeline.DrawIndexedVertexBuffer(PrimitiveType, buffer.VertexBuffer, buffer.Offset, (uint)VertexDescription.VertexCount,
                        Indices, IndexCount);
                }
            }
        }
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaReference);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, depthWrite);
    }

    public int GetPieceCount()
    {
        return ExclusionBandPieceCount + Band.PieceCount;
    }

    public Vector GetPiecePosition(int piece)
    {
        if (piece < Band.PieceCount && piece >= 0)
        {
            return Band.GetPiecePosition(piece);
        }
        foreach (PieceGroup? group in ExclusionBands)
        {
            if (piece >= group.FirstPiece && piece < group.FirstPiece + group.PieceCount)
            {
                return group.GetPiecePosition(piece);
            }
        }
        GameLog.Warning("bad piece number supplied to AsteroidField.GetPiecePosition");
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public float GetPieceRadius(int piece)
    {
        if (piece < Band.PieceCount && piece >= 0)
        {
            return Band.GetPieceRadius(piece);
        }
        foreach (PieceGroup? group in ExclusionBands)
        {
            if (piece >= group.FirstPiece && piece < group.FirstPiece + group.PieceCount)
            {
                return group.GetPieceRadius(piece);
            }
        }
        GameLog.Warning("bad piece number supplied to AsteroidField.GetPieceRadius");
        return 1.0f;
    }

    public void SetDetail(float detail)
    {
        DetailScale = (1.0f - detail) * 0.65f + detail;
        if (Loaded && CommonField != null)
        {
            CommonField.SetFillDistance(FloatToInt(FillDistance * DetailScale));
            if (HasBillboards)
            {
                float closest = FillDistance * DetailScale;
                Billboards.SetRange(closest, CubeSize * 1.25f + closest);
                Billboards.SetIntensity(detail);
            }
            if (Exclusions != null)
            {
                Exclusions.SetMaxClientAsteroidExclusionDistance(FillDistance * DetailScale * 1.25f);
            }
            foreach (DynamicAsteroidManager? manager in Managers)
            {
                manager.SetDetail(detail);
            }
        }
    }
}
