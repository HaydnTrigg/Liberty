using System;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientSolar : ClientEquippedObject
{
    public StarEffects.Star? Star;
    public bool RingActive;
    public IdString JumpEffect = new();
    public JumpGateEffect? JumpGateEffect;

    public ClientSolar() : base(ObjectKind.Solar)
    {
        Star = null;
        RingActive = true;
        JumpGateEffect = null;
    }

    protected override void Destruct()
    {
        JumpGateEffect?.Delete();

        if (Link.CommonObject != null)
        {
            CommonSolar().Disconnect(ObjectDatabase.Instance);
            CommonSolar().Disconnect();
        }

        base.Destruct();
    }

    public override bool FindCommonObject(ObjectId id)
    {
        Link.CommonObject = GameObject.Find(id, GameObject.Class.Solar);
        GetCommonSolar(this)?.Connect((INotify)this);
        return Link.CommonObject != null;
    }

    public override void MakeCommonObject(Archetype.Root archetype)
    {
        CreateCommonObject(GameObject.Class.Solar, archetype);
        CommonSolar().Open(archetype);
        CommonSolar().Connect((INotify)this);
    }

    public override void OnCreated()
    {
        base.OnCreated();
        Zone = CurrentSystem.FindNebula(GetPosition(), out ZoneImmersion, null);
    }

    public override void Update(float deltaTime)
    {
        if (!GameMode.IsSinglePlayer())
        {
            CommonSolar().Update(deltaTime, UpdateLevel.Dumb);
        }
        base.Update(deltaTime);
        if (JumpGateEffect != null)
        {
            JumpGateEffect.Update(deltaTime);
        }
        if (Star != null)
        {
            Star.Update(deltaTime);
        }
    }

    public override void Notify(Notification notification)
    {
        switch (notification)
        {
            case DockAnimationNotification dock:
                if (CommonSolar().EquippedArchetype().DockingCamera)
                {
                    PlayDockSound(this, dock.Opening);
                }
                break;

            case SystemGateNotification gate:
                switch (gate.Notice)
                {
                    case Solar.GateNotice.Opening:
                        PlayDockSound(this, true);
                        if (GetObjectType() is ObjectType.JumpGate or ObjectType.JumpHole && JumpGateEffect == null)
                        {
                            JumpGateEffect = new JumpGateEffect(this);
                        }
                        break;

                    case Solar.GateNotice.Closing:
                        PlayDockSound(this, false);
                        if (GetObjectType() is ObjectType.JumpGate or ObjectType.JumpHole && JumpGateEffect != null)
                        {
                            JumpGateEffect.Close();
                        }
                        break;

                    case Solar.GateNotice.Closed:
                        if (GetObjectType() is ObjectType.JumpGate or ObjectType.JumpHole)
                        {
                            JumpGateEffect?.Delete();
                            JumpGateEffect = null;
                        }
                        break;
                }
                break;

            case SetShieldInternalNotification shield:
                if (CommonSolar().IsLaneRing())
                {
                    RingActive = TradeLane.SetRingState(this, shield.Online);
                }
                break;

            default:
                break;
        }

        base.Notify(notification);
    }

    public override float GetRadius(ref Vector center)
    {
        if (Star != null)
        {
            center = Star.GetCenter();
            return Star.GetRadius();
        }

        if (CommonSolar().IsPlanetary())
        {
            float radius = 0.0f;
            EngineHost.Engine.GetInstanceBoundingSphere(GetIndex(), out radius, out center);
            center = GetTransform().RotateTranslate(center);
            return radius;
        }

        return base.GetRadius(ref center);
    }

    public override ObjectLod Draw(global::Liberty.Engine.Cameras.IRenderCamera camera, ObjectLod lod, global::Liberty.Rendering.Materials.IMaterial? appearance)
    {
        ObjectLod result = new ObjectLod(global::Liberty.Engine.Cameras.Visibility.Undetermined, LodLevel.NotDrawn);
        Solar solar = CommonSolar();

        if (Star != null)
        {
            if (ClientConfig.IsOptionOn(ConfigOption.Sun))
            {
                Star.Draw(camera);
                return new ObjectLod(global::Liberty.Engine.Cameras.Visibility.FullyVisible, LodLevel.NotDrawn);
            }
        }
        else if (solar.Type.IsPlanetary)
        {
            if (ClientConfig.IsOptionOn(ConfigOption.Planets))
            {
                result = base.Draw(camera, lod, appearance);
            }
        }
        else if (solar.Type != ObjectType.BlackHole)
        {
            if (!solar.IsWaypoint())
            {
                result = base.Draw(camera, lod, appearance);
            }
            else if (Mouse.IsEnabled() && HudWaypoint.Current != null)
            {
                bool shown = HudWaypoint.Current.IsTargeted();
                float alpha = HudWaypoint.Current.GetFade();
                if (shown)
                {
                    Rgba color = InterfaceColors.Waypoint;
                    float scale = 1.0f;
                    ClientGameObject? player = Space.GetPlayer();
                    if (player != null)
                    {
                        float distance = (GetPosition() - player.GetPosition()).Magnitude();
                        if (distance > WaypointScaleDistance)
                        {
                            scale = distance * (1.0f / 2000.0f);
                            if (scale > MaxWaypointScale)
                            {
                                scale = MaxWaypointScale;
                            }
                        }
                    }

                    color.A = (byte)FloatToInt(color.A * alpha);
                    result = new ObjectLod(Wireframe.DrawSolid(camera, GetIndex(), true, color, false, scale,
                        false), LodLevel.NotDrawn);
                    if (result.Visibility >= global::Liberty.Engine.Cameras.Visibility.PartiallyVisible && solar.IsWaypoint())
                    {
                        color = s_waypointOutline;
                        color.A = (byte)FloatToInt(alpha * 255.0f);
                        Wireframe.Draw(camera, GetIndex(), true, color, false, scale);
                    }
                }
            }
        }

        return result;
    }

    public void ActivateObject(bool activate, uint dockPointOrShip)
    {
        Solar solar = CommonSolar();
        if (solar.Type == ObjectType.TradelaneRing)
        {
            TradeLane.ActivateRing(this, new ObjectId(dockPointOrShip), activate);
        }
        if (!GameMode.IsSinglePlayer())
        {
            solar.Activate(activate, dockPointOrShip);
        }
    }

    public override void HitByObject(CollisionContact collision, ushort subObject, ClientGameObject other)
    {
        if (CommonSolar().Type is not (ObjectType.Moon or ObjectType.Planet or ObjectType.Sun or ObjectType.BlackHole))
        {
            base.HitByObject(collision, subObject, other);
        }
    }

    public override void HitByMunition(CollisionContact collision, ushort subObject, ClientGameObject munition)
    {
        if (CommonSolar().Type is not (ObjectType.Moon or ObjectType.Planet or ObjectType.Sun or ObjectType.BlackHole))
        {
            base.HitByMunition(collision, subObject, munition);
        }
    }

    public override void Explode(Vector? position)
    {
        base.Explode(position);
    }

    public void Load(IniFileReader ini)
    {
        base.OnCreated();

        while (ini.ReadValue())
        {
            if (ini.IsValue("ring"))
            {
                string ringZone = ini.GetValueString(0) ?? "";
                string file = ini.GetValueString(1) ?? "";
                PlanetaryRings.Create().Load(file, ringZone);
            }
            else if (ini.IsValue("burn_color"))
            {
            }
            else if (ini.IsValue("voice"))
            {
                CommonSolar().VoiceId = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("jump_effect"))
            {
                JumpEffect.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("star"))
            {
                Star = StarEffects.Create(this);
                string file = "";
                GamePaths.GetFileSystemPath(ref file, "solar\\stararch.ini", global::Liberty.Files.FileSystems.DataFolder.Files);
                Star.Load(file, ini.GetValueString());
            }
        }

        Zone = CurrentSystem.FindNebula(GetPosition(), out ZoneImmersion, null);
    }

    public JumpGateEffect? GetJumpGateEffect()
    {
        return JumpGateEffect;
    }

    public static void SetLodScale(float scale)
    {
        float lod = scale + scale - 1.0f;
        if (lod > 1.0f)
        {
            lod = 1.0f;
        }
        else if (lod < 0.0f)
        {
            lod = 0.0f;
        }

        int level = FloatToInt(3.0f * lod + 7.0f);
        int pixelError = FloatToInt(3.5f - (lod + lod));

        for (ClientGameObject? solarObject = ObjectDatabase.First(ObjectKind.Solar); solarObject != null; solarObject = solarObject.Next)
        {
            Solar common = (Solar)solarObject.RequiredCommonObject;
            if (!common.Type.IsPlanetary)
            {
                continue;
            }

            global::Liberty.Rendering.Meshes.SphereMeshInstance? mesh;
            if ((mesh = RenderHost.Renderer.QueryInstance(common.GetIndex(), typeof(global::Liberty.Rendering.Meshes.SphereMeshInstance)) as global::Liberty.Rendering.Meshes.SphereMeshInstance) == null)
            {
                continue;
            }
            mesh.SetMaxTessellationLevel(level);
            mesh.SetPixelError((float)pixelError);
        }
    }

    public static void Create(IniFileReader ini)
    {
        IniFileReader.State state = new();
        ini.GetState(state);

        Archetype.Solar? archetype = null;
        Solar.CreateParameters parameters = new();
        Solar.ReadObject(ini, ref archetype, parameters);
        parameters.ObjectDatabase = ObjectDatabase.Instance;
        if (archetype == null)
        {
            return;
        }

        archetype.Load();
        ClientSolar solar = new ClientSolar();
        solar.MakeCommonObject(archetype);
        solar.CommonSolar().Initialize(parameters);
        archetype.RequiredClientObject.Load();
        ArchetypeClient.LoadEquipment(parameters.Equipment);
        MaterialHookups.HookUpInstance(solar.GetIndex());

        ini.SetState(state);
        solar.Load(ini);
        ObjectDatabase.Add(solar, false);
        archetype.Release();
    }

    internal const float WaypointScaleDistance = 2500.0f;
    internal const float MaxWaypointScale = 99.0f;
    internal static readonly Rgba s_waypointOutline = new(255, 128, 255, 255);
    public Solar CommonSolar()
    {
        return Solar.Cast(this) ?? throw new InvalidOperationException("The client object is linked to no solar.");
    }

    internal static Solar? GetCommonSolar(ClientSolar? solar)
    {
        return Solar.Cast(solar);
    }

    internal static void PlayDockSound(ClientSolar solar, bool open)
    {
        ArchetypeClient.Solar clientSolar = (ArchetypeClient.Solar)solar.CommonSolar().SolarArchetype().RequiredClientObject;
        EffectArchetype soundEffect = new EffectArchetype();
        soundEffect.SoundEffect = ArchetypeClient.IniSound.Find(open ? clientSolar.OpenSound : clientSolar.CloseSound);
        Transform identity = Transform.Identity;
        CreateEffectFactory.Basic.Create(soundEffect, solar, solar.GetIndex(), identity, null);
        soundEffect.Delete();
    }
}
