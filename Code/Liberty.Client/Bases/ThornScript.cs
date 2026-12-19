using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Engine.Thorn;
using Liberty.Files.Ini;
using Liberty.Rendering.Characters;

namespace Liberty.Client.Bases;

public class ThornScript
{
    private ThornPlayer RequiredEngine => Engine ?? throw new InvalidOperationException("The script has no player.");

    public ThornComponent? Find(ThornEntityType type, string? label)
    {
        for (int entityIndex = 0; entityIndex < ComponentCount; entityIndex++)
        {
            ThornComponent? component = Components[entityIndex];
            if (component != null && component.Matches(type, label))
            {
                return component;
            }
        }
        return null;
    }

    public readonly Csys SceneFrame = new();

    public readonly RoomObject Room;

    public readonly ScriptSequence Sequence;

    [AllowNull]
    public CharacterBindings Bindings { get => field ?? throw new InvalidOperationException("The script has no character bindings."); set; }

    public ThornPlayer? Engine;

    public uint Duration;

    public bool Finished;

    public bool Stopped;

    public ThornComponent?[] Components = [];

    public int ComponentCount;

    public ScriptBinding BindingMethod;

    public bool Looping;

    public bool KeepScript;

    public bool PlaceEntities;

    public int CameraPriority;

    public bool RoomProps;

    public bool FadeOut;

    public bool Faded;

    public bool Done;

    public bool SequenceVolume;

    public bool PlayerBound;

    public readonly Csys PlayerCsys = new();

    public float PlayerFloorHeight;

    public DeformableObject? Deformable;

    public SupportObject? Player;

    public string? Trigger;

    public string? Name;

    public readonly List<ScriptSound> Sounds = [];

    public ThornScript(RoomObject room, ScriptSequence sequence)
    {
        Room = room;
        Sequence = sequence;
        Reset();
    }

    public virtual void Delete()
    {
        for (int entityIndex = 0; entityIndex < ComponentCount; entityIndex++)
        {
            Components[entityIndex]?.Delete();
            Components[entityIndex] = null;
        }
        Components = [];
    }

    public void Reset()
    {
        SceneFrame.SetIdentity();
        Bindings = null;
        Engine = null;
        Duration = 0;
        Finished = false;
        Stopped = false;
        Components = [];
        ComponentCount = 0;
        Done = false;
        PlayerBound = false;
        Player = null;
        PlayerCsys.SetIdentity();
        PlayerFloorHeight = 0;
        Deformable = null;
        BindingMethod = ScriptBinding.None;
        Looping = false;
        KeepScript = false;
        PlaceEntities = true;
        CameraPriority = 0;
        FadeOut = false;
        Faded = false;
        Trigger = null;
        Name = null;
    }

    public void Stop()
    {
        if (Stopped)
        {
            return;
        }

        StopSounds();
        for (int entityIndex = 0; entityIndex < ComponentCount; entityIndex++)
        {
            if (Components[entityIndex] is ThornComponent component)
            {
                component.SetScene(null);
                component.Stop();
                RequiredEngine.Entities[entityIndex].Release();
            }
        }
        Engine = null;
        Sequence.ReleaseObjects();
        Bindings = null;
        Trigger = null;
        Name = null;
        Stopped = true;
    }

    public void PlaceMarker(ThornEntity entity, ThornComponent marker)
    {
        string? label = entity.Label;
        if (!HasPrefix(label, SpecialMarkerPrefix))
        {
            return;
        }

        SetpointProperties properties = new SetpointProperties();
        properties.ExtractFromName(Require(Trigger));
        properties.SetSegment(label.Substring(SpecialMarkerPrefix.Length));
        string setpointName = properties.RequiredCombinedName;
        if (Room.RoomData.FindSetpointGeneric(setpointName, Name) is not { } setpoint)
        {
            Log.Error($"Generic script {Name} applied on trigger {Trigger} uses special marker {label} mapping to {setpointName} which not exist in setpoint layer");
            return;
        }

        Csys frame = SceneFrame.TransformToFrame(setpoint.Csys);
        marker.SetPosition(frame.Position);
        marker.SetOrientation(frame.Orientation);
        if (string.Equals(label, "special/p", StringComparison.OrdinalIgnoreCase))
        {
            SupportObject? player = Room.FindPlayerCharacter();
            player?.SetFloorHeight(frame.Position.Y);
        }
    }

