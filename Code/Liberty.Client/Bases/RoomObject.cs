using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Engine.Thorn;
using Liberty.Graphics;
using Liberty.Rendering.Alchemy;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Materials.Appearance;
using Liberty.Rendering.Meshes;

namespace Liberty.Client.Bases;

public class RoomObject : SupportObject, Event.IHandler
{
    public BaseCamera RequiredCamera => Camera ?? throw new InvalidOperationException("The room has no camera.");

    public Universe.Base UniverseBase => Universe.GetBase(Base) ?? throw new InvalidOperationException("The universe has no such base.");

    public RoomCameraInfo? FindCamera(string? name)
    {
        for (int cameraIndex = 0; cameraIndex < RoomData.Cameras.Count(); cameraIndex++)
        {
            RoomCameraInfo roomCamera = RoomData.Cameras[cameraIndex];
            if (string.Equals(name, roomCamera.Name, StringComparison.OrdinalIgnoreCase))
            {
                return roomCamera;
            }
        }
        return null;
    }

    public int FindCharacterIndex(uint key)
    {
        for (int slot = 0; slot < MaxCharacters; slot++)
        {
            if (Characters[slot] is CharacterObject character && character.Properties.GetKey() == key)
            {
                return slot;
            }
        }
        return -1;
    }

    public int FindCharacterIndex(CharacterProperties properties) => FindCharacterIndex(properties.GetKey());

    public int FindFreeCharacterIndex()
    {
        for (int slot = 0; slot < MaxCharacters; slot++)
        {
            if (Characters[slot] == null)
            {
                return slot;
            }
        }
        return -1;
    }

    public BaseId Base;

    public new RoomId Room;

    [AllowNull]
    public RoomData RoomData { get => field ?? throw new InvalidOperationException("The room has no data."); set; }

    public EngineInstance? Instance;

    public Liberty.Engine.Scene.Animation.ScriptSet? ScriptSet;

    public readonly ModelAnimations Animations = new();

    public readonly ScriptInstance?[] Scripts = new ScriptInstance?[MaxScripts];

    public readonly SceneLight?[] Lights = new SceneLight?[MaxLights];

    public int LightCount;

    public readonly SceneLight?[] ActiveLights = new SceneLight?[MaxLights];

    public int ActiveLightCount;

    public Vector AmbientColor;

    public int SingleLight;

    public bool UseSingleLight;

    public BaseCamera? Camera;

    public readonly CharacterPlacements CharacterSlots = new();

    public bool BehaviorStarted;

    public bool ScriptsStarted;

    public bool SequenceEnded;

    public bool CharacterSelected;

    public readonly CharacterObject?[] Characters = new CharacterObject?[MaxCharacters];

    public readonly List<PropObject> Props = [];

    public readonly List<LightBulb> Bulbs = [];

    public readonly RoomShips Ships = new();

    public readonly RoomScriptList AmbientScripts = new();

    public readonly RoomScriptList TrafficScripts = new();

    public readonly RoomScriptList OneShotScripts = new();

    public readonly List<RoomButton> Buttons = [];

    public bool CameraMoving;

    public float MoveDuration;

    public bool SkippableMove;

    public float MoveTime;

    public RoomCameraState CameraTarget = new();

    public RoomCameraState CameraStart = new();

    public Action<bool>? MoveCallback;

    public int CameraTrack;

    internal static void AddAmbientScript(RoomObject room, AmbientScriptType type, string? name, bool loop)
    {
        RoomScriptList list;
        switch (type)
        {
            case AmbientScriptType.Ambient:
                list = room.AmbientScripts;
                break;
            case AmbientScriptType.Traffic:
                list = room.TrafficScripts;
                break;
            case AmbientScriptType.OneShot:
                list = room.OneShotScripts;
                break;
            default:
                return;
        }
        if (list.Count == list.Names.Length)
        {
            Log.Warning($"too many ambient scripts, {name} ignored");
            return;
        }
        list.Names[list.Count] = name;
        list.Loop[list.Count] = loop;
        list.Count++;
    }

