using System;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class GameCamera : EngineCamera
{
    public virtual bool IsFinished()
    {
        return false;
    }

    public virtual void FilterKeyCommand()
    {
    }

    public virtual bool HandleKeyEvent(global::System.ReadOnlySpan<int> @event)
    {
        return false;
    }

    public void SetClearColor(byte red, byte green, byte blue)
    {
        ClearColor = true;
        ClearRed = red;
        ClearGreen = green;
        ClearBlue = blue;
    }

    public Watcher<SpaceObject> Target = new();
    public float Fov;
    public Vector LastPosition;
    public Vector Velocity;
    public bool ClearColor;
    public bool ClearDepth;
    public byte ClearRed;
    public byte ClearGreen;
    public byte ClearBlue;

    protected virtual void Destruct()
    {
        Target.Delete();
    }

    public void Delete() => Destruct();

    public GameCamera()
    {
        Target.CopyFrom((SpaceObject?)null);
        ClearColor = false;
        ClearDepth = false;
        Fov = 35.0f;
        SetFovX(35.0f);
        Velocity = default;
        LastPosition = default;
    }

    public virtual void SetTarget(SpaceObject? @object)
    {
        Target.CopyFrom(@object);
    }

    public override bool SetParameter(string? name, string? value)
    {
        if (!base.SetParameter(name, value))
        {
            return false;
        }
        if (string.Equals(name, "fovx", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "fovy", StringComparison.OrdinalIgnoreCase))
        {
            Fov = FovX;
        }
        return true;
    }

    public virtual bool Activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        bool result = SetViewport(pane!.Value);
        if (result)
        {
            SetViewPane(pane);
        }
        return result;
    }

    public virtual void Deactivate()
    {
    }

    public virtual void SetViewPane(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        SetPane(pane!.Value);
        Letterbox.Refresh();
    }

    public void Setup()
    {
        Letterbox.Update(this, (float)FrameTiming.GetDelta());
        if (ClearColor || ClearDepth)
        {
            Clear();
        }
        OpenGl.SetViewportToCamera(this);
        OpenGl.SetCamera(this);
    }

    public void Clear()
    {
        global::Liberty.Graphics.ClearFlags mask = 0;
        bool letterbox = false;
        float red = 0.0f;
        float green = 0.0f;
        float blue = 0.0f;
        if (ClearColor)
        {
            red = (float)(ClearRed * (1.0 / 255.0));
            green = (float)(ClearGreen * (1.0 / 255.0));
            blue = (float)(ClearBlue * (1.0 / 255.0));
            if (Letterbox.IsOn())
            {
                letterbox = ClearRed != 0 || ClearGreen != 0 || ClearBlue != 0;
            }
            if (letterbox)
            {
                OpenGl.ClearColor(0.0f, 0.0f, 0.0f, 1.0f);
            }
            else
            {
                OpenGl.ClearColor(red, green, blue, 1.0f);
            }
            mask = global::Liberty.Graphics.ClearFlags.Color;
        }
        if (ClearDepth)
        {
            mask |= global::Liberty.Graphics.ClearFlags.Depth;
        }
        if (mask != 0)
        {
            OpenGl.SetViewportToCamera(null);
            OpenGl.Clear(mask);
            if (ClearColor && letterbox)
            {
                OpenGl.SetViewportToCamera(this);
                OpenGl.ClearColor(red, green, blue, 1.0f);
                OpenGl.Clear(global::Liberty.Graphics.ClearFlags.Color);
            }
        }
    }

    public virtual void Update(float delta)
    {
        Vector position = Position;
        if (delta != 0.0f)
        {
            Velocity = (position - LastPosition) / delta;
        }
        LastPosition = position;
    }

    public override Vector GetVelocity()
    {
        return Velocity;
    }

    public void FindNebulae()
    {
        float fadeDistanceSquared = CameraDistances.FadeDistance * CameraDistances.FadeDistance;
        CameraNebula.Current = null;
        CameraNebula.State = CameraNebula.None;
        CameraNebula.FadeDistanceSquared = 0.0f;
        if (!ClientConfig.IsOptionOn(ConfigOption.Effects) || !ClientConfig.IsOptionOn(ConfigOption.Nebula))
        {
            return;
        }

        foreach (INebula? nebula in CurrentSystem.GetNebulae())
        {
            float distance = EdgeDistanceSquared(nebula!.GetZone(), Position, 0.0f);

            if (CameraNebula.State == CameraNebula.None)
            {
                float immersion = nebula.GetImmersion(Position);
                if (immersion >= 1.0f)
                {
                    CameraNebula.State = CameraNebula.Inside;
                    CameraNebula.Current = nebula;
                    float fade = nebula.GetFadeDistance();
                    CameraNebula.FadeDistanceSquared = fade * fade;
                    DepthSort.Lists.Clear();
                    return;
                }
                if (immersion > 0.0f)
                {
                    if (CameraNebula.Current != null)
                    {
                        DepthSort.Lists.AddFar(new NebulaItem(CameraNebula.Current, fadeDistanceSquared));
                    }
                    CameraNebula.State = CameraNebula.Near;
                    CameraNebula.Current = nebula;
                    float fade = nebula.GetFadeDistance();
                    CameraNebula.FadeDistanceSquared = fade * fade;
                    continue;
                }
            }
            if (CameraNebula.State == CameraNebula.None && distance < fadeDistanceSquared)
            {
                if (CameraNebula.Current != null)
                {
                    DepthSort.Lists.AddFar(new NebulaItem(CameraNebula.Current, fadeDistanceSquared));
                }
                fadeDistanceSquared = distance;
                CameraNebula.Current = nebula;
                continue;
            }
            DepthSort.Lists.AddFar(new NebulaItem(nebula, distance));
        }
    }

    public void FindAsteroidFields()
    {
        float fadeDistanceSquared = CameraDistances.FadeDistance * CameraDistances.FadeDistance;
        float nearDistanceSquared = (float)((CameraDistances.FadeDistance * 0.25) * (CameraDistances.FadeDistance * 0.25));
        if (!ClientConfig.IsOptionOn(ConfigOption.Effects) || !ClientConfig.IsOptionOn(ConfigOption.AsteroidExt))
        {
            return;
        }

        foreach (AsteroidField? asteroidField in AsteroidFields.GetAll())
        {
            int cubeCount = asteroidField!.GetPieceCount();
            if (cubeCount == 1)
            {
                float distance = EdgeDistanceSquared(asteroidField.Zone, Position, nearDistanceSquared);
                if (distance < nearDistanceSquared)
                {
                    distance = nearDistanceSquared;
                }
                if (distance < fadeDistanceSquared)
                {
                    DepthSort.Lists.AddNear(new AsteroidCubeItem(asteroidField, distance, 0));
                }
                else
                {
                    DepthSort.Lists.AddFar(new AsteroidCubeItem(asteroidField, distance, 0));
                }
                continue;
            }

            Vector cameraPosition = Position;
            Transform inverse = InverseTransform;
            for (int cubeIndex = 0; cubeIndex < cubeCount; cubeIndex++)
            {
                Vector position = asteroidField.GetPiecePosition(cubeIndex);
                if (ObjectVisibility(inverse.RotateTranslate(position), asteroidField.GetPieceRadius(cubeIndex)) < global::Liberty.Engine.Cameras.Visibility.PartiallyVisible)
                {
                    continue;
                }
                double distance = (position - cameraPosition).MagnitudeSquared();
                if (fadeDistanceSquared < distance)
                {
                    DepthSort.Lists.AddFar(new AsteroidCubeItem(asteroidField, (float)distance, cubeIndex));
                }
                else
                {
                    if (nearDistanceSquared > distance)
                    {
                        distance = (nearDistanceSquared - distance) * 0.05f + nearDistanceSquared;
                    }
                    DepthSort.Lists.AddNear(new AsteroidCubeItem(asteroidField, (float)distance, cubeIndex));
                }
            }
        }
    }

    public void FindPlanetRings()
    {
        float fadeDistanceSquared = (CameraDistances.FadeDistance - 5000.0f) * (CameraDistances.FadeDistance - 5000.0f);
        if (!ClientConfig.IsOptionOn(ConfigOption.Effects))
        {
            return;
        }

        foreach (IPlanetRing? ring in PlanetaryRings.GetRings())
        {
            int pieceCount = ring!.GetPieceCount();
            if (pieceCount == 1)
            {
                float distance = EdgeDistanceSquared(ring.GetZone(), Position, 1.0f);
                if (distance < 1.0f)
                {
                    distance = 1.0f;
                }
                if (distance < fadeDistanceSquared)
                {
                    DepthSort.Lists.AddNear(new RingPieceItem(ring, distance, 0));
                }
                else
                {
                    DepthSort.Lists.AddFar(new RingPieceItem(ring, distance, 0));
                }
                continue;
            }

            Vector cameraPosition = Position;
            Transform inverse = InverseTransform;
            for (int pieceIndex = 0; pieceIndex < pieceCount; pieceIndex++)
            {
                float radius = ring.GetPieceRadius(pieceIndex);
                if (ring.GetPiecePosition(pieceIndex) is not Vector position)
                {
                    GameLog.Error("ring piece returned null position pointer");
                    continue;
                }
                if (ObjectVisibility(inverse.RotateTranslate(position), radius) < global::Liberty.Engine.Cameras.Visibility.PartiallyVisible)
                {
                    continue;
                }
                double distance = (position - cameraPosition).MagnitudeSquared();
                if (distance > fadeDistanceSquared)
                {
                    DepthSort.Lists.AddFar(new RingPieceItem(ring, (float)distance, pieceIndex));
                }
                else
                {
                    float radiusSquared = radius * radius;
                    if (distance < radiusSquared)
                    {
                        distance = 0.0;
                    }
                    else
                    {
                        distance -= radiusSquared;
                    }
                    DepthSort.Lists.AddNear(new RingPieceItem(ring, (float)distance, pieceIndex));
                }
            }
        }
    }

    public virtual void Render(SceneParts parts)
    {
        RenderOwn(parts);
    }

    public void RenderOwn(SceneParts parts)
    {
        ClientShip? player = (ClientShip?)Space.GetPlayer();
        if (player != null && (player.JumpState == 2 || player.JumpState == 3))
        {
            CameraNebula.Current = null;
            SetClip(ZNear, CameraDistances.FarDistance);
            if (FovX != Fov)
            {
                SetFovX(Fov);
            }
            player.JumpEffect!.Draw(this);
            player.Draw(this, new ObjectLod((ushort)global::Liberty.Engine.Cameras.Visibility.Undetermined, -1), null);
            if (ClientConfig.IsOptionOn(ConfigOption.Effects))
            {
                EffectSystem.DrawList(this, (float)FrameTiming.GetDelta(), EffectTypes.JumpEffects);
                EffectSystem.DrawList(this, (float)FrameTiming.GetDelta(), EffectTypes.EngineFire);
            }
            Rgb? color = player.JumpEffect.GetBackgroundColor();
            if (color != null)
            {
                SetClearColor(color.Value.R, color.Value.G, color.Value.B);
            }
            Cut = false;
            return;
        }

        DepthSort.Lists.Clear();
        FindNebulae();
        if (CameraNebula.State != CameraNebula.Inside)
        {
            SetClip(ZNear, CameraDistances.MaxZFar);
            FindAsteroidFields();
            FindPlanetRings();
            SetClip(ZNear, CameraDistances.FarDistance);
        }

        float farClip;
        if (CameraNebula.State != CameraNebula.Inside)
        {
            farClip = CameraDistances.FarDistance;
        }
        else
        {
            farClip = CameraNebula.Current!.GetFarClip();
            if (farClip > CameraDistances.FarDistance)
            {
                farClip = CameraDistances.FarDistance;
            }
        }
        SetClip(ZNear, farClip);
        DepthSort.Lists.FarDistance = farClip;

        if (ClientConfig.IsOptionOn(ConfigOption.Objects) && ClientConfig.IsOptionOn(ConfigOption.Solar))
        {
            SpatialPartition? spatial = ObjectDatabase.Instance!.GetSpatial(ObjectType.Solars);
            if (spatial != null)
            {
                SpatialPartition.QueryResult result = new SpatialPartition.QueryResult();
                if (spatial.Query(new Geometry.Sphere(Position, ObjectRange), result) > 0)
                {
                    for (uint solarIndex = 0; solarIndex < result.Count; solarIndex++)
                    {
                        ClientGameObject? @object = result[solarIndex] as ClientGameObject;
                        if (@object != null && !ObjectDatabase.IsLargeObject(@object))
                        {
                            DepthSort.Lists.AddObject(@object, this);
                        }
                    }
                }
            }
            int hudObjectCount = Hud.GetObjectCount();
            for (int hudObjectIndex = 0; hudObjectIndex < hudObjectCount; hudObjectIndex++)
            {
                DepthSort.Lists.AddObject(Hud.GetObject(hudObjectIndex), this);
            }
        }
        if ((parts & SceneParts.LargeObjects) != 0 && ClientConfig.IsOptionOn(ConfigOption.Solar) && ClientConfig.IsOptionOn(ConfigOption.Objects))
        {
            LargeObjects objects = new LargeObjects();
            for (ClientGameObject? @object = objects.First(); @object != null; @object = objects.Next())
            {
                if (ClientConfig.IsOptionOn(ConfigOption.Planets) || !Solar.Cast(@object)!.IsPlanetary())
                {
                    DepthSort.Lists.AddObject(@object, this);
                }
            }
        }
        if (ClientConfig.IsOptionOn(ConfigOption.Objects))
        {
            if ((parts & SceneParts.Ships) != 0 && ClientConfig.IsOptionOn(ConfigOption.Ships))
            {
                DepthSort.Lists.AddObjects((int)ObjectKind.Ship, this);
            }
            if ((parts & SceneParts.Projectiles) != 0 && ClientConfig.IsOptionOn(ConfigOption.Projectiles))
            {
                DepthSort.Lists.AddObjects((int)ObjectKind.Guided, this);
                DepthSort.Lists.AddObjects((int)ObjectKind.Mine, this);
                DepthSort.Lists.AddObjects((int)ObjectKind.Countermeasure, this);
            }
            if ((parts & SceneParts.Loot) != 0 && ClientConfig.IsOptionOn(ConfigOption.Debris))
            {
                DepthSort.Lists.AddObjects((int)ObjectKind.Loot, this);
            }
            if ((parts & SceneParts.Objects) != 0 && ClientConfig.IsOptionOn(ConfigOption.Debris))
            {
                DepthSort.Lists.AddObjects((int)ObjectKind.Object, this);
            }
        }
        DepthSort.Lists.Sort();

        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullClockwise);
        if (CameraNebula.State != CameraNebula.Inside && ClientConfig.IsOptionOn(ConfigOption.Background) && (parts & SceneParts.Background) != 0)
        {
            CurrentSystem.DrawBackground(this);
        }
        DepthSort.Lists.DrawFar(this);
        DepthSort.Lists.Draw(this);

        if ((parts & SceneParts.Effects) != 0)
        {
            EngineLight.DisableAll();
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 0u);
            if (ClientConfig.IsOptionOn(ConfigOption.Effects))
            {
                if (CameraNebula.State != CameraNebula.None)
                {
                    global::System.ReadOnlySpan<float> black = [0.0f, 0.0f, 0.0f];
                    float fogEnd = CameraNebula.Current!.GetFogEnd(Position);
                    float fogStart = CameraNebula.Current.GetFogStart();
                    OpenGl.SetFog(black, fogStart, fogEnd);
                }
                else
                {
                    OpenGl.Disable(OpenGl.Fog);
                }
                SetClip(ZNear, farClip);
                EffectSystem.DrawList(this, (float)FrameTiming.GetDelta(), -1);
                OpenGl.Disable(OpenGl.Fog);
            }
            DrawStars();
        }
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFFu);

        Rgb backgroundColor = CurrentSystem.GetBackgroundColor();
        if (CameraNebula.Current != null && CameraNebula.Current.GetFogAmount() >= 1.0f)
        {
            Vector fogColor = CameraNebula.Current.GetFlashingFogColor();
            backgroundColor.R = (byte)FloatToInt(fogColor.X * 255.0f);
            backgroundColor.G = (byte)FloatToInt(fogColor.Y * 255.0f);
            backgroundColor.B = (byte)FloatToInt(fogColor.Z * 255.0f);
        }
        SetClearColor(backgroundColor.R, backgroundColor.G, backgroundColor.B);
        Cut = false;
    }

    public virtual void DrawStars()
    {
        DrawStarsFirst();
        DrawStarsSecond();
    }

    public void DrawStarsFirst()
    {
        if (!StarsShown())
        {
            return;
        }
        foreach (StarEffects.Star? star in StarEffects.GetStars()!)
        {
            if (CameraNebula.State != CameraNebula.Inside)
            {
                star!.DrawFirst(this);
            }
            else
            {
                star!.OcclusionFade = 1.0f;
            }
        }
    }

    public void DrawStarsSecond()
    {
        if (!StarsShown())
        {
            return;
        }
        foreach (StarEffects.Star? star in StarEffects.GetStars()!)
        {
            star!.DrawSecond(this, 1.0f);
        }
    }

    public virtual int GetSoundViewMode()
    {
        return 1;
    }

    public class NebulaItem : DepthSort.Item
    {
        public NebulaItem(INebula? nebula, float distance)
        {
            this.Nebula = nebula;
            this.DistanceSquared = distance;
        }

        public override void Render(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            Nebula!.DrawExterior(camera);
            Nebula.DrawInterior(camera);
        }

        public INebula? Nebula;
    }

    public class AsteroidCubeItem : DepthSort.Item
    {
        public AsteroidCubeItem(AsteroidField? asteroidField, float distance, int cubeIndex)
        {
            this.AsteroidField = asteroidField;
            this.CubeIndex = cubeIndex;
            this.DistanceSquared = distance;
        }

        public override void Render(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            AsteroidField!.DrawPiece(camera, CubeIndex);
        }

        public AsteroidField? AsteroidField;
        public int CubeIndex;
    }

    public class RingPieceItem : DepthSort.Item
    {
        public RingPieceItem(IPlanetRing? ring, float distance, int pieceIndex)
        {
            this.Ring = ring;
            this.PieceIndex = pieceIndex;
            this.DistanceSquared = distance;
        }

        public override void Render(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            Ring!.DrawPiece(camera, PieceIndex);
        }

        public IPlanetRing? Ring;
        public int PieceIndex;
    }

    internal static bool StarsShown()
    {
        return ClientConfig.IsOptionOn(ConfigOption.Effects) && ClientConfig.IsOptionOn(ConfigOption.Sun) && ClientConfig.IsOptionOn(ConfigOption.SunEffects);
    }

    internal static float EdgeDistanceSquared(Universe.Zone? zone, in Vector from, float valueInside)
    {
        Vector direction = zone!.GetPosition() - from;
        float length = FastMath.Length(direction);
        direction /= length;
        float edge = zone.GetEdgeDistance(direction);
        if (length <= edge)
        {
            return valueInside;
        }
        float outside = length - edge;
        return outside * outside;
    }

    public static float ObjectRange = 10000.0f;
}
