using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Meshes;

namespace Liberty.Client.Flight;

public class AsteroidField
{
    public void SetZone(Universe.Zone? zone)
    {
        Zone = zone;
        CommonField?.SetZone(zone);
    }

    public bool TestPlacement;
    public CommonAsteroids.AsteroidField? CommonField;
    public readonly Dictionary<uint, ClientAsteroid.AsteroidCube> Cubes = [];
    private static readonly List<uint> s_emptyCubes = [];
    public Universe.Zone? Zone;
    internal Universe.Zone RequiredZone => Zone ?? throw new InvalidOperationException("The asteroid field has no zone.");
    public int CubeSize;
    public int FillDistance;
    public float EmptyCubeFrequency;
    public bool Loaded;
    public readonly VertexBufferDescription VertexDescription = new();
    public MaterialBase? Material;
    public FieldVertex[]? Vertices;
    private PipelineVertexBuffer _vertexBuffer = PipelineVertexBuffer.None;
    public ushort[]? Indices;
    public uint IndexCount;
    public PrimitiveType PrimitiveType;
    public Vector DiffuseColor;
    public Vector AmbientColor;
    public float MaxAlpha;
    public Rgb AmbientIncrease;
    public bool ContainsFog;
    public Nebulae.Nebula? Nebula;
    public float ExclusionTimer;
    public Exclusion.AsteroidExclusionZoneManager? Exclusions;
    public readonly ShapeMap Shapes = new();
    public bool HasBand;
    public readonly PieceGroup Band = new();
    public bool HasExclusionBands;
    public readonly List<PieceGroup> ExclusionBands = [];
    public int ExclusionBandPieceCount;
    public bool HasBillboards;
    public readonly AsteroidBillboards Billboards = new();
    public bool NebulaLookupPending;
    public readonly List<DynamicAsteroidManager> Managers = [];
    public float DetailScale;
    public bool PiecesEnabled;

    internal static readonly float s_exclusionInterval = 0.5f;

    internal static int CubeCoordinate(float coordinate) => FloatToInt(coordinate > 0.0f ? coordinate + 0.1f : coordinate - 0.1f);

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
            Log.Error("no common asteroid field created for the client asteroid field");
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

    public virtual void Delete()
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
        AsteroidRendering.Release(ref _vertexBuffer);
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