    public ThornComponent? CreateMarker(ThornEntity entity)
    {
        if (!IsReference(entity))
        {
            ThornMarker marker = new ThornMarker(SceneFrame, this, entity);
            marker.SetPosition(entity.Position);
            marker.SetOrientation(entity.Orientation);
            return marker;
        }

        if (ScriptSequenceController.Instance.Find(ThornEntityType.Marker, entity.Label) is { } found)
        {
            return new ThornReference(SceneFrame, this, entity, found);
        }

        ThornMarker roomMarker = new ThornMarker(SceneFrame, this, entity);
        if (Room.RoomData.FindSetpoint(entity.Label, Name) is { } setpoint)
        {
            Csys frame = SceneFrame.TransformToFrame(setpoint.Csys);
            roomMarker.SetPosition(frame.Position);
            roomMarker.SetOrientation(frame.Orientation);
        }
        else
        {
            roomMarker.SetPosition(entity.Position);
            roomMarker.SetOrientation(entity.Orientation);
        }
        return roomMarker;
    }

    public ThornComponent? CreateMonitor(ThornEntity entity)
    {
        if (IsReference(entity))
        {
            return null;
        }

        ThornCamera camera = new ThornCamera(SceneFrame, this, entity);
        camera.Create(Room.Camera, CameraPriority, true);
        return camera;
    }

    public void PlaceCamera(ThornEntity entity, ThornComponent camera, ThornCameraProperties cameraProperties)
    {
        string? label = entity.Label;
        if (!HasPrefix(label, SpecialCameraPrefix))
        {
            return;
        }

        SetpointProperties properties = new SetpointProperties();
        properties.ExtractFromName(Require(Trigger));
        properties.SetSegment(label.Substring(SpecialCameraPrefix.Length));
        string remapped = properties.RequiredCombinedName;
        if (Room.RoomData.FindCameraGeneric(remapped, Name) is not { } roomCamera)
        {
            Log.Error($"Cannot find remapped special camera {remapped} implied by special camera name {label} and character hardpoint name {Trigger}");
            return;
        }

        Csys frame = SceneFrame.TransformToFrame(roomCamera.Csys);
        camera.SetPosition(frame.Position);
        camera.SetOrientation(frame.Orientation);
        camera.SetHorizontalFov(cameraProperties.HorizontalFov);
        camera.SetNearPlaneDistance(cameraProperties.NearPlane);
        camera.SetFarPlaneDistance(cameraProperties.FarPlane);
    }

    public ThornComponent? CreateCamera(ThornEntity entity)
    {
        ThornCamera camera = new ThornCamera(SceneFrame, this, entity);
        camera.Create(Room.Camera, CameraPriority, false);
        return camera;
    }

    public ThornComponent? CreateCameraReference(ThornEntity entity)
    {
        if (ScriptSequenceController.Instance.Find(ThornEntityType.Camera, entity.Label) is { } found)
        {
            return new ThornReference(SceneFrame, this, entity, found);
        }

        if (Room.RoomData.FindCamera(entity.Label, Name) is { } roomCamera)
        {
            ThornCamera placedCamera = new ThornCamera(SceneFrame, this, entity);
            placedCamera.Create(Room.Camera, CameraPriority, false);
            ThornCameraProperties cameraProperties = ((ThornCameraEntity)entity).Properties;
            Csys frame = SceneFrame.TransformToFrame(roomCamera.Csys);
            placedCamera.SetPosition(frame.Position);
            placedCamera.SetOrientation(frame.Orientation);
            placedCamera.SetHorizontalFov(cameraProperties.HorizontalFov);
            placedCamera.SetNearPlaneDistance(cameraProperties.NearPlane);
            placedCamera.SetFarPlaneDistance(cameraProperties.FarPlane);
            return placedCamera;
        }

        return new ThornReference(SceneFrame, this, entity, null);
    }

    public ThornComponent? CreateCompound(ThornEntity entity)
    {
        PetalCategory category = PetalInterfaceDatabase.GetCategory(entity.UserString("category"));
        if (category == PetalCategory.Ship && string.Equals(entity.TemplateName, PlayerShip, StringComparison.OrdinalIgnoreCase) && ShipObject.GetPlayer() == null)
        {
            return null;
        }

        SupportObject? model = null;
        EngineInstance? instance = null;
        ScriptSet? scripts = null;
        Csys origin = new Csys();
        bool owned = false;
        LoadCompound(entity, ref model, ref instance, ref scripts, origin, ref owned);

        ThornCompound compound = new ThornCompound(SceneFrame, origin, this, entity);
        compound.Model = model;
        compound.SetInstance(instance);
        compound.Scripts = scripts;
        compound.Owned = owned;
        if (model != null)
        {
            model.LightGroup = entity.LightGroup;
            model.SortGroup = entity.SortGroup;
            model.RenderType = ThornScripts.GetRenderType(entity);
        }
        return compound;
    }

