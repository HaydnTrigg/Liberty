using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Bases;

public class RoomObject : SupportObject, Event.IHandler
{
    public BaseCamera? GetCamera()
    {
        return Camera;
    }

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

    public int FindCharacterIndex(CharacterProperties properties)
    {
        return FindCharacterIndex(properties.GetKey());
    }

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

    public int Instance;

    public Liberty.Engine.Scene.Animation.ScriptSet? ScriptSet;

    public ModelAnimations Animations = new();

    public int[] Scripts = new int[MaxScripts];

    public SceneLight?[] Lights = new SceneLight?[MaxLights];

    public int LightCount;

    public SceneLight?[] ActiveLights = new SceneLight?[MaxLights];

    public int ActiveLightCount;

    public Vector AmbientColor;

    public int SingleLight;

    public bool UseSingleLight;

    public BaseCamera? Camera;

    public CharacterPlacements CharacterSlots = new();

    public bool BehaviorStarted;

    public bool ScriptsStarted;

    public bool SequenceEnded;

    public bool CharacterSelected;

    public CharacterObject?[] Characters = new CharacterObject?[MaxCharacters];

    public List<PropObject> Props = [];

    public List<LightBulb> Bulbs = [];

    public RoomShips Ships = new();

    public RoomScriptList AmbientScripts = new();

    public RoomScriptList TrafficScripts = new();

    public RoomScriptList OneShotScripts = new();

    public List<RoomButton> Buttons = [];

    public bool CameraMoving;

    public float MoveDuration;

    public bool SkippableMove;

    public float MoveTime;

    public RoomCameraState CameraTarget = new();

    public RoomCameraState CameraStart = new();

