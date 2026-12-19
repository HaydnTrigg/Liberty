using System;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Engine.Cameras;
using Liberty.Game.Common.Ai;
using Liberty.Graphics;

namespace Liberty.Client.Flight;

public class GameCamera : EngineCamera
{
    public virtual bool IsFinished() => false;

    public virtual bool HandleKeyEvent(ReadOnlySpan<UserCommand> @event) => false;

    public void SetClearColor(byte red, byte green, byte blue)
    {
        ClearColor = true;
        ClearRed = red;
        ClearGreen = green;
        ClearBlue = blue;
    }

    public readonly Watcher<SpaceObject> Target = new();
    public float Fov;
    public Vector LastPosition;
    public Vector Velocity;
    public bool ClearColor;
    public bool ClearDepth;
    public byte ClearRed;
    public byte ClearGreen;
    public byte ClearBlue;

    public virtual void Delete() => Target.Delete();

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

    public virtual void SetTarget(SpaceObject? @object) => Target.CopyFrom(@object);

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

    protected SpaceObject RequiredTarget => Target.Get() ?? throw new InvalidOperationException("The camera looks at no object.");

    public virtual bool Activate(ViewPane pane)
    {
        bool result = SetViewport(pane);
        if (result)
        {
            SetViewPane(pane);
        }
        return result;
    }

    public virtual void Deactivate()
    {
    }