    public void Load(string? file)
    {
        IniFileReader ini = new();
        string path = DataFolder.Path(file);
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
            Log.Error($"Asteroid field ({file}) must be hooked up to a zone");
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
                            Shapes.Load(DataFolder.FullPath(ini.GetValueString()));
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
                                Log.Error(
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
                                Log.Error(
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
                CommonField.FillDistance = FloatToInt(FillDistance * DetailScale);
                CommonField.EmptyFrequency = EmptyCubeFrequency;
                Exclusions = CommonField.ExclusionManager;
            }
            else
            {
                Log.Error(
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
            Log.Error($"asteroid field ini file ({file}) could not be opened");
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
                EngineArchetype? index = asteroid.RequiredArchetype.EngineArchetype;
                if (RenderHost.Renderer.Part(index) is not IMesh mesh)
                {
                    Log.Error($"no mesh for asteroid archetype ({asteroid.RequiredArchetype.Nickname.GetString()})");
                    continue;
                }

                MeshFaceGroup faceGroup = mesh.FaceGroup(0);
                Material ??= faceGroup.Material;
                PrimitiveType = faceGroup.PrimitiveType;

                int lodCount = RenderHost.Renderer.LodCount(index);
                if (lod + 1 > lodCount)
                {
                    lod = lodCount - 1;
                }
                if (lod < 0)
                {
                    lod = 0;
                }
                RenderHost.Renderer.SetArchetypeLod(index, lod);

                if (RenderHost.Renderer.Part(index) is not IMesh renderable)
                {
                    Log.Error(
                        $"no renderable mesh for asteroid archetype ({asteroid.RequiredArchetype.Nickname.GetString()})");
                    continue;
                }

                MeshBuffers buffers = new MeshBuffers();
                meshes.Add(buffers);
                buffers.VertexCount = (uint)renderable.VertexCount;
                buffers.Vertices = new FieldVertex[buffers.VertexCount];
                vertexCount += (int)buffers.VertexCount;
                renderable.CopyVertices(MemoryMarshal.AsBytes(MemoryExtensions.AsSpan(buffers.Vertices)),
                    FieldVertex.Format, 0, (int)buffers.VertexCount);
                buffers.IndexCount = (uint)renderable.IndexCount;
                buffers.Indices = new ushort[buffers.IndexCount];
                renderable.CopyIndices(buffers.Indices);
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
            Log.Warning($"no material found for asteroids in field ({file})");
        }

        AsteroidRendering.Release(ref _vertexBuffer);
        Vertices = new FieldVertex[vertexCount];
        Indices = new ushort[totalIndices];
        int baseVertex = 0;
        int indexOffset = 0;
        foreach (MeshBuffers buffers in meshes)
        {
            Array.Copy(buffers.Vertices, 0, Vertices, baseVertex, (int)buffers.VertexCount);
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

    public void Update(IRenderCamera camera, float deltaTime)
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
            Exclusions?.Sort(position);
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
                        Log.Warning("no common asteroid cube found");
                    }
                }
                cube.Update(marker);
            }

            foreach ((uint cubeId, ClientAsteroid.AsteroidCube cube) in Cubes)
            {
                if (cube.Asteroids.Count == 0)
                {
                    s_emptyCubes.Add(cubeId);
                }
            }
            foreach (uint cubeId in s_emptyCubes)
            {
                Cubes.Remove(cubeId, out ClientAsteroid.AsteroidCube? cube);
                cube?.Delete();
            }
            s_emptyCubes.Clear();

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

    public void Draw(IRenderCamera camera)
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

    public void SetLights(IRenderCamera camera, float distance)
    {
        Vector offset = camera.Orientation.GetK() * distance;
        float fogAmount = 1.0f;
        if (ContainsFog)
        {
            if (CameraNebula.Current != null && CameraNebula.State != NebulaView.None)
            {
                Nebula = CameraNebula.Current;
                fogAmount = CameraNebula.Current.FogAmount;
            }
            else
            {
                Nebula = null;
            }
        }
        CurrentSystem.LightObject(offset + camera.Position, 250.0f, camera, Nebula, fogAmount, true);

        Rgb color = default;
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

    public void DrawPiece(IRenderCamera camera, int piece)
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
        OpenGl.Disable(GlCapability.Lighting);
        OpenGl.Disable(GlCapability.CullFace);
        OpenGl.DepthMask(false);
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.SetCamera(camera);
        OpenGl.BlendFunction(BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);
        uint alphaReference = RenderHost.Pipeline.States.AlphaReference;
        RenderHost.Pipeline.States.AlphaReference = 5;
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
        RenderHost.Pipeline.States.AlphaReference = alphaReference;
        engineCamera.SetClip(nearClip, farClip);
        OpenGl.SetCamera(camera);
    }

    public void DrawCubes(IRenderCamera camera)
    {
        if (CommonField == null || TestPlacement)
        {
            return;
        }

        Transform view = camera.InverseTransform;
        float fovX = camera.FovX * MathConstants.Pi / 180.0f;
        float fovY = camera.FovY * MathConstants.Pi / 180.0f;
        float sineX = MathF.Sin(MathConstants.Pi / 2 - fovX);
        float cosineX = MathF.Cos(MathConstants.Pi / 2 - fovX);
        float sineY = MathF.Sin(MathConstants.Pi / 2 - fovY);
        float cosineY = MathF.Cos(MathConstants.Pi / 2 - fovY);
        Matrix3 orientation = camera.Orientation;
        Vector cameraPosition = camera.Position;

        Vector axisX = orientation.GetI();
        Vector axisY = orientation.GetJ();
        Vector axisZ = orientation.GetK();
        Vector position = cameraPosition;

        Vector left = axisX * -sineX - axisZ * cosineX;
        Vector right = axisX * sineX - axisZ * cosineX;
        Vector bottom = axisY * -sineY - axisZ * cosineY;
        Vector top = axisY * sineY - axisZ * cosineY;

        float reach = CubeSize * 1.25f;
        Vector behind = position + axisZ * reach;
        float tangentX = MathF.Tan(fovX);
        float tangentY = MathF.Tan(fovY);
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
        Span<Vector> corners = stackalloc Vector[4]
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

        uint alphaReference = RenderHost.Pipeline.States.AlphaReference;
        bool blending = MaxAlpha < 1.0f;
        bool translucent = MaxAlpha < 1.0f;
        bool depthWrite = RenderHost.Pipeline.States.ZWriteEnable;
        if (translucent)
        {
            RenderHost.Pipeline.States.ZWriteEnable = false;
            EngineLight.DisableAll();
            Rgb white = new Rgb { R = 255, G = 255, B = 255 };
            EngineLight.SetAmbient(white);
        }

        Material material = default;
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
                    depth = Math.Abs(Vector.Dot(offset, -axisZ));
                    if (depth > fadeEnd)
                    {
                        continue;
                    }
                    double inverseDepth = 1.0 / depth;
                    float horizontal = (float)(Vector.Dot(offset, axisX) * inverseDepth);
                    if (!(MathF.Abs(horizontal) <= tangentX))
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
                    if (!(MathF.Abs(vertical) <= tangentY))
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
                        if (!AsteroidRendering.PrepareVertexBuffer(ref _vertexBuffer, Vertices, VertexDescription.VertexCount))
                        {
                            Log.Warning("Vertex buffer copy in asteroid field failed");
                            return;
                        }
                        if (Material is { IsBatched: false })
                        {
                            Material.Apply(null);
                        }
                        RenderHost.Pipeline.States.ColorVertex = false;
                        AsteroidRendering.SetLitStates(MaxAlpha < 1.0);
                    }

                    PipelineExtensions.SetObjectTransform(RenderHost.Pipeline, view, new Transform(orientation, center), true);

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
                    RenderHost.Pipeline.SetMaterial(material);
                    RenderHost.Pipeline.DrawIndexedVertexBuffer(PrimitiveType, _vertexBuffer, 0, (uint)VertexDescription.VertexCount,
                        Indices, IndexCount);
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
                    if (!AsteroidRendering.PrepareVertexBuffer(ref _vertexBuffer, Vertices, VertexDescription.VertexCount))
                    {
                        Log.Warning("Vertex buffer copy in asteroid field failed");
                        return;
                    }
                    if (Material is { IsBatched: false })
                    {
                        Material.Apply(null);
                    }
                    RenderHost.Pipeline.States.ColorVertex = false;
                    AsteroidRendering.SetLitStates(MaxAlpha < 1.0);
                }