    public ThornComponent? CreateDeformable(ThornEntity entity)
    {
        if (IsReference(entity))
        {
            return null;
        }

        string? actor = null;
        if (entity.UserString("Actor") is { } value)
        {
            actor = value.ToLowerInvariant();
        }

        if (LoadCharacter(entity, actor) is not { } character)
        {
            return null;
        }

        ThornDeformable actorEntity = new ThornDeformable(SceneFrame, this, entity, character);
        character.LightGroup = entity.LightGroup;
        character.SortGroup = entity.SortGroup;
        character.RenderType = ThornRenderType.Model;
        actorEntity.SpeakerName = entity.Label;
        if (actor != null && string.Equals(actor, "player", StringComparison.OrdinalIgnoreCase))
        {
            PlayerBound = true;
            Player = character;
            PlayerCsys.CopyFrom(actorEntity.GetFrame());
            PlayerFloorHeight = character.GetFloorHeight();
            Deformable = actorEntity.GetDeformable();
        }
        return actorEntity;
    }

    public ThornComponent? CreateSound(ThornEntity entity)
    {
        if (IsReference(entity))
        {
            return null;
        }

        ThornSound sound = new ThornSound(SceneFrame, this, entity);
        bool spatial = entity.Is3DSound;

        string? templateName = entity.TemplateName;
        bool voice = false;
        if (HasPrefix(templateName, VoiceProfilePrefix))
        {
            voice = true;
            templateName = templateName.Length > VoiceProfilePrefix.Length ? templateName.Substring(VoiceProfilePrefix.Length + 1) : "";
        }
        sound.Init(templateName, voice);

        if (voice)
        {
            string? speaker = entity.UserString("speaker");
            if (speaker == null)
            {
                Log.Error($"Voice profile sound {entity.TemplateName} in script {Name} needs a speaker property");
            }
            sound.SetSpeaker(speaker);
        }
        sound.SequenceVolume = SequenceVolume;
        sound.Spatial = spatial;
        return sound;
    }

    public ThornComponent? CreateParticleSystem(ThornEntity entity)
    {
        if (IsReference(entity))
        {
            return null;
        }

        ThornParticleSystem particleSystem = new ThornParticleSystem(SceneFrame, this, entity);
        particleSystem.SetEffect(entity.TemplateName);
        return particleSystem;
    }

    public void LoadCompound(ThornEntity entity, ref SupportObject? model, ref EngineInstance? instance, ref Liberty.Engine.Scene.Animation.ScriptSet? scripts, Csys origin, ref bool owned)
    {
        model = null;
        instance = null;
        scripts = null;
        origin.SetIdentity();
        owned = false;

        if (IsReference(entity))
        {
            if (Room.FindProp(entity.Label) is not { } prop)
            {
                Log.Error($"Cannot find referenced prop {entity.Label} in the set layer");
                return;
            }
            model = prop;
            instance = prop.GetInstance();
            scripts = prop.GetScriptSet();
            return;
        }

        PetalCategory category = PetalInterfaceDatabase.GetCategory(entity.UserString("category"));
        if (category == PetalCategory.Ship && string.Equals(entity.TemplateName, PlayerShip, StringComparison.OrdinalIgnoreCase))
        {
            if (ShipObject.GetPlayer() == null)
            {
                Log.Error("No player ship");
            }
            ShipObject ship = ShipObject.RequiredPlayer;
            model = ship;
            instance = ship.GetInstance();
            scripts = null;
            EngineInstance? shipInstance = ship.GetInstance();
            HardpointSummary shipHardpoints = ship.GetHardpoints();
            origin.CopyFrom(ShipObject.GetHardpointCsys(shipHardpoints, "HpMount", shipInstance));
            return;
        }

        PropDescription description = new PropDescription();
        description.Archetype = entity.TemplateName;
        description.Name = entity.Label;
        description.Category = category;
        description.Csys.Position = entity.Position;
        description.Csys.Orientation = entity.Orientation;
        string? loadout = entity.UserString("loadout");
        description.Loadout = loadout != null ? loadout : "";

        PropObject newProp = new PropObject(Room, description);
        model = newProp;
        instance = newProp.GetInstance();
        scripts = newProp.GetScriptSet();
        owned = true;
        if (!RoomProps)
        {
            Sequence.AddObject(newProp, description.Name);
        }
        else
        {
            Room.AddProp(newProp);
        }
    }