    public virtual void SetViewPane(ViewPane pane)
    {
        SetPane(pane);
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
        }
        if (ClearColor || ClearDepth)
        {
            OpenGl.SetViewportToCamera(null);
            OpenGl.Clear(ClearColor, ClearDepth);
            if (ClearColor && letterbox)
            {
                OpenGl.SetViewportToCamera(this);
                OpenGl.ClearColor(red, green, blue, 1.0f);
                OpenGl.Clear(color: true, depth: false);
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

    public override Vector GetVelocity() => Velocity;

    public void FindNebulae()
    {
        float fadeDistanceSquared = CameraDistances.FadeDistance * CameraDistances.FadeDistance;
        CameraNebula.Current = null;
        CameraNebula.State = NebulaView.None;
        CameraNebula.FadeDistanceSquared = 0.0f;
        if (!ClientConfig.IsOptionOn(ConfigOption.Effects) || !ClientConfig.IsOptionOn(ConfigOption.Nebula))
        {
            return;
        }

        foreach (Nebulae.Nebula nebula in CurrentSystem.GetNebulae())
        {
            float distance = EdgeDistanceSquared(nebula.RequiredZone, Position, 0.0f);

            if (CameraNebula.State == NebulaView.None)
            {
                float immersion = nebula.GetImmersion(Position);
                if (immersion >= 1.0f)
                {
                    CameraNebula.State = NebulaView.Inside;
                    CameraNebula.Current = nebula;
                    float fade = nebula.FadeDistance;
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
                    CameraNebula.State = NebulaView.Near;
                    CameraNebula.Current = nebula;
                    float fade = nebula.FadeDistance;
                    CameraNebula.FadeDistanceSquared = fade * fade;
                    continue;
                }
            }
            if (CameraNebula.State == NebulaView.None && distance < fadeDistanceSquared)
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

        foreach (AsteroidField asteroidField in AsteroidFields.All)
        {
            int cubeCount = asteroidField.GetPieceCount();
            if (cubeCount == 1)
            {
                float distance = EdgeDistanceSquared(asteroidField.RequiredZone, Position, nearDistanceSquared);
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
                if (ObjectVisibility(inverse.RotateTranslate(position), asteroidField.GetPieceRadius(cubeIndex)) < Visibility.PartiallyVisible)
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

        foreach (PlanetaryRings.PlanetRing ring in PlanetaryRings.Rings)
        {
            int pieceCount = ring.PieceCount;
            if (pieceCount == 1)
            {
                float distance = EdgeDistanceSquared(ring.RequiredZone, Position, 1.0f);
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
                    Log.Error("ring piece returned null position pointer");
                    continue;
                }
                if (ObjectVisibility(inverse.RotateTranslate(position), radius) < Visibility.PartiallyVisible)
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

    public virtual void Render() => RenderOwn();

    public void RenderOwn()
    {
        ClientShip? player = (ClientShip?)Space.GetPlayer();
        if (player != null && (player.JumpState == JumpState.OutTunnel || player.JumpState == JumpState.InTunnel))
        {
            CameraNebula.Current = null;
            SetClip(ZNear, CameraDistances.FarDistance);
            if (FovX != Fov)
            {
                SetFovX(Fov);
            }
            JumpEffect jump = player.RequiredJumpEffect;
            jump.Draw(this);
            player.Draw(this, new ObjectLod(Visibility.Undetermined, LodLevel.NotDrawn), null);
            if (ClientConfig.IsOptionOn(ConfigOption.Effects))
            {
                EffectSystem.DrawList(this, (float)FrameTiming.GetDelta(), EffectType.JumpEffects);
                EffectSystem.DrawList(this, (float)FrameTiming.GetDelta(), EffectType.EngineFire);
            }
            Rgb? color = jump.BackgroundColor;
            if (color != null)
            {
                SetClearColor(color.Value.R, color.Value.G, color.Value.B);
            }
            Cut = false;
            return;
        }

        DepthSort.Lists.Clear();
        FindNebulae();
        if (CameraNebula.State != NebulaView.Inside)
        {
            SetClip(ZNear, CameraDistances.MaxZFar);
            FindAsteroidFields();
            FindPlanetRings();
            SetClip(ZNear, CameraDistances.FarDistance);
        }

        float farClip;
        if (CameraNebula.State != NebulaView.Inside)
        {
            farClip = CameraDistances.FarDistance;
        }
        else
        {
            farClip = CameraNebula.RequiredCurrent.GetFarClip();
            if (farClip > CameraDistances.FarDistance)
            {
                farClip = CameraDistances.FarDistance;
            }
        }
        SetClip(ZNear, farClip);
        DepthSort.Lists.FarDistance = farClip;

        if (ClientConfig.IsOptionOn(ConfigOption.Objects) && ClientConfig.IsOptionOn(ConfigOption.Solar))
        {
            if (ObjectDatabase.Instance.GetSpatial(ObjectTypeSet.Solars) is { } spatial)
            {
                SpatialPartition<SpaceObject>.QueryResult result = new SpatialPartition<SpaceObject>.QueryResult();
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
        if (ClientConfig.IsOptionOn(ConfigOption.Solar) && ClientConfig.IsOptionOn(ConfigOption.Objects))
        {
            LargeObjects objects = new LargeObjects();
            for (ClientGameObject? @object = objects.First(); @object != null; @object = objects.Next())
            {
                if (ClientConfig.IsOptionOn(ConfigOption.Planets) || !@object.RequireCommonObject<Solar>().IsPlanetary())
                {
                    DepthSort.Lists.AddObject(@object, this);
                }
            }
        }
        if (ClientConfig.IsOptionOn(ConfigOption.Objects))
        {
            if (ClientConfig.IsOptionOn(ConfigOption.Ships))
            {
                DepthSort.Lists.AddObjects(ObjectKind.Ship, this);
            }
            if (ClientConfig.IsOptionOn(ConfigOption.Projectiles))
            {
                DepthSort.Lists.AddObjects(ObjectKind.Guided, this);
                DepthSort.Lists.AddObjects(ObjectKind.Mine, this);
                DepthSort.Lists.AddObjects(ObjectKind.Countermeasure, this);
            }
            if (ClientConfig.IsOptionOn(ConfigOption.Debris))
            {
                DepthSort.Lists.AddObjects(ObjectKind.Loot, this);
            }
            if (ClientConfig.IsOptionOn(ConfigOption.Debris))
            {
                DepthSort.Lists.AddObjects(ObjectKind.Object, this);
            }
        }
        DepthSort.Lists.Sort();

        RenderHost.Pipeline.States.CullMode = CullMode.Clockwise;
        if (CameraNebula.State != NebulaView.Inside && ClientConfig.IsOptionOn(ConfigOption.Background))
        {
            CurrentSystem.DrawBackground(this);
        }
        DepthSort.Lists.DrawFar(this);
        DepthSort.Lists.Draw(this);

        EngineLight.DisableAll();
        RenderHost.Pipeline.States.Lighting = false;
        if (ClientConfig.IsOptionOn(ConfigOption.Effects))
        {
            if (CameraNebula.State != NebulaView.None)
            {
                ReadOnlySpan<float> black = [0.0f, 0.0f, 0.0f];
                float fogEnd = CameraNebula.RequiredCurrent.GetFogEnd(Position);
                float fogStart = CameraNebula.RequiredCurrent.FogStart;
                OpenGl.SetFog(black, fogStart, fogEnd);
            }
            else
            {
                OpenGl.Disable(GlCapability.Fog);
            }
            SetClip(ZNear, farClip);
            EffectSystem.DrawList(this, (float)FrameTiming.GetDelta(), null);
            OpenGl.Disable(GlCapability.Fog);
        }
        DrawStars();
        RenderHost.Pipeline.States.Ambient = 0xFFFFFFFFu;

        Rgb backgroundColor = CurrentSystem.GetBackgroundColor();
        if (CameraNebula.Current != null && CameraNebula.Current.FogAmount >= 1.0f)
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
        foreach (StarEffects.Star star in StarEffects.Stars)
        {
            if (CameraNebula.State != NebulaView.Inside)
            {
                star.DrawFirst(this);
            }
            else
            {
                star.OcclusionFade = 1.0f;
            }
        }
    }

    public void DrawStarsSecond()
    {
        if (!StarsShown())
        {
            return;
        }
        foreach (StarEffects.Star star in StarEffects.Stars)
        {
            star.DrawSecond(this, 1.0f);
        }
    }

    public virtual SoundViewMode GetSoundViewMode() => SoundViewMode.Outside;

    public class NebulaItem : DepthSort.Item
    {
        public NebulaItem(Nebulae.Nebula nebula, float distance)
        {
            this.Nebula = nebula;
            this.DistanceSquared = distance;
        }

        public override void Render(IRenderCamera camera)
        {
            Nebula.DrawExterior(camera);
            Nebula.DrawInterior(camera);
        }

        public Nebulae.Nebula Nebula;
    }

    public class AsteroidCubeItem : DepthSort.Item
    {
        public AsteroidCubeItem(AsteroidField asteroidField, float distance, int cubeIndex)
        {
            this.AsteroidField = asteroidField;
            this.CubeIndex = cubeIndex;
            this.DistanceSquared = distance;
        }

        public override void Render(IRenderCamera camera) => AsteroidField.DrawPiece(camera, CubeIndex);

        public AsteroidField AsteroidField;
        public int CubeIndex;
    }

    public class RingPieceItem : DepthSort.Item
    {
        public RingPieceItem(PlanetaryRings.PlanetRing ring, float distance, int pieceIndex)
        {
            this.Ring = ring;
            this.PieceIndex = pieceIndex;
            this.DistanceSquared = distance;
        }

        public override void Render(IRenderCamera camera) => Ring.DrawPiece(camera, PieceIndex);

        public PlanetaryRings.PlanetRing Ring;
        public int PieceIndex;
    }

    internal static bool StarsShown() =>
        ClientConfig.IsOptionOn(ConfigOption.Effects) && ClientConfig.IsOptionOn(ConfigOption.Sun) && ClientConfig.IsOptionOn(ConfigOption.SunEffects);

    internal static float EdgeDistanceSquared(Universe.Zone zone, in Vector from, float valueInside)
    {
        Vector direction = zone.GetPosition() - from;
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

    public static readonly float ObjectRange = 10000.0f;
}