    internal static void StartAmbientScripts(RoomObject room, RoomScriptList list, bool referable, SequenceScriptType type, bool looping)
    {
        for (int scriptIndex = 0; scriptIndex < list.Count; scriptIndex++)
        {
            ScriptSequence sequence = ScriptSequenceController.Instance.Create(room, referable);
            sequence.AddScript(list.Names[scriptIndex], type);
            sequence.BindingMethod = ScriptBinding.None;
            sequence.Looping = looping;
            sequence.UsesLetterbox = false;
            sequence.PlaceEntities = true;
            sequence.RestoreCamera = false;
            sequence.CameraPriority = 0;
            sequence.SequenceVolume = list.Loop[scriptIndex];
            sequence.Start();
        }
    }

    internal static void FreeAmbientScripts(RoomScriptList list)
    {
        for (int scriptIndex = 0; scriptIndex < list.Count; scriptIndex++)
        {
            list.Names[scriptIndex] = null;
        }
    }

    internal static void SetDefaultStates()
    {
        OpenGl.DepthFunction(CompareFunction.Less);
        OpenGl.Enable(GlCapability.DepthTest);
        OpenGl.DepthMask(true);
        OpenGl.Enable(GlCapability.CullFace);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);
    }

    internal static bool AreBulbsDrawn() => ClientConfig.IsOptionOn(ConfigOption.Effects) && ClientConfig.GetOption(ConfigOption.FlashLights) > 0;

    public RoomObject() : base(null)
    {
        for (int scriptIndex = 0; scriptIndex < Scripts.Length; scriptIndex++)
        {
            Scripts[scriptIndex] = null;
        }
        LightCount = 0;
        for (int lightIndex = 0; lightIndex < Lights.Length; lightIndex++)
        {
            Lights[lightIndex] = null;
        }
        ActiveLightCount = 0;
        for (int lightIndex = 0; lightIndex < ActiveLights.Length; lightIndex++)
        {
            ActiveLights[lightIndex] = null;
        }
        AmbientColor = new Vector(0.0f, 0.0f, 0.0f);
        ThornScene.ResetFog();
        SingleLight = 0;
        UseSingleLight = false;
        Camera = null;
        BehaviorStarted = false;
        ScriptsStarted = false;
        SequenceEnded = false;
        CharacterSelected = false;
        for (int characterIndex = 0; characterIndex < Characters.Length; characterIndex++)
        {
            Characters[characterIndex] = null;
        }
        ClearButtons();
        foreach (RoomScriptList list in new RoomScriptList[] { AmbientScripts, TrafficScripts, OneShotScripts })
        {
            for (int scriptIndex = 0; scriptIndex < RoomScriptList.Capacity; scriptIndex++)
            {
                list.Names[scriptIndex] = null;
                list.Loop[scriptIndex] = true;
            }
            list.Count = 0;
        }
        CameraMoving = false;
        CameraTrack = 0;
        SkippableMove = false;
    }

    public override void Delete()
    {
        ScriptSequenceController.Instance.Clear();

        FreeAmbientScripts(AmbientScripts);
        FreeAmbientScripts(TrafficScripts);
        FreeAmbientScripts(OneShotScripts);

        DeleteButtons();

        Bulbs.Clear();

        foreach (PropObject prop in Props)
        {
            if (prop.RoomSet)
            {
                Animations.Scripts = null;
                ScriptSet = null;
            }
            prop.Delete();
        }
        Props.Clear();

        for (int characterIndex = 0; characterIndex < MaxCharacters; characterIndex++)
        {
            DeleteCharacter(characterIndex);
        }

        RoomCamera.Destroy(Camera);
        Camera = null;

        for (int lightIndex = 0; lightIndex < LightCount; lightIndex++)
        {
            SceneLight.Destroy(ref Lights[lightIndex]);
        }
        LightCount = 0;
        ActiveLightCount = 0;

        for (int scriptIndex = 0; scriptIndex < RoomData.AnimationScriptCount; scriptIndex++)
        {
            Animations.ReleaseScript(ref Scripts[scriptIndex]);
        }
        Animations.Release();
        Instance = null;
        ScriptSet = null;
        RoomData.Unfixup();

        ScreenFade.SetAlpha(1.0f);

        for (int slot = 0; slot < Ships.Ships.Count; slot++)
        {
            Ships.Ships[slot].Delete();
        }
        Animations.Delete();
        Event.IHandler.Destruct(this);
        base.Delete();
    }

    public void Init(BaseId baseId, RoomId roomId)
    {
        Base = baseId;
        Room = roomId;
        RoomData = LocationController.Instance.GetRoomData(Room);
        Instance = null;
        ScriptSet = null;
        CreateProps();
        RoomData.Fixup(Instance);
        if (ScriptSet != null)
        {
            Animations.SetScripts(ScriptSet);
        }
        CreateScripts();

        LightCount = RoomData.Lights.Count();
        if (LightCount > Lights.Length)
        {
            Log.Warning($"too many room lights, {LightCount - Lights.Length} ignored");
            LightCount = Lights.Length;
        }
        for (int lightIndex = 0; lightIndex < LightCount; lightIndex++)
        {
            RoomLightInfo light = RoomData.Lights[lightIndex];
            Lights[lightIndex] = SceneLight.Create(light.Csys, light.D3dLight,
                light.Direction, light.LightGroup);
        }

        RoomCameraInfo roomCamera = RoomData.GetCameraInfo();
        Camera = RoomCamera.CreateDefault();
        RoomCamera.SetTransform(Camera, roomCamera.Csys.GetTransform());
        RoomCamera.SetFov(Camera, roomCamera.Fov);
        RoomCamera.SetZNear(Camera, roomCamera.NearPlane);
        RoomCamera.SetZFar(Camera, roomCamera.FarPlane);

        CharacterSlots.Init(RoomData.Placements);
        CreateLightBulbs();
        Ships.Init(this, LocationController.Instance.RequireMarket(Base));
        CreateButtons();

        ScreenFade.Fade(0.0f, (float)(1.0 / ScreenFade.Duration));
        Letterbox.Set(0.0f, 3.0f);
        Mouse.IsEnabled = true;
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        Mouse.SetCursor("arrow", false);
        BaseSupport.FreezeTime();
        HotspotMouse.ResetHotspot();
        HotspotMouse.Resume();
    }

    public void CreateScripts()
    {
        for (int scriptIndex = 0; scriptIndex < RoomData.AnimationScriptCount; scriptIndex++)
        {
            int index = Animations.Find(RoomData.AnimationScripts[scriptIndex]);
            if (index == -1)
            {
                Log.Error($"animation name {RoomData.AnimationScripts[scriptIndex]} is not present in room mesh");
                continue;
            }

            Scripts[scriptIndex] = Animations.CreateScriptInstance(Instance, index);
            AnimationOptions options = new() { Loop = RoomData.AnimationLoops[scriptIndex] };
            Scripts[scriptIndex]?.Start(options, -2.0f, 1.0f, 0, 1.0f, 1.0f, null);
        }
    }

    public void UpdateCamera(float deltaTime)
    {
        if (!CameraMoving)
        {
            return;
        }

        MoveTime += deltaTime;
        if ((ScriptSequence.TransitionScriptsSkipped() && SkippableMove) || MoveTime > MoveDuration)
        {
            CameraMoving = false;
            NeuroNet.InterfaceMoving = false;
            RoomCameraState.Apply(RequiredCamera, CameraTarget);
            if (MoveCallback != null)
            {
                MoveCallback(false);
            }
            return;
        }

        float progress = 1.0f - (MathF.Cos(MoveTime / MoveDuration * MathConstants.Pi) + 1.0f) * 0.5f;
        RoomCameraState state = new();
        state.Position = (CameraTarget.Position - CameraStart.Position) * progress + CameraStart.Position;
        state.Orientation = Quaternion.Slerp(CameraStart.Orientation, CameraTarget.Orientation, progress);
        state.Fov = (CameraTarget.Fov - CameraStart.Fov) * progress + CameraStart.Fov;
        state.NearClip = (CameraTarget.NearClip - CameraStart.NearClip) * progress + CameraStart.NearClip;
        state.FarClip = (CameraTarget.FarClip - CameraStart.FarClip) * progress + CameraStart.FarClip;
        RoomCameraState.Apply(RequiredCamera, state);
    }

    public CharacterObject? FindCharacter(uint key)
    {
        int index = FindCharacterIndex(key);
        return index != -1 ? Characters[index] : null;
    }

    public CharacterObject? FindPlayerCharacter()
    {
        foreach (CharacterObject? character in Characters)
        {
            if (character != null && character.Place != null && character.Place.Occupancy == Occupancy.Player)
            {
                return character;
            }
        }
        return null;
    }

    public CharacterObject? FindCharacterByType(CharacterVendor type)
    {
        foreach (CharacterObject? character in Characters)
        {
            if (character != null && character.Vendor == type)
            {
                return character;
            }
        }
        return null;
    }

    public CharacterObject? FindCharacterAt(string? name)
    {
        foreach (CharacterObject? character in Characters)
        {
            if (character == null || character.Place == null)
            {
                continue;
            }

            SetpointProperties setpoint = new();
            setpoint.ExtractFromName(character.Place.RequiredName);
            if (string.Equals(setpoint.Role, name, StringComparison.OrdinalIgnoreCase))
            {
                return character;
            }
        }
        return null;
    }

    public void DeleteCharacter(int index)
    {
        if (Characters[index] is not CharacterObject character)
        {
            return;
        }

        if (character.PlaceIndex != -1)
        {
            CharacterSlots.Release(character.PlaceIndex);
        }
        character.Delete();
        Characters[index] = null;
    }

    public void UpdateCharacter(CharacterProperties properties)
    {
        if (properties.Room != Room || !CharacterObject.HasCostume(properties.Costume))
        {
            return;
        }

        int index = FindCharacterIndex(properties);
        if (index == -1)
        {
            int free = FindFreeCharacterIndex();
            if (free != -1)
            {
                Characters[free] = CharacterSlots.Create(properties, this);
            }
        }
        else
        {
            CharacterObject character = Require(Characters[index]);
            character.Properties.CopyFrom(properties);
            character.UpdateHotspot();
            character.PlayScript(properties.Script, false);
        }
    }

    public bool FindBehavior(ref uint character, ref uint behavior)
    {
        character = 0;
        behavior = unchecked((uint)-1);
        bool found = false;
        LocationRoomState state = LocationController.Instance.RequireRoomState(Room);
        MirrorDatabase<CharacterProperties> properties = state.Characters;
        MirrorDatabase<ScriptBehavior> behaviors = state.Behaviors;
        int count = properties.Count();
        for (int characterIndex = 0; characterIndex < count; characterIndex++)
        {
            CharacterProperties characterProperties = properties.RequireRecordAt(characterIndex);
            if (characterProperties.Behavior == -1)
            {
                continue;
            }

            ScriptBehavior? script = behaviors.Find((uint)characterProperties.Behavior);
            if (script != null && script.Autoplay)
            {
                character = characterProperties.GetKey();
                behavior = script.GetKey();
                found = true;
            }
        }
        return found;
    }

    public void CreateProps()
    {
        Props.Clear();
        for (int propIndex = 0; propIndex < RoomData.Props.Count(); propIndex++)
        {
            RoomPropInfo roomProp = RoomData.Props[propIndex];
            if (!RtcSlider.IsEnabled(roomProp.Priority))
            {
                continue;
            }
            if (Props.Count == MaxProps)
            {
                Log.Warning($"too many room props, {roomProp.Name} ignored");
                continue;
            }

            PropDescription description = new();
            description.Archetype = roomProp.TemplateName;
            description.Name = roomProp.Name;
            description.Category = roomProp.Category;
            description.Csys.CopyFrom(roomProp.Csys);
            description.Loadout = roomProp.Loadout;
            PropObject prop = new PropObject(this, description);
            prop.AmbientLit = roomProp.LitAmbient;
            prop.Lit = roomProp.LitDynamic;
            prop.Fog = roomProp.Fog;
            prop.RoomSet = roomProp.Hardpoint;
            prop.LightGroup = roomProp.LightGroup;
            prop.SortGroup = roomProp.SortGroup;
            prop.RenderType = roomProp.RenderType;
            prop.RunningLights = roomProp.RunningLights;
            Props.Add(prop);

            if (roomProp.Hardpoint)
            {
                Instance = prop.GetInstance();
                ScriptSet = prop.GetScriptSet();
            }
        }
    }

    public PropObject? FindProp(string? name)
    {
        foreach (PropObject prop in Props)
        {
            if ((prop.Name ?? "") == (name ?? ""))
            {
                return prop;
            }
        }
        return null;
    }

    public void AddProp(PropObject prop) => Props.Add(prop);

    public void CreateLightBulbs()
    {
        for (int setIndex = 0; setIndex < RoomData.FlashlightSets.Count(); setIndex++)
        {
            FlashLightSetInfo set = RoomData.FlashlightSets[setIndex];
            if (set.LightCount <= 0)
            {
                continue;
            }

            float period = (set.LightCount - 1) * set.Gap + set.EndPause;
            float step = 0.0f;
            if (period > 0.0f)
            {
                step = set.Gap / period;
            }
            for (int lightIndex = 0; lightIndex < set.LightCount; lightIndex++)
            {
                if (Bulbs.Count == MaxBulbs)
                {
                    Log.Warning("too many flash lights");
                    return;
                }
                LightBulb bulb = new LightBulb(set.Color, new Vector(0.0f, 0.0f, 0.0f), period, -(lightIndex * step), set.Blink, set.Scale * 0.25f,
                    set.Scale);
                bulb.SetFrame(set.LightCsys[lightIndex]);
                Bulbs.Add(bulb);
            }
        }
    }

    public void StartScripts()
    {
        for (int scriptIndex = 0; scriptIndex < RoomData.AmbientScripts.Count(); scriptIndex++)
        {
            AmbientScriptInfo ambientScript = RoomData.AmbientScripts[scriptIndex];
            if (RtcSlider.IsEnabled(ambientScript.Priority))
            {
                AddAmbientScript(this, ambientScript.Type, ambientScript.Name, true);
            }
        }

        MirrorDatabase<AmbientScriptProperties> list = LocationController.Instance.RequireRoomState(Room).Ambients;
        int count = list.Count();
        for (int scriptIndex = 0; scriptIndex < count; scriptIndex++)
        {
            AmbientScriptProperties script = list.RequireRecordAt(scriptIndex);
            AddAmbientScript(this, script.Type, script.Name, script.Loop);
        }

        StartAmbientScripts(this, AmbientScripts, true, SequenceScriptType.Next, true);
        StartAmbientScripts(this, TrafficScripts, false, SequenceScriptType.Stay, false);
        StartAmbientScripts(this, OneShotScripts, false, SequenceScriptType.Next, false);

        uint character = 0;
        uint behavior = 0;
        if (!FindBehavior(ref character, ref behavior))
        {
            if (Ships.PlayLandingScript())
            {
                ScriptsStarted = true;
            }

            if (ShipObject.GetPlayer() != null)
            {
                string? script = RoomData.GoodscartScript;
                if (script != null && RtcSlider.IsEnabled(RoomData.GoodscartPriority))
                {
                    ScriptSequence sequence = ScriptSequenceController.Instance.Create(this, false);
                    sequence.AddScript(script);
                    sequence.RoomProps = true;
                    sequence.BindingMethod = ScriptBinding.None;
                    sequence.UsesLetterbox = true;
                    sequence.PlaceEntities = true;
                    sequence.RestoreCamera = true;
                    sequence.CameraPriority = 0;
                    sequence.Transition = true;
                    sequence.Start();
                    ScriptsStarted = true;
                }
            }

            foreach (CharacterObject? entry in Characters)
            {
                if (entry == null || entry.PlaceIndex == -1)
                {
                    continue;
                }

                string? script = CharacterSlots.Placements[entry.PlaceIndex].Place.StartScript;
                if (script == null || script.Length == 0)
                {
                    continue;
                }

                ScriptSequence sequence = ScriptSequenceController.Instance.Create(this, false);
                sequence.AddScript(script);
                sequence.Bindings.Add(entry, null);
                sequence.BindingMethod = ScriptBinding.FirstCharacter;
                sequence.UsesLetterbox = true;
                sequence.PlaceEntities = true;
                sequence.RestorePlayer = false;
                sequence.RestoreCamera = true;
                sequence.CameraPriority = 0;
                sequence.FadeAmbience = false;
                sequence.FadeMusic = false;
                sequence.Transition = true;
                sequence.Start();
                ScriptsStarted = true;
            }
        }
        RoomShips.SetLanding(false);
    }

    public bool HasLandingScript() => Ships.HasLandingScript();

    public override void Update(double deltaTime)
    {
        float delta = (float)deltaTime;
        UpdateCamera(delta);

        if (SequenceEnded)
        {
            if (!BehaviorStarted)
            {
                uint key = 0;
                uint behavior = unchecked((uint)-1);
                if (FindBehavior(ref key, ref behavior))
                {
                    if (FindCharacter(key) is { } character)
                    {
                        CharacterObject.StartBehavior(character, this, character.Place, behavior, null);
                        ClientMain.Server.SelectGameflowObject(key, Player.ClientId);
                        CharacterSelected = true;
                    }
                }
                BehaviorStarted = true;
            }
            SequenceEnded = false;
        }

        if (AreBulbsDrawn())
        {
            foreach (LightBulb bulb in Bulbs)
            {
                bulb.Update(delta);
            }
        }
        UpdateButtons(delta);
    }

    public void Enter()
    {
        StartScripts();

        if (!ScriptsStarted && !BehaviorStarted)
        {
            uint key = 0;
            uint behavior = unchecked((uint)-1);
            if (FindBehavior(ref key, ref behavior))
            {
                if (FindCharacter(key) is { } character)
                {
                    CharacterObject.StartBehavior(character, this, character.Place, behavior, null);
                    ClientMain.Server.SelectGameflowObject(key, Player.ClientId);
                    CharacterSelected = true;
                }
            }
            BehaviorStarted = true;
        }
    }

    public void OnSequenceEnded() => SequenceEnded = true;

    public virtual bool Handle(UserCommand @event)
    {
        if (@event != UserCommand.Cancel || !CameraMoving)
        {
            return false;
        }

        CameraMoving = false;
        NeuroNet.InterfaceMoving = false;
        RoomCameraState.Apply(RequiredCamera, CameraTarget);
        if (MoveCallback != null)
        {
            MoveCallback(false);
        }
        return true;
    }

    public void LightObject(SupportObject @object)
    {
        RenderHost.Pipeline.States.FogEnable = ThornScene.IsFogOn() && @object.Fog;

        if (@object.IsAmbientLit())
        {
            if (@object.GetAmbientColor() is LightRgb color)
            {
                SceneLight.SetAmbient(color.R * (1.0f / 255), color.G * (1.0f / 255), color.B * (1.0f / 255));
            }
            else
            {
                SceneLight.SetAmbient(AmbientColor.X, AmbientColor.Y, AmbientColor.Z);
            }
        }
        else
        {
            SceneLight.SetAmbient(0.0f, 0.0f, 0.0f);
        }

        if (@object.Lit)
        {
            SceneLight.LightInstance(ActiveLights, ActiveLightCount, @object.GetInstance(), @object.LightGroup, Camera);
        }
        else
        {
            SceneLight.LightsOff();
        }
    }

    public void DrawObject(SupportObject @object)
    {
        if (@object.GetInstance() is not { } objectInstance)
        {
            return;
        }

        LightObject(@object);

        AppearanceRenderer appearance = RenderHost.Appearance;
        switch (@object.RenderType)
        {
            case ThornRenderType.Model:
                {
                    MaterialBase? material = null;
                    if (@object.Envmap && PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.UseEnvironmentMaps) > 0.0f &&
                        (material = appearance.GetMaterial(AppearanceMaterial.EnvironmentMap)) != null)
                    {
                        appearance.SetValue(@object.GetInstance(), new AppearanceValue(0, "envmapbasic"));
                    }
                    RenderHost.Renderer.RenderInstance(RequiredCamera, objectInstance, 1.0f, new RenderOptions { Lod = LodMode.Relative }, null, material);
                }
                break;
            case ThornRenderType.StarSphere:
                appearance.RenderStarsphere(RequiredCamera, objectInstance);
                break;
            case ThornRenderType.Backdrop:
                appearance.RenderBackdrop(RequiredCamera, objectInstance);
                break;
            default:
                Log.Warning($"Invalid render type {(uint)@object.RenderType}");
                break;
        }
    }

    public void DrawShadow(EngineInstance? shadowInstance, float floorHeight, bool character)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Shadows) || !RtcSlider.IsEnabled("shadow_glare") || !RoomData.HasShadowSource)
        {
            return;
        }

        AppearanceRenderer appearance = RenderHost.Appearance;
        AppearanceInstance item = new(shadowInstance, floorHeight);
        if (character)
        {
            appearance.RenderCharacterShadows(RequiredCamera, new ReadOnlySpan<AppearanceInstance>(in item));
        }
        else
        {
            appearance.RenderObjectShadows(RequiredCamera, new ReadOnlySpan<AppearanceInstance>(in item));
        }
    }

    public void SetupLights()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Lighting))
        {
            return;
        }

        if (UseSingleLight)
        {
            AmbientColor = new Vector(0.0f, 0.0f, 0.0f);
            ActiveLights[0] = Lights[SingleLight];
            ActiveLightCount = 1;
            return;
        }

        AmbientColor = RoomData.AmbientColor;
        ActiveLightCount = 0;
        for (int lightIndex = 0; lightIndex < LightCount; lightIndex++)
        {
            if (Lights[lightIndex] is { Light: not null } roomLight && ActiveLightCount < MaxLights)
            {
                ActiveLights[ActiveLightCount++] = roomLight;
            }
        }
        int count = ThornLight.MaxSceneLights;
        for (int lightIndex = 0; lightIndex < count; lightIndex++)
        {
            SceneLight? light = ThornLight.GetSceneLight(lightIndex);
            if (light != null && light.Light != null && ActiveLightCount < MaxLights)
            {
                ActiveLights[ActiveLightCount++] = light;
            }
        }
    }

    public void DrawRoom()
    {
        BatcherEventHandler.Enable();
        OpenGl.SetViewportToCamera(Camera);
        OpenGl.SetCamera(Camera);
        SetDefaultStates();
        SetupLights();
        ThornScene.ApplyFog();

        LinkedList<SupportObject> all = SupportObject.All();
        SortedSet<sbyte> groups = [];
        foreach (SupportObject @object in all)
        {
            if (@object.OwnerRoom == this)
            {
                groups.Add(@object.SortGroup);
            }
        }

        void ForEachObject(Action<SupportObject> draw)
        {
            foreach (sbyte group in groups)
            {
                foreach (SupportObject @object in all)
                {
                    if (@object.OwnerRoom == this && @object.SortGroup == group)
                    {
                        draw(@object);
                    }
                }
            }
        }

        ForEachObject(@object =>
        {
            BatcherEventHandler.SetObject(this, @object);
            @object.Draw(RequiredCamera);
            BatcherEventHandler.ClearObject();
        });
        BatcherEventHandler.Disable();

        ForEachObject(@object =>
        {
            @object.DrawLights(RequiredCamera);
        });

        if (AreBulbsDrawn())
        {
            LightBulb.DrawAll(CollectionsMarshal.AsSpan(Bulbs), RequiredCamera);
        }

        SetDefaultStates();
        SceneLight.SetAmbient(1.0f, 1.0f, 1.0f);
        SceneLight.LightsOff();

        ScopedState<bool> dither = new(ref RenderHost.Pipeline.States.DitherEnable, false);
        AlchemyRenderer alchemy = RenderHost.Alchemy;
        if (alchemy.Begin())
        {
            ForEachObject(@object =>
            {
                @object.DrawEffects(RequiredCamera);
            });
            ScriptSequenceController.Instance.Draw(this, RequiredCamera);
            alchemy.End();
        }
        dither.Dispose();
    }

    public bool MoveCamera(string? name, Action<bool>? function)
    {
        if (CameraMoving)
        {
            return false;
        }

        if (FindCamera(name) is not { } roomCamera)
        {
            return false;
        }

        CameraMoving = true;
        NeuroNet.InterfaceMoving = true;
        MoveTime = 0.0f;
        MoveDuration = 2.0f;
        CameraTarget = RoomCameraState.From(roomCamera);
        CameraStart = RoomCameraState.From(RequiredCamera);
        MoveCallback = function;

        if (RoomCameraState.AreSame(CameraStart, CameraTarget))
        {
            CameraMoving = false;
            NeuroNet.InterfaceMoving = false;
        }
        return CameraMoving;
    }

    public bool IsCameraAt(string? name)
    {
        if (FindCamera(name) is not { } roomCamera)
        {
            return false;
        }
        RoomCameraState wanted = RoomCameraState.From(roomCamera);
        RoomCameraState current = RoomCameraState.From(RequiredCamera);
        return RoomCameraState.AreSame(current, wanted);
    }

    public bool NextCameraTrack(bool forward, Action<bool>? function, bool skip)
    {
        string name;
        if (CameraTrack == 0)
        {
            CameraTrack = 1;
        }
        else if (forward)
        {
            CameraTrack++;
            name = $"Camera_Track_{CameraTrack}";
            if (skip && IsCameraAt(name))
            {
                return NextCameraTrack(forward, function, false);
            }
            if (MoveCamera(name, function))
            {
                return true;
            }
            CameraTrack = 1;
        }
        else
        {
            CameraTrack--;
            if (CameraTrack == 0)
            {
                do
                {
                    CameraTrack++;
                    name = $"Camera_Track_{CameraTrack}";
                }
                while (FindCamera(name) != null);
                CameraTrack--;
            }
        }

        name = $"Camera_Track_{CameraTrack}";
        if (skip && IsCameraAt(name))
        {
            return NextCameraTrack(forward, function, false);
        }
        return MoveCamera(name, function);
    }

    public void SetCamera(string? name)
    {
        CameraMoving = false;
        NeuroNet.InterfaceMoving = false;
        if (FindCamera(name) is not { } roomCamera)
        {
            return;
        }

        CameraTarget = RoomCameraState.From(roomCamera);
        CameraStart = RoomCameraState.From(RequiredCamera);
        RoomCameraState.Apply(RequiredCamera, CameraTarget);
    }

    public void StopCamera()
    {
        CameraMoving = false;
        NeuroNet.InterfaceMoving = false;
    }

    public void ClearButtons() => Buttons.Clear();

    public void CreateButtons()
    {
        Buttons.Clear();
        for (int hotspotIndex = 0; hotspotIndex < RoomData.Hotspots.Count(); hotspotIndex++)
        {
            if (Buttons.Count == MaxButtons)
            {
                Log.Warning("too many room hotspots");
                break;
            }

            RoomButtonInfo hotspot = RoomData.Hotspots[hotspotIndex];
            HotspotBehavior behavior = hotspot.Behavior;
            RoomButton button;
            switch (behavior)
            {
                case HotspotBehavior.ExitDoor:
                    button = new ExitDoorButton();
                    break;
                case HotspotBehavior.NewsVendor:
                    button = new NewsVendorButton();
                    break;
                case HotspotBehavior.MissionVendor:
                    button = new MissionVendorButton();
                    break;
                case HotspotBehavior.Launch:
                    button = new LaunchButton();
                    break;
                case HotspotBehavior.StartDealer:
                case HotspotBehavior.FrontDesk:
                    button = new RoomButton();
                    break;
                default:
                    if (behavior is < HotspotBehavior.StartShipDealer or > HotspotBehavior.Repair)
                    {
                        Log.Warning($"Unknown button behavior type [{(int)behavior}]");
                    }
                    continue;
            }

            RoomId location = RoomId.None;
            if (hotspot.RoomSwitch != null)
            {
                location = LocationController.Instance.LocationId(Base, hotspot.RoomSwitch);
            }
            button.Set(location, behavior);
            Buttons.Add(button);
        }
    }

    public void DeleteButtons()
    {
        foreach (RoomButton button in Buttons)
        {
            button.Delete();
        }
        Buttons.Clear();
    }

    public void UpdateButtons(float deltaTime)
    {
        foreach (RoomButton button in Buttons)
        {
            button.Update(deltaTime);
        }
    }

    public void ActivateButtons(RoomId location)
    {
        foreach (RoomButton button in Buttons)
        {
            if (button.Location == location)
            {
                button.Activate();
            }
        }
    }

    public void ActivateButtons(HotspotBehavior behavior)
    {
        foreach (RoomButton button in Buttons)
        {
            if (button.Behavior == behavior)
            {
                button.Activate();
            }
        }
    }

    public const int MaxScripts = 32;

    public const int MaxLights = 128;

    public const int MaxCharacters = 64;

    public const int MaxProps = 128;

    public const int MaxBulbs = 512;

    public const int MaxButtons = 128;
}