                PipelineExtensions.SetObjectTransform(RenderHost.Pipeline, view, new Transform(orientation, center), true);

                material.Diffuse.W = MaxAlpha;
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
                RenderHost.Pipeline.SetMaterial(material);
                RenderHost.Pipeline.DrawIndexedVertexBuffer(PrimitiveType, _vertexBuffer, 0, (uint)VertexDescription.VertexCount,
                    Indices, IndexCount);
            }
        }
        RenderHost.Pipeline.States.AlphaReference = alphaReference;
        RenderHost.Pipeline.States.ZWriteEnable = depthWrite;
    }

    public int GetPieceCount() => ExclusionBandPieceCount + Band.PieceCount;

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
        Log.Warning("bad piece number supplied to AsteroidField.GetPiecePosition");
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
        Log.Warning("bad piece number supplied to AsteroidField.GetPieceRadius");
        return 1.0f;
    }

    public void SetDetail(float detail)
    {
        DetailScale = (1.0f - detail) * 0.65f + detail;
        if (Loaded && CommonField != null)
        {
            CommonField.FillDistance = FloatToInt(FillDistance * DetailScale);
            if (HasBillboards)
            {
                float closest = FillDistance * DetailScale;
                Billboards.SetRange(closest, CubeSize * 1.25f + closest);
                Billboards.SetIntensity(detail);
            }
            Exclusions?.SetMaxClientAsteroidExclusionDistance(FillDistance * DetailScale * 1.25f);
            foreach (DynamicAsteroidManager? manager in Managers)
            {
                manager.SetDetail(detail);
            }
        }
    }
}
