using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class ClientSolar : ClientEquippedObject
{
    public StarEffects.Star? Star;
    public bool RingActive;
    public IdString JumpEffect = new();
    public JumpGateEffect? JumpGateEffect;

    public ClientSolar() : base((uint)ObjectKind.Solar)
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
            EquippedObject.Cast(Link.CommonObject)!.Disconnect(ObjectDatabase.Instance);
            EquippedObject.Cast(Link.CommonObject)!.Disconnect();
        }

        base.Destruct();
    }

    public override bool FindCommonObject(uint id)
    {
        Link.CommonObject = GameObject.Find(id, GameObject.Class.Solar);
        GetCommonSolar(this)?.Connect((INotify)this);
        return Link.CommonObject != null;
    }

    public override void MakeCommonObject(Archetype.Root? archetype)
    {
        CreateCommonObject(GameObject.Class.Solar, archetype);
        GetCommonSolar(this)!.Open(archetype);
        GetCommonSolar(this)!.Connect((INotify)this);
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
            GetCommonSolar(this)!.Update(deltaTime, UpdateFlags.Dumb);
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

    public override void Notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.DockAnimation:
                if (GetCommonSolar(this)!.EquippedArchetype()!.DockingCamera)
                {
                    PlayDockSound(this, (bool)data!);
                }
                break;

            case INotify.Event.SystemGate:
                switch ((int)data!)
                {
                    case (int)GateState.GateOpening:
                        PlayDockSound(this, true);
                        if ((GetObjectType() & GateTypes) != 0 && JumpGateEffect == null)
                        {
                            JumpGateEffect = new JumpGateEffect(this);
                        }
                        break;

                    case (int)GateState.GateClosing:
                        PlayDockSound(this, false);
                        if ((GetObjectType() & GateTypes) != 0 && JumpGateEffect != null)
                        {
                            JumpGateEffect.Close();
                        }
                        break;

                    case (int)GateState.GateClosed:
                        if ((GetObjectType() & GateTypes) != 0)
                        {
                            JumpGateEffect?.Delete();
                            JumpGateEffect = null;
                        }
                        break;
                }
                break;

            case INotify.Event.SetShieldInternal:
                if (GetCommonSolar(this)!.IsLaneRing())
                {
                    RingActive = TradeLane.SetRingState(this, (bool)data!);
                }
                break;

            default:
                break;
        }

        base.Notify(@event, data);
    }

    public override float GetRadius(ref Vector center)
    {
        if (Star != null)
        {
            center = Star.GetCenter();
            return Star.GetRadius();
        }

        if (GetCommonSolar(this)!.IsPlanetary())
        {
            float radius = 0.0f;
            EngineHost.Engine.GetInstanceBoundingSphere(GetIndex(), global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
            center = GetTransform().RotateTranslate(center);
            return radius;
        }

        return base.GetRadius(ref center);
    }

    public override ObjectLod Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod lod, global::Liberty.Rendering.Materials.IMaterial? appearance)
    {
        ObjectLod result = new ObjectLod(0, -1);
        Solar? solar = GetCommonSolar(this);

        if (Star != null)
        {
            if (ClientConfig.IsOptionOn(ConfigOption.Sun))
            {
                Star.Draw(camera);
                return new ObjectLod(StarVisibility, -1);
            }
        }
        else if ((solar!.Type & PlanetaryTypes) != 0)
        {
            if (ClientConfig.IsOptionOn(ConfigOption.Planets))
            {
                result = base.Draw(camera, lod, appearance);
            }
        }
        else if ((solar.Type & ObjectType.BlackHole) == 0)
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
                    result = new ObjectLod((ushort)Wireframe.DrawSolid(camera, GetIndex(), true, color, false, scale,
                        false, 0), -1);
                    if (result.Visibility >= OutlineVisibility && solar.IsWaypoint())
                    {
                        color = s_waypointOutline;
                        color.A = (byte)FloatToInt(alpha * 255.0f);
                        Wireframe.Draw(camera, GetIndex(), true, color, false, scale, 0);
                    }
                }
            }
        }

        return result;
    }

    public void ActivateObject(bool activate, uint shipId)
    {
        Solar? solar = Solar.Cast(Link.CommonObject);
        if ((solar!.Type & ObjectType.TradelaneRing) != 0)
        {
            TradeLane.ActivateRing(this, shipId, activate);
        }
        if (!GameMode.IsSinglePlayer())
        {
            solar.Activate(activate, shipId);
        }
    }

    public override void HitByObject(CollisionContact collision, ushort subObject, ClientGameObject? other)
    {
        if ((GetCommonSolar(this)!.Type & UnhitTypes) == 0)
        {
            base.HitByObject(collision, subObject, other);
        }
    }

    public override void HitByMunition(CollisionContact collision, ushort subObject, ClientGameObject? munition)
    {
        if ((GetCommonSolar(this)!.Type & UnhitTypes) == 0)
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
                PlanetaryRings.Create()!.Load(file, ringZone);
            }
            else if (ini.IsValue("burn_color"))
            {
            }
            else if (ini.IsValue("voice"))
            {
                GetCommonSolar(this)!.VoiceId = NicknameId.Create(ini.GetValueString());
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
                Star!.Load(file, ini.GetValueString());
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

        for (ClientGameObject? solarObject = ObjectDatabase.First((int)ObjectKind.Solar); solarObject != null; solarObject = solarObject.Next)
        {
            if ((Solar.Cast(solarObject)!.Type & PlanetaryTypes) == 0)
            {
                continue;
            }

            global::Liberty.Rendering.Meshes.SphereMeshInstance? mesh;
            if ((mesh = RenderHost.Renderer.QueryInstance(SimpleObject.Cast(solarObject)!.GetIndex(), typeof(global::Liberty.Rendering.Meshes.SphereMeshInstance)) as global::Liberty.Rendering.Meshes.SphereMeshInstance) == null)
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
        Solar.Cast(solar)!.Initialize(parameters);
        archetype.ClientObject!.Load();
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
    internal const int OutlineVisibility = 3;
    internal const ushort StarVisibility = 4;
    internal const ObjectType GateTypes = ObjectType.JumpGate | ObjectType.JumpHole;
    internal const ObjectType UnhitTypes = ObjectType.Moon | ObjectType.Planet | ObjectType.Sun | ObjectType.BlackHole;
    internal const ObjectType PlanetaryTypes = ObjectType.Moon | ObjectType.Planet | ObjectType.Sun;

    public enum GateState
    {
        GateOpening = 0,
        GateOpen = 1,
        GateClosing = 2,
        GateClosed = 3,
    }

    internal static Solar? GetCommonSolar(ClientSolar? solar)
    {
        return Solar.Cast(solar);
    }

    internal static void PlayDockSound(ClientSolar? solar, bool open)
    {
        ArchetypeClient.Solar? clientSolar = (ArchetypeClient.Solar?)GetCommonSolar(solar)!.SolarArchetype()!.ClientObject;
        EffectArchetype soundEffect = new EffectArchetype();
        soundEffect.SoundEffect = ArchetypeClient.IniSound.Find(open ? clientSolar!.OpenSound : clientSolar!.CloseSound);
        Transform identity = Transform.Identity;
        CreateEffectFactory.Basic.Create(soundEffect, solar, solar!.GetIndex(), identity, null);
        soundEffect.Delete();
    }
}