    public CharacterObject? LoadCharacter(ThornEntity entity, string? actor)
    {
        bool isPlayer = false;
        bool isVendor = false;
        if (actor != null)
        {
            isPlayer = string.Equals(actor, "player", StringComparison.OrdinalIgnoreCase);
            isVendor = string.Equals(actor, "bartender", StringComparison.OrdinalIgnoreCase) || string.Equals(actor, "trader", StringComparison.OrdinalIgnoreCase) || string.Equals(actor, "shipdealer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(actor, "equipment", StringComparison.OrdinalIgnoreCase);
        }

        CharacterObject? character = null;
        if (isPlayer)
        {
            character = Room.FindPlayerCharacter();
            if (character == null)
            {
                Log.Error("Player hardpoint is missing, so script cannot connect to the player.");
                return null;
            }
        }
        else if (isVendor)
        {
            character = Room.FindCharacterAt(actor);
            if (character == null)
            {
                return null;
            }
        }
        else
        {
            if (BindingMethod == ScriptBinding.FirstCharacter)
            {
                character = Bindings.First();
            }
            else if (BindingMethod == ScriptBinding.ByName)
            {
                if (actor != null)
                {
                    character = Bindings.Find(actor);
                }
            }
            else if (BindingMethod != ScriptBinding.None)
            {
                Log.Error("Invalid character binding method");
            }

            if (character == null)
            {
                character = (CharacterObject?)Sequence.FindCharacter(actor);
            }
            if (character == null)
            {
                CharacterProperties properties = new CharacterProperties();
                CostumeDescriptions.Required.GetCostume(entity.TemplateName, ref properties.Costume);
                Csys frame = new Csys();
                frame.Position = entity.Position;
                frame.Orientation = entity.Orientation;
                character = CharacterObject.Create(properties, null, -1, Room, true, frame);
                Sequence.AddCharacter(character, actor);
            }
        }

        character.BeginScripted(KeepScript);
        return character;
    }

    public void CreateComponents()
    {
        int count = RequiredEngine.Entities.Count;
        Components = new ThornComponent?[count];
        ComponentCount = count;
        ThornComponent? scene = null;
        for (int entityIndex = 0; entityIndex < count; entityIndex++)
        {
            ThornEntity entity = RequiredEngine.Entities[entityIndex];
            bool reference = IsReference(entity);
            bool litAmbient = entity.LitAmbient;
            bool litDynamic = entity.LitDynamic;
            bool fog = entity.UserString("nofog") == null;
            bool runningLights = entity.UserString("running_lights") != null;
            string? priority = entity.UserString("priority");
            if (priority != null && !RtcSlider.IsEnabled(priority))
            {
                continue;
            }

            ThornComponent? component = null;
            switch (entity.EntityType)
            {
                case ThornEntityType.Scene:
                    {
                        float start = 0;
                        int stringId = 0;
                        bool hasStart = ThornScripts.GetUserFloat(entity, "TextStart", ref start);
                        bool hasString = ThornScripts.GetUserInt(entity, "TextString", ref stringId);
                        if (hasStart && hasString)
                        {
                            NeuroNetArrivalText.ShowString(start, (StringId)stringId);
                        }
                        if (priority != null)
                        {
                            CameraPriority = Numbers.ParseClampedInt(priority);
                        }
                        component = scene = new ThornScene(SceneFrame, this, entity);
                    }
                    break;

                case ThornEntityType.Marker:
                    component = CreateMarker(entity);
                    break;

                case ThornEntityType.Sound:
                    if (reference)
                    {
                        component = new ThornReference(SceneFrame, this, entity, FindReferenced(entity, "sound"));
                    }
                    else if (!string.Equals(entity.TemplateName, PlayerShipSound, StringComparison.OrdinalIgnoreCase))
                    {
                        component = CreateSound(entity);
                    }
                    else
                    {
                        component = new ThornPlayerEngineSound(SceneFrame, this, entity);
                    }
                    break;

                case ThornEntityType.Deformable:
                    component = CreateDeformable(entity);
                    break;

                case ThornEntityType.Compound:
                    component = CreateCompound(entity);
                    break;

                case ThornEntityType.Monitor:
                    component = CreateMonitor(entity);
                    break;

                case ThornEntityType.Camera:
                    component = reference ? CreateCameraReference(entity) : CreateCamera(entity);
                    break;

                case ThornEntityType.Light:
                    component = reference ? new ThornReference(SceneFrame, this, entity, FindReferenced(entity, "light")) : new ThornLight(SceneFrame, this, entity);
                    break;

                case ThornEntityType.ParticleSystem:
                    if (priority != null || RtcSlider.IsEnabled("script_particles"))
                    {
                        string? templateName = entity.TemplateName;
                        if (string.Equals(templateName, PlayerShipEngines, StringComparison.OrdinalIgnoreCase))
                        {
                            component = new ThornPlayerEngineEffect(SceneFrame, this, entity);
                        }
                        else if (!string.Equals(templateName, PlayerShipHover, StringComparison.OrdinalIgnoreCase) || ShipObject.GetPlayer() != null)
                        {
                            component = CreateParticleSystem(entity);
                        }
                    }
                    break;

                default:
                    break;
            }

            component?.SetLighting(litAmbient, litDynamic, fog, runningLights);
            Components[entityIndex] = component;
        }

        for (int entityIndex = 0; entityIndex < count; entityIndex++)
        {
            if (Components[entityIndex] is ThornComponent component)
            {
                component.SetScene((ThornScene?)scene);
                component.Link(Components, count);
            }
        }

        for (int entityIndex = 0; entityIndex < count; entityIndex++)
        {
            if (Components[entityIndex] is ThornComponent component)
            {
                RequiredEngine.Entities[entityIndex].Bind(component);
            }
        }

        for (int entityIndex = 0; entityIndex < count; entityIndex++)
        {
            if (Components[entityIndex] is not { } component)
            {
                continue;
            }

            ThornEntity entity = RequiredEngine.Entities[entityIndex];
            if (component.IsBackground() || IsReference(entity))
            {
                continue;
            }

            ThornEntityType type = entity.EntityType;
            if (type == ThornEntityType.Camera)
            {
                ThornCameraProperties cameraProperties = ((ThornCameraEntity)entity).Properties;
                component.SetHorizontalFov(cameraProperties.HorizontalFov);
                component.SetNearPlaneDistance(cameraProperties.NearPlane);
                component.SetFarPlaneDistance(cameraProperties.FarPlane);
            }
            else if (type == ThornEntityType.Sound)
            {
                component.SetProperties(((ThornSoundEntity)entity).Properties, PropertySet<AudioPropertyIndex>.All);
            }

            if (PlaceEntities)
            {
                if (type == ThornEntityType.Compound || type == ThornEntityType.Deformable || type == ThornEntityType.Camera || type == ThornEntityType.Sound
                    || type == ThornEntityType.ParticleSystem)
                {
                    component.SetPosition(entity.Position);
                    component.SetOrientation(entity.Orientation);
                }
                if (type == ThornEntityType.Deformable)
                {
                    component.SetFloorHeight(((ThornCompoundEntity)entity).FloorHeight);
                }
            }

            if (type == ThornEntityType.Marker)
            {
                PlaceMarker(entity, component);
            }
            else if (type == ThornEntityType.Camera)
            {
                PlaceCamera(entity, component, ((ThornCameraEntity)entity).Properties);
            }
        }
    }

    public bool GetEventSound(ThornSoundEvent soundEvent, ScriptEventSound eventSound)
    {
        eventSound.End = soundEvent.EventTime + (uint)soundEvent.Duration;
        eventSound.Loop = soundEvent.Loop;

        ThornEntity entity = soundEvent.Entity;
        if (entity.EntityType != ThornEntityType.Sound || IsReference(entity))
        {
            return false;
        }

        eventSound.Spatial = entity.Is3DSound;
        if (string.Equals(entity.TemplateName, PlayerShipSound, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if ((ThornSound?)Components[entity.Index] is not { } sound)
        {
            return false;
        }
        eventSound.Archetype = sound.Archetype;
        eventSound.Entity = sound;
        return true;
    }

    public void LoadSounds()
    {
        if (Engine == null)
        {
            return;
        }

        foreach (ThornEvent @event in Engine.Events)
        {
            ScriptEventSound eventSound = new ScriptEventSound();
            eventSound.Entity = null;
            eventSound.End = 0;
            if (@event is ThornSoundEvent soundEvent && GetEventSound(soundEvent, eventSound))
            {
                ScriptSound sound = new ScriptSound { Event = soundEvent };
                sound.EventSound.CopyFrom(eventSound);
                sound.Instance = null;
                sound.Loaded = false;
                Sounds.Add(sound);
            }
        }
    }

    public void StartSounds()
    {
        foreach (ScriptSound sound in Sounds)
        {
            if (sound.Loaded)
            {
                continue;
            }

            if (sound.EventSound.Archetype is { } archetype)
            {
                if (!archetype.IsStreamed())
                {
                    archetype.AddRef();
                }
                else
                {
                    PlayOptions parameters = GetPlayOptions(sound.EventSound, 0);
                    Sound.Source? instance = null;
                    Sound.Play(archetype, parameters, ref instance, true);
                    sound.Instance = instance;
                }
            }
            sound.Loaded = true;
        }
    }

    public int GetSoundOverrun()
    {
        int overrun = 0;
        uint time = RequiredEngine.CurrentTime;
        foreach (ScriptSound sound in Sounds)
        {
            if (sound.EventSound.Entity != null && sound.EventSound.Entity.IsFinished())
            {
                int left = (int)(sound.EventSound.End - time);
                if (left > overrun)
                {
                    overrun = left;
                }
            }
        }
        return overrun;
    }

    public void StopSounds()
    {
        foreach (ScriptSound sound in Sounds)
        {
            if (!sound.Loaded)
            {
                continue;
            }

            if (sound.EventSound.Archetype is { } archetype)
            {
                if (!archetype.IsStreamed())
                {
                    archetype.Release();
                }
                else if (sound.Instance != null)
                {
                    sound.Instance.Stop();
                    sound.Instance.Release();
                    sound.Instance = null;
                }
            }
            sound.Loaded = false;
        }
    }

    public void RemoveSound(Sound.Source? sound)
    {
        if (sound == null)
        {
            return;
        }

        int index = Sounds.FindIndex(entry => entry.Instance == sound);
        if (index >= 0)
        {
            Sounds.RemoveAt(index);
        }
    }

    public Sound.Source? PlaySound(ThornSoundEvent soundEvent, int offset)
    {
        foreach (ScriptSound sound in Sounds)
        {
            if (sound.Event == soundEvent)
            {
                if (sound.Instance == null)
                {
                    break;
                }
                ((Sound.StreamedSource)sound.Instance).StartStream(sound.EventSound.Archetype, offset);
                sound.Loaded = false;
                return sound.Instance;
            }
        }

        Sound.Source? instance = null;
        ScriptEventSound eventSound = new ScriptEventSound();
        if (GetEventSound(soundEvent, eventSound))
        {
            PlayOptions parameters = GetPlayOptions(eventSound, offset);
            Sound.Play(eventSound.Archetype, parameters, ref instance, false);
        }
        return instance;
    }

    public void Start(ThornPlayer? engine, string? name, ScriptBinding bindingMethod, bool looping, bool keepScript, bool placeEntities, int cameraPriority, bool fadeOut, string? trigger, bool roomProps, bool sequenceVolume)
    {
        this.Engine = engine;
        this.BindingMethod = bindingMethod;
        this.Looping = looping;
        this.KeepScript = keepScript;
        this.PlaceEntities = placeEntities;
        this.CameraPriority = cameraPriority;
        this.RoomProps = roomProps;
        this.FadeOut = fadeOut;
        Faded = false;
        this.SequenceVolume = sequenceVolume;
        this.Trigger = trigger;
        this.Name = null;
        this.Name = name;

        if (engine != null)
        {
            Duration = engine.Duration;
            CreateComponents();
            LoadSounds();
            StartSounds();
            engine.Looping = looping;
            engine.Start(0);
            engine.Update(0);
        }
    }

    public bool Update(int milliseconds)
    {
        if (Engine == null)
        {
            Done = true;
            return Done;
        }

        if (!Done)
        {
            if (!Finished)
            {
                Engine.Update(milliseconds + GetSoundOverrun());
                uint time = Engine.CurrentTime;
                if (!Looping && time >= Duration)
                {
                    Done = true;
                }
                if (FadeOut && !Faded)
                {
                    float seconds = (float)((Duration - time) * 0.001);
                    if (seconds <= ScreenFade.Duration)
                    {
                        if (seconds > 0.0)
                        {
                            ScreenFade.Fade(1.0f, (float)(1.0 / seconds));
                        }
                        else
                        {
                            ScreenFade.SetAlpha(1.0f);
                        }
                        Faded = true;
                    }
                }
            }
            else
            {
                Engine.Update((int)(Duration - Engine.CurrentTime));
                if (FadeOut)
                {
                    ScreenFade.SetAlpha(1.0f);
                    Faded = true;
                }
                Done = true;
                Finished = false;
            }
        }

        if (Done)
        {
            Engine.Update(100);
            if (FadeOut)
            {
                ScreenFade.SetAlpha(1.0f);
                Faded = true;
            }
        }
        return Done;
    }

    public void Restart()
    {
        if (Engine != null)
        {
            Engine.Stop();
            Engine.Start(0);
        }
    }

    public void Draw(IRenderCamera camera)
    {
        for (int entityIndex = 0; entityIndex < ComponentCount; entityIndex++)
        {
            if (Components[entityIndex] is ThornComponent component)
            {
                component.Draw(camera);
            }
        }
    }

    public void SetConnected(int entityIndex, bool connected) =>
        Sequence.SetObjectConnected(Require(Components[entityIndex]).GetInstance(), connected);

    public void Finish() => Finished = true;

    public void Advance(float fraction)
    {
        uint left = Duration - RequiredEngine.CurrentTime;
        if (left != 0)
        {
            int milliseconds = DoubleToInt(Math.Floor(left * fraction + 0.5));
            if (fraction >= 1.0)
            {
                milliseconds++;
            }
            Update(milliseconds);
        }
    }

    public static void RequestMotionScripts(ThornPlayer? engine, bool request)
    {
        if (engine == null)
        {
            return;
        }

        foreach (ThornEvent @event in engine.Events)
        {
            if (@event is ThornMotionEvent motion)
            {
                string? scriptName = motion.ScriptName;
                if (request)
                {
                    CharacterScripts.Get().RequestScripts(scriptName);
                }
                else
                {
                    CharacterScripts.Get().ReleaseScripts(scriptName);
                }
            }
        }
    }

    public static void FindBackgroundSounds(ThornPlayer? engine, out bool ambient, out bool music)
    {
        ambient = false;
        music = false;
        if (engine == null)
        {
            return;
        }

        foreach (ThornEntity entity in engine.Entities)
        {
            if (entity.EntityType != ThornEntityType.Sound)
            {
                continue;
            }
            if (string.Equals(entity.TemplateName, BackgroundAmbient, StringComparison.OrdinalIgnoreCase))
            {
                ambient = true;
            }
            else if (string.Equals(entity.TemplateName, BackgroundMusic, StringComparison.OrdinalIgnoreCase))
            {
                music = true;
            }
        }
    }

    internal const string SpecialMarkerPrefix = "special/";

    internal const string SpecialCameraPrefix = "camera/";

    private static ThornComponent? FindReferenced(ThornEntity entity, string kind)
    {
        ThornComponent? found = ScriptSequenceController.Instance.Find(entity.EntityType, entity.Label);
        if (found == null)
        {
            Log.Warning($"invalid {kind} reference to name {entity.Label}");
        }
        return found;
    }

    internal static bool IsReference(ThornEntity entity) => entity.IsReference;

    internal static bool HasPrefix([NotNullWhen(true)] string? text, string prefix) =>
        (text ?? "").StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    internal static PlayOptions GetPlayOptions(ScriptEventSound eventSound, int offset)
    {
        PlayOptions parameters = new PlayOptions();
        parameters.Streamed = eventSound.RequiredArchetype.IsStreamed();
        parameters.Is3d = eventSound.Spatial;
        parameters.Loop = eventSound.Loop;
        parameters.OffsetMilliseconds = offset;
        return parameters;
    }

    public const string BackgroundAmbient = "BackgroundAmbient";

    public const string BackgroundMusic = "BackgroundMusic";

    public const string PlayerShip = "PlayerShip";

    public const string PlayerShipSound = "PlayerShipSound";

    public const string PlayerShipEngines = "PlayerShipEngines";

    public const string PlayerShipHover = "PlayerShipHover";

    public const string VoiceProfilePrefix = "VoiceProfile";
}
