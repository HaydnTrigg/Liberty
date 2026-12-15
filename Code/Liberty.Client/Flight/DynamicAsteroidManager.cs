using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class DynamicAsteroidManager
{
    [MemberNotNull(nameof(Asteroids))]
    public void MakeAsteroids()
    {
        SlotCount = FloatToInt(FullDensityCount * Density + 0.5f);
        Asteroids = new ClientAsteroid.DynamicAsteroid?[SlotCount];
        for (int asteroidIndex = 0; asteroidIndex < SlotCount; asteroidIndex++)
        {
            Asteroids[asteroidIndex] = null;
        }
    }

    public void ReleaseAsteroid(int index)
    {
        Occupant(index).SetVanished(true);
        Require(Asteroids)[index] = null;
    }

    public void SetDetail(float detail)
    {
        if (Asteroids != null)
        {
            ReleaseAsteroids();
        }
        Asteroids = null;
        Density = (1.0f - detail) * 0.5f + detail;
        InverseDensity = 1.0f / Density;
        MakeAsteroids();
    }

    public void SetLighting(in Vector diffuseColor, in Vector ambientColor)
    {
        Diffuse = ColorMath.Modulate(ColorShift, diffuseColor);
        Ambient = ColorMath.Modulate(ColorShift, ambientColor);
        ColorMath.Saturate(ref Diffuse);
        ColorMath.Saturate(ref Ambient);
    }

    public Universe.Zone? Zone;
    public CommonAsteroids.AsteroidField? CommonField;
    public Archetype.Root? AsteroidArchetype;
    public ClientAsteroid.DynamicAsteroid?[]? Asteroids;
    public int FullDensityCount;
    public int SlotCount;
    public float MaxVelocity;
    public float MaxAngularVelocity;
    public float PlacementRadius;
    public float PlacementOffset;
    public Vector CameraPosition;
    public bool Active;
    public bool AnyVisible;
    public global::Liberty.Graphics.VertexBufferDescription VertexDescription = new();
    public global::Liberty.Rendering.Materials.IMaterial? Material;
    public global::Liberty.Files.PrimitiveType PrimitiveType;
    public MeshBuffers? Buffers;
    public int VertexCount;
    public Vector Diffuse;
    public Vector Ambient;
    public Vector ColorShift;
    public float Density;
    public float InverseDensity;

    internal static float s_fadeRange = 0.35f;

    public DynamicAsteroidManager(CommonAsteroids.AsteroidField? commonField)
    {
        this.CommonField = commonField;
        Diffuse = new Vector(1.0f, 1.0f, 1.0f);
        Ambient = new Vector(1.0f, 1.0f, 1.0f);
        ColorShift = new Vector(1.0f, 1.0f, 1.0f);
        MaxVelocity = 50.0f;
        MaxAngularVelocity = 5.0f;
        FullDensityCount = 10;
        PlacementRadius = 150.0f;
        PlacementOffset = 75.0f;
        AsteroidArchetype = null;
        Asteroids = null;
        Active = false;
        AnyVisible = false;
        Zone = null;
        Material = null;
        Buffers = null;
        Density = 1.0f;
        if (this.CommonField == null)
        {
            GameLog.Error("NULL common field passed to dynamic asteroid manager");
        }
    }

    private ClientAsteroid.DynamicAsteroid Occupant(int index) => Require(Require(Asteroids)[index]);

    protected virtual void Destruct()
    {
        if (AsteroidArchetype != null)
        {
            AsteroidArchetype.Release();
        }
        if (Asteroids != null)
        {
            ReleaseAsteroids();
        }
        Asteroids = null;
        if (Material != null)
        {
            Material = null;
        }
        Buffers?.Delete();
    }

    public void Delete() => Destruct();

    public void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("asteroid"))
            {
                string? name = ini.GetValueString(0);
                AsteroidArchetype = Archetype.GetDynamicAsteroid(Archetype.GetDynamicAsteroidId(new IdString(name)));
                if (AsteroidArchetype == null)
                {
                    GameLog.Warning($"dynamic asteroid archetype ({name}) not found");
                }
                else
                {
                    AsteroidArchetype.Load();
                    if (AsteroidArchetype.ClientObject != null)
                    {
                        AsteroidArchetype.ClientObject.Load();
                    }
                }
            }
            else if (ini.IsValue("count"))
            {
                FullDensityCount = FloatToInt(ini.GetValueFloat(0));
            }
            else if (ini.IsValue("placement_radius"))
            {
                PlacementRadius = ini.GetValueFloat(0);
                PlacementOffset = (float)(PlacementRadius * 0.7);
            }
            else if (ini.IsValue("max_velocity"))
            {
                MaxVelocity = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("max_angular_velocity"))
            {
                MaxAngularVelocity = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("color_shift"))
            {
                float blue = ini.GetValueFloat(2);
                float green = ini.GetValueFloat(1);
                float red = ini.GetValueFloat(0);
                ColorShift = new Vector(red, green, blue);
            }
        }

        ReleaseAsteroids();
        Asteroids = null;
        MakeAsteroids();

        if (Material != null)
        {
            Material = null;
        }
        Buffers?.Delete();
        Buffers = null;
        VertexCount = 0;
        if (AsteroidArchetype != null)
        {
            global::Liberty.Rendering.Meshes.IMesh? mesh;
            global::Liberty.Rendering.Meshes.IRenderableMesh? renderable;
            int index = AsteroidArchetype.EngineIndex;
            if (AsteroidRendering.QueryArchetype(index, out mesh) < global::Liberty.Files.FileSystems.GeneralResult.Ok || mesh == null)
            {
                return;
            }
            mesh.LockFaceGroup(0);
            if (Material == null)
            {
                mesh.GetFaceGroupMaterial(out Material);
            }
            mesh.GetFaceGroupPrimitiveType(out PrimitiveType);
            mesh.UnlockFaceGroup();
            RenderHost.Renderer.SetArchetypeLod(index, 0);

            if (AsteroidRendering.QueryArchetype(index, out renderable) < global::Liberty.Files.FileSystems.GeneralResult.Ok || renderable == null)
            {
                return;
            }
            Buffers = new MeshBuffers();
            Buffers.VertexCount = (uint)renderable.VertexCount;
            Buffers.Vertices = new FieldVertex[Buffers.VertexCount];
            VertexCount += (int)Buffers.VertexCount;
            renderable.CopyVertices(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(Buffers.Vertices)),
                FieldVertex.Format, 0, (int)Buffers.VertexCount);
            Buffers.IndexCount = (uint)renderable.IndexCount;
            Buffers.Indices = new ushort[Buffers.IndexCount];
            renderable.CopyIndices(global::System.MemoryExtensions.AsSpan(Buffers.Indices, 0, (int)Buffers.IndexCount), (int)Buffers.IndexCount);
        }

        if (Buffers == null)
        {
            return;
        }
        FieldVertex.Describe(VertexDescription, Buffers.Vertices, (ushort)VertexCount);
    }

    public void ReleaseAsteroids()
    {
        if (Asteroids != null)
        {
            for (int asteroidIndex = 0; asteroidIndex < SlotCount; asteroidIndex++)
            {
                if (Asteroids[asteroidIndex] != null)
                {
                    ReleaseAsteroid(asteroidIndex);
                }
            }
        }
    }

    public void Update(global::Liberty.Engine.Cameras.IRenderCamera camera, Exclusion.AsteroidExclusionZoneManager? exclusions)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.DynamicAsteroids))
        {
            if (Asteroids != null)
            {
                ReleaseAsteroids();
                Asteroids = null;
            }
            return;
        }

        if (Asteroids == null)
        {
            MakeAsteroids();
        }

        Vector center = camera.Position + camera.Orientation.GetK() * -PlacementOffset;

        Ship? ship = Ship.Cast(Space.GetPlayer());
        if (ship != null && ship.IsUsingTradelane())
        {
            Active = false;
        }
        else if (Buffers == null || (Zone != null && !(Zone.GetImmersion(center) > 0.001f)))
        {
            Active = false;
        }
        else
        {
            Active = true;
        }
        if (Active && exclusions != null)
        {
            Active = !exclusions.IsExcluded(center, Exclusion.ExcludeObjectType.DynamicAsteroids);
        }

        float radiusSquared = PlacementRadius * PlacementRadius;
        double outerSquared = 1.05f * radiusSquared;
        double fadeSquared = radiusSquared * s_fadeRange;
        double innerSquared = outerSquared - fadeSquared;
        AnyVisible = false;

        for (int asteroidIndex = 0; asteroidIndex < SlotCount; asteroidIndex++)
        {
            ClientAsteroid.DynamicAsteroid? asteroid = Asteroids[asteroidIndex];
            if (asteroid != null && asteroid.HasPosition)
            {
                float distanceSquared = (asteroid.GetPosition() - center).MagnitudeSquared();
                if (distanceSquared > outerSquared)
                {
                    asteroid.HasPosition = false;
                }
                else
                {
                    if (asteroid.Alive)
                    {
                        float alpha = 1.0f;
                        if (distanceSquared > innerSquared)
                        {
                            alpha = (float)((outerSquared - distanceSquared) / fadeSquared);
                        }
                        asteroid.Alpha = alpha;
                        if (alpha > 0.005f)
                        {
                            AnyVisible = true;
                        }
                    }
                    continue;
                }
            }

            if (Active)
            {
                asteroid = Asteroids[asteroidIndex] ??= CreateAsteroid();
                if (asteroid.HasPosition)
                {
                    GameLog.Warning("dynamic asteroid should not have a valid position");
                }

                Vector position = center + RandomPoints.OnUnitSphere() * PlacementRadius;
                asteroid.Effects.Remove(asteroid.Effect);
                asteroid.SetCollisions(false);
                asteroid.Place(position, MaxVelocity, MaxAngularVelocity);
                asteroid.SetCollisions(true);
                asteroid.StartEffect(Require(AsteroidArchetype));
                asteroid.HasPosition = true;
                asteroid.Alive = true;
                asteroid.Alpha = (float)((outerSquared - radiusSquared) / fadeSquared);
                AnyVisible = true;
            }
            else if (asteroid != null)
            {
                ReleaseAsteroid(asteroidIndex);
            }
        }
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ref bool lit, AsteroidField owner)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.DynamicAsteroids) || Asteroids == null || camera == null)
        {
            return;
        }
        CameraPosition = camera.Position;
        if (!AnyVisible)
        {
            return;
        }

        global::Liberty.Graphics.VertexAcquire buffer = default;
        if (AsteroidRendering.FillVertexBuffer(VertexDescription, ref buffer) < global::Liberty.Graphics.GraphicsResult.Ok)
        {
            GameLog.Warning("could not lock the vertex buffer for dynamic asteroids");
            return;
        }

        if (Material != null)
        {
            Material.Apply(null);
        }
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.LitOpaque);
        global::Liberty.Graphics.StateValue alphaReference = default;
        RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, out alphaReference);
        RenderHost.Pipeline.SetAlphaReference(5);

        bool translucent = false;
        global::Liberty.Graphics.Material material = default;
        material.Diffuse.X = Diffuse.X;
        material.Diffuse.Y = Diffuse.Y;
        material.Diffuse.Z = Diffuse.Z;
        if (ClientConfig.IsOptionOn(ConfigOption.Lighting))
        {
            material.Ambient.X = Ambient.X;
            material.Ambient.Y = Ambient.Y;
            material.Ambient.Z = Ambient.Z;
        }
        else
        {
            material.Ambient = material.Diffuse;
        }

        Transform view = camera.InverseTransform;
        for (int asteroidIndex = 0; asteroidIndex < SlotCount; asteroidIndex++)
        {
            ClientAsteroid.DynamicAsteroid? asteroid = Asteroids[asteroidIndex];
            if (asteroid == null || !asteroid.Alive || asteroid.Alpha <= 0.005f)
            {
                continue;
            }

            if (!lit)
            {
                owner.SetLights(camera, 100.0f);
                lit = true;
            }

            AsteroidRendering.SetWorldTransform(view, asteroid.GetTransform());

            material.Diffuse.W = asteroid.Alpha;
            if (1.0 > material.Diffuse.W)
            {
                if (!translucent)
                {
                    AsteroidRendering.SetLitStates(true);
                    translucent = true;
                }
            }
            else
            {
                AsteroidRendering.SetLitStates(false);
                translucent = false;
            }
            RenderHost.Pipeline.SetMaterial(material);
            RenderHost.Pipeline.DrawIndexedVertexBuffer(PrimitiveType, buffer.VertexBuffer, buffer.Offset, (uint)VertexDescription.VertexCount,
                Require(Buffers).Indices, Require(Buffers).IndexCount);
            asteroid.SetStrength(material.Diffuse.W);
            asteroid.Effects.Purge();
        }
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, alphaReference);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.LitOpaque);
    }

    public ClientAsteroid.DynamicAsteroid CreateAsteroid()
    {
        ClientAsteroid.DynamicAsteroid asteroid = new ClientAsteroid.DynamicAsteroid(this);
        asteroid.MakeCommonObject(Require(AsteroidArchetype));
        DynamicAsteroid.CreateParameters parameters = new();
        parameters.System = CurrentSystem.GetId();
        ((DynamicAsteroid)asteroid.RequiredCommonObject).Initialize(parameters);
        asteroid.SetCollisions(false);
        asteroid.OnCreated();
        ObjectDatabase.Add(asteroid, false);
        asteroid.Alive = false;
        asteroid.HasPosition = false;
        return asteroid;
    }
}