    public RoomCameraCallback? MoveCallback;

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
            GameLog.Warning($"too many ambient scripts, {name} ignored");
            return;
        }
        HeapStrings.Copy(ref list.Names[list.Count], name);
        list.Loop[list.Count] = loop;
        list.Count++;
    }

    internal static void StartAmbientScripts(RoomObject room, RoomScriptList list, bool referable, SequenceScriptType type, bool looping)
    {
        for (int scriptIndex = 0; scriptIndex < list.Count; scriptIndex++)
        {
            ScriptSequence sequence = ScriptSequenceController.Instance.Create(room, referable);
            sequence.AddScript(list.Names[scriptIndex], type);
            sequence.SetBindingMethod(ScriptBinding.None);
            sequence.SetLooping(looping);
            sequence.UseLetterbox(false);
            sequence.SetPlaceEntities(true);
            sequence.SetRestoreCamera(false);
            sequence.SetCameraPriority(0);
            sequence.SetSequenceVolume(list.Loop[scriptIndex]);
            sequence.Start();
        }
    }

    internal static void FreeAmbientScripts(RoomScriptList list)
    {
        for (int scriptIndex = 0; scriptIndex < list.Count; scriptIndex++)
        {
            HeapStrings.Free(ref list.Names[scriptIndex]);
        }
    }

    internal static void SetDefaultStates()
    {
        OpenGl.DepthFunction(global::Liberty.Graphics.CompareFunction.Less);
        OpenGl.Enable(GlCapability.DepthTest);
        OpenGl.DepthMask(true);
        OpenGl.Enable(GlCapability.CullFace);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
    }

    internal static bool AreBulbsDrawn()
    {
        return ClientConfig.IsOptionOn(ConfigOption.Effects) && ClientConfig.GetOption(ConfigOption.FlashLights) > 0;
    }

    public RoomObject() : base(null)
    {
        Base = BaseId.None;
        Room = RoomId.None;
        for (int scriptIndex = 0; scriptIndex < Scripts.Length; scriptIndex++)
        {
            Scripts[scriptIndex] = -1;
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

    protected override void Destruct()
    {
        ScriptSequenceController.Instance.Clear();

        FreeAmbientScripts(AmbientScripts);
        FreeAmbientScripts(TrafficScripts);
        FreeAmbientScripts(OneShotScripts);

        DeleteButtons();

        Bulbs.Clear();

        foreach (PropObject prop in Props)
        {
            if (prop.IsRoomSet())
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
        Instance = -1;
        ScriptSet = null;
        RoomData.Unfixup();

        ScreenFade.SetAlpha(1.0f);

        for (int slot = 0; slot < Ships.Ships.Count; slot++)
        {
            Ships.Ships[slot].Delete();
        }
        Animations.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public void Init(BaseId baseId, RoomId roomId)
    {
        Base = baseId;
        Room = roomId;
        RoomData = LocationController.Instance.GetRoomData(Room);
        Instance = -1;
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
            GameLog.Warning($"too many room lights, {LightCount - Lights.Length} ignored");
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
        Mouse.SetEnabled(true);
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
                GameLog.Error($"animation name {RoomData.AnimationScripts[scriptIndex]} is not present in room mesh");
                continue;
            }

            Scripts[scriptIndex] = Animations.CreateScriptInstance(Instance, index);
            global::Liberty.Engine.Scene.Animation.AnimationOptions options = new() { Loop = RoomData.AnimationLoops[scriptIndex] };
            EngineHost.Animation.ScriptStart(Scripts[scriptIndex], options, -2.0f, 1.0f, 0, 1.0f, 1.0f, null);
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

        float progress = 1.0f - (global::System.MathF.Cos(MoveTime / MoveDuration * MathConstants.Pi) + 1.0f) * 0.5f;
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
                GameLog.Warning($"too many room props, {roomProp.Name} ignored");
                continue;
            }

            PropDescription description = new();
            description.Archetype = roomProp.TemplateName;
            description.Name = roomProp.Name;
            description.Category = roomProp.Category;
            description.Csys.CopyFrom(roomProp.Csys);
            description.Loadout = roomProp.Loadout;
            PropObject prop = new PropObject(this, description);
            prop.SetAmbientLit(roomProp.LitAmbient);
            prop.SetLit(roomProp.LitDynamic);
            prop.SetFog(roomProp.Fog);
            prop.SetRoomSet(roomProp.Hardpoint);
            prop.SetLightGroup(roomProp.LightGroup);
            prop.SetSortGroup(roomProp.SortGroup);
            prop.SetRenderType(roomProp.RenderType);
            prop.SetRunningLights(roomProp.RunningLights);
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

    public void AddProp(PropObject prop)
    {
        Props.Add(prop);
    }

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
                    GameLog.Warning("too many flash lights");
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
                    sequence.SetRoomProps(true);
                    sequence.SetBindingMethod(ScriptBinding.None);
                    sequence.UseLetterbox(true);
                    sequence.SetPlaceEntities(true);
                    sequence.SetRestoreCamera(true);
                    sequence.SetCameraPriority(0);
                    sequence.SetTransition(true);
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
                sequence.SetBindingMethod(ScriptBinding.FirstCharacter);
                sequence.UseLetterbox(true);
                sequence.SetPlaceEntities(true);
                sequence.SetRestorePlayer(false);
                sequence.SetRestoreCamera(true);
                sequence.SetCameraPriority(0);
                sequence.SetFadeAmbience(false);
                sequence.SetFadeMusic(false);
                sequence.SetTransition(true);
                sequence.Start();
                ScriptsStarted = true;
            }
        }
        RoomShips.SetLanding(false);
    }

    public bool HasLandingScript()
    {
        return Ships.HasLandingScript();
    }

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
                    CharacterObject? character = FindCharacter(key);
                    if (character != null)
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
                CharacterObject? character = FindCharacter(key);
                if (character != null)
                {
                    CharacterObject.StartBehavior(character, this, character.Place, behavior, null);
                    ClientMain.Server.SelectGameflowObject(key, Player.ClientId);
                    CharacterSelected = true;
                }
            }
            BehaviorStarted = true;
        }
    }

    public void OnSequenceEnded()
    {
        SequenceEnded = true;
    }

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
        RenderHost.Pipeline.SetFogEnable(ThornScene.IsFogOn() && @object.Fog);

        if (@object.IsAmbientLit())
        {
            if (@object.GetAmbientColor() is global::Liberty.Engine.Thorn.LightRgb color)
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
        int objectInstance = @object.GetInstance();
        if (objectInstance == -1)
        {
            return;
        }

        LightObject(@object);

        global::Liberty.Rendering.Materials.Appearance.AppearanceRenderer appearance = RenderHost.Appearance;
        switch (@object.GetRenderType())
        {
            case ThornRenderType.Model:
                {
                    global::Liberty.Rendering.Materials.IMaterial? material = null;
                    if (@object.Envmap && PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.UseEnvironmentMaps) > 0.0f &&
                        (material = appearance.GetMaterial(global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.EnvironmentMap)) != null)
                    {
                        appearance.SetValue(@object.GetInstance(), new global::Liberty.Rendering.Materials.Appearance.AppearanceValue(0, "envmapbasic"));
                    }
                    RenderHost.Renderer.RenderInstance(RequiredCamera, objectInstance, 1.0f, new global::Liberty.Rendering.Meshes.RenderOptions { Lod = global::Liberty.Rendering.Meshes.LodMode.Relative }, null, material);
                }
                break;
            case ThornRenderType.StarSphere:
                appearance.RenderStarsphere(RequiredCamera, objectInstance);
                break;
            case ThornRenderType.Backdrop:
                appearance.RenderBackdrop(RequiredCamera, objectInstance);
                break;
            default:
                GameLog.Warning($"Invalid render type {(uint)@object.GetRenderType()}");
                break;
        }
    }

    public void DrawShadow(int shadowInstance, float floorHeight, bool character)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Shadows) || !RtcSlider.IsEnabled("shadow_glare") || !RoomData.HasShadowSource)
        {
            return;
        }

        global::Liberty.Rendering.Materials.Appearance.AppearanceRenderer appearance = RenderHost.Appearance;
        global::Liberty.Rendering.Materials.Appearance.AppearanceInstance item = new(shadowInstance, floorHeight);
        if (character)
        {
            appearance.RenderCharacterShadows(RequiredCamera, new global::System.ReadOnlySpan<global::Liberty.Rendering.Materials.Appearance.AppearanceInstance>(in item));
        }
        else
        {
            appearance.RenderObjectShadows(RequiredCamera, new global::System.ReadOnlySpan<global::Liberty.Rendering.Materials.Appearance.AppearanceInstance>(in item));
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
        int count = ThornLight.GetSceneLightCount();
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

        global::System.Collections.Generic.LinkedList<SupportObject> all = SupportObject.All();
        SortedSet<sbyte> groups = [];
        foreach (SupportObject @object in all)
        {
            if (@object.OwnerRoom == this)
            {
                groups.Add(@object.GetSortGroup());
            }
        }

        void ForEachObject(global::System.Action<SupportObject> draw)
        {
            foreach (sbyte group in groups)
            {
                foreach (SupportObject @object in all)
                {
                    if (@object.OwnerRoom == this && @object.GetSortGroup() == group)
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

        global::Liberty.Graphics.ScopedRenderState dither = global::Liberty.Graphics.ScopedRenderState.SetDitherEnable(RenderHost.Pipeline, false);
        global::Liberty.Rendering.Alchemy.AlchemyRenderer alchemy = RenderHost.RequiredAlchemy;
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

    public bool MoveCamera(string? name, RoomCameraCallback? function)
    {
        if (CameraMoving)
        {
            return false;
        }

        RoomCameraInfo? roomCamera = FindCamera(name);
        if (roomCamera == null)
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
        RoomCameraInfo? roomCamera = FindCamera(name);
        if (roomCamera == null)
        {
            return false;
        }
        RoomCameraState wanted = RoomCameraState.From(roomCamera);
        RoomCameraState current = RoomCameraState.From(RequiredCamera);
        return RoomCameraState.AreSame(current, wanted);
    }

    public bool NextCameraTrack(bool forward, RoomCameraCallback? function, bool skip)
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
        RoomCameraInfo? roomCamera = FindCamera(name);
        if (roomCamera == null)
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

    public bool IsCameraMoving()
    {
        return CameraMoving;
    }

    public void ClearButtons()
    {
        Buttons.Clear();
    }

    public void CreateButtons()
    {
        Buttons.Clear();
        for (int hotspotIndex = 0; hotspotIndex < RoomData.Hotspots.Count(); hotspotIndex++)
        {
            if (Buttons.Count == MaxButtons)
            {
                GameLog.Warning("too many room hotspots");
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
                        GameLog.Warning($"Unknown button behavior type [{(int)behavior}]");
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
