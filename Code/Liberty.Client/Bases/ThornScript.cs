using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Screens;
using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class ThornScript
{
    private global::Liberty.Engine.Thorn.ThornPlayer RequiredEngine => Engine ?? throw new InvalidOperationException("The script has no player.");

    public float GetPlayerFloorHeight()
    {
        return PlayerFloorHeight;
    }

    public ThornComponent? Find(global::Liberty.Engine.Thorn.ThornEntityType type, string? label)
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

    public Csys SceneFrame = new();

    public readonly RoomObject Room;

    public readonly ScriptSequence Sequence;

    [AllowNull]
    public CharacterBindings Bindings { get => field ?? throw new InvalidOperationException("The script has no character bindings."); set; }

    public global::Liberty.Engine.Thorn.ThornPlayer? Engine;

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

    public Csys PlayerCsys = new();

    public float PlayerFloorHeight;

    public global::Liberty.Rendering.Characters.DeformableObject? Deformable;

    public SupportObject? Player;

    public string? Trigger;

    public string? Name;

    public List<ScriptSound> Sounds = [];

    public ThornScript(RoomObject room, ScriptSequence sequence)
    {
        Room = room;
        Sequence = sequence;
        Reset();
    }

    protected virtual void Destruct()
    {
        for (int entityIndex = 0; entityIndex < ComponentCount; entityIndex++)
        {
            Components[entityIndex]?.Delete();
            Components[entityIndex] = null;
        }
        Components = [];
    }

    public void Delete() => Destruct();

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
                RequiredEngine.Release(entityIndex);
            }
        }
        Engine = null;
        Sequence.ReleaseObjects();
        Bindings = null;
        HeapStrings.Free(ref Trigger);
        HeapStrings.Free(ref Name);
        Stopped = true;
    }

    public ThornComponent? CreateScene(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new ThornScene(SceneFrame, this, entity);
    }

    public void PlaceMarker(global::Liberty.Engine.Thorn.ThornEntity entity, ThornComponent marker)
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
        SetpointInfo? setpoint = Room.RoomData.FindSetpointGeneric(setpointName, Name);
        if (setpoint == null)
        {
            GameLog.Error($"Generic script {Name} applied on trigger {Trigger} uses special marker {label} mapping to {setpointName} which not exist in setpoint layer");
            return;
        }

        Csys frame = SceneFrame.TransformToFrame(setpoint.Csys);
        marker.SetPosition(frame.Position);
        marker.SetOrientation(frame.Orientation);
        if (string.Equals(label, "special/p", StringComparison.OrdinalIgnoreCase))
        {
            SupportObject? player = Room.FindPlayerCharacter();
            if (player != null)
            {
                player.SetFloorHeight(frame.Position.Y);
            }
        }
    }

    public ThornComponent? CreateMarker(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        if (!IsReference(entity))
        {
            ThornMarker marker = new ThornMarker(SceneFrame, this, entity);
            marker.SetPosition(entity.Position);
            marker.SetOrientation(entity.Orientation);
            return marker;
        }

        ThornComponent? found = ScriptSequenceController.Instance.Find(global::Liberty.Engine.Thorn.ThornEntityType.Marker, entity.Label);
        if (found != null)
        {
            ThornMarkerReference markerReference = new ThornMarkerReference(SceneFrame, this, entity);
            markerReference.ReferencedEntity = found;
            return markerReference;
        }

        ThornMarker roomMarker = new ThornMarker(SceneFrame, this, entity);
        SetpointInfo? setpoint = Room.RoomData.FindSetpoint(entity.Label, Name);
        if (setpoint != null)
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

    public ThornComponent? CreateMonitor(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        if (IsReference(entity))
        {
            return null;
        }

        ThornCamera camera = new ThornCamera(SceneFrame, this, entity);
        camera.Create(Room.Camera, CameraPriority, true);
        return camera;
    }

    public void PlaceCamera(global::Liberty.Engine.Thorn.ThornEntity entity, ThornComponent camera, global::Liberty.Engine.Thorn.ThornCameraProperties cameraProperties)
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
        RoomCameraInfo? roomCamera = Room.RoomData.FindCameraGeneric(remapped, Name);
        if (roomCamera == null)
        {
            GameLog.Error($"Cannot find remapped special camera {remapped} implied by special camera name {label} and character hardpoint name {Trigger}");
            return;
        }

        Csys frame = SceneFrame.TransformToFrame(roomCamera.Csys);
        camera.SetPosition(frame.Position);
        camera.SetOrientation(frame.Orientation);
        camera.SetHorizontalFov(cameraProperties.HorizontalFov);
        camera.SetNearPlaneDistance(cameraProperties.NearPlane);
        camera.SetFarPlaneDistance(cameraProperties.FarPlane);
    }

    public ThornComponent? CreateCamera(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        ThornCamera camera = new ThornCamera(SceneFrame, this, entity);
        camera.Create(Room.Camera, CameraPriority, false);
        return camera;
    }

    public ThornComponent? CreateCameraReference(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        ThornComponent? found = ScriptSequenceController.Instance.Find(global::Liberty.Engine.Thorn.ThornEntityType.Camera, entity.Label);
        if (found != null)
        {
            ThornCameraReference camera = new ThornCameraReference(SceneFrame, this, entity);
            camera.ReferencedEntity = found;
            return camera;
        }

        RoomCameraInfo? roomCamera = Room.RoomData.FindCamera(entity.Label, Name);
        if (roomCamera != null)
        {
            ThornCamera placedCamera = new ThornCamera(SceneFrame, this, entity);
            placedCamera.Create(Room.Camera, CameraPriority, false);
            global::Liberty.Engine.Thorn.ThornCameraProperties cameraProperties = ((global::Liberty.Engine.Thorn.ThornCameraEntity)entity).Properties;
            Csys frame = SceneFrame.TransformToFrame(roomCamera.Csys);
            placedCamera.SetPosition(frame.Position);
            placedCamera.SetOrientation(frame.Orientation);
            placedCamera.SetHorizontalFov(cameraProperties.HorizontalFov);
            placedCamera.SetNearPlaneDistance(cameraProperties.NearPlane);
            placedCamera.SetFarPlaneDistance(cameraProperties.FarPlane);
            return placedCamera;
        }

        ThornCameraReference emptyReference = new ThornCameraReference(SceneFrame, this, entity);
        emptyReference.ReferencedEntity = null;
        return emptyReference;
    }

    public ThornComponent? CreateCompound(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        PetalCategory category = PetalInterfaceDatabase.GetCategory(ThornScripts.GetUserString(RequiredEngine, index, "category"));
        if (category == PetalCategory.Ship && string.Equals(entity.TemplateName, PlayerShip, StringComparison.OrdinalIgnoreCase) && ShipObject.GetPlayer() == null)
        {
            return null;
        }

        SupportObject? model = null;
        int instance = 0;
        global::Liberty.Engine.Scene.Animation.ScriptSet? scripts = null;
        Csys origin = new Csys();
        bool owned = false;
        LoadCompound(index, ref model, ref instance, ref scripts, origin, ref owned);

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

    public ThornComponent? CreateDeformable(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        if (IsReference(entity))
        {
            return null;
        }

        string? actor = null;
        string? value = ThornScripts.GetUserString(RequiredEngine, index, "Actor");
        if (value != null)
        {
            actor = value.ToLowerInvariant();
        }

        CharacterObject? character = LoadCharacter(entity, actor);
        if (character == null)
        {
            return null;
        }

        ThornDeformable actorEntity = new ThornDeformable(SceneFrame, this, entity, character);
        character.LightGroup = entity.LightGroup;
        character.SortGroup = entity.SortGroup;
        character.RenderType = ThornRenderType.Model;
        HeapStrings.Copy(ref actorEntity.SpeakerName, entity.Label);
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

    public ThornComponent? CreateSound(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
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
            string? speaker = ThornScripts.GetUserString(RequiredEngine, index, "speaker");
            if (speaker == null)
            {
                GameLog.Error($"Voice profile sound {entity.TemplateName} in script {Name} needs a speaker property");
            }
            sound.SetSpeaker(speaker);
        }
        sound.SequenceVolume = SequenceVolume;
        sound.SetSpatial(spatial);
        return sound;
    }

    public ThornComponent? CreatePlayerEngineSound(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new ThornPlayerEngineSound(SceneFrame, this, entity);
    }

    public ThornComponent? CreateSoundReference(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new ThornSoundReference(SceneFrame, this, entity);
    }

    public ThornComponent? CreateLight(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new ThornLight(SceneFrame, this, entity);
    }

    public ThornComponent? CreateLightReference(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new ThornLightReference(SceneFrame, this, entity);
    }

    public ThornComponent? CreateParticleSystem(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        if (IsReference(entity))
        {
            return null;
        }

        ThornParticleSystem particleSystem = new ThornParticleSystem(SceneFrame, this, entity);
        particleSystem.SetEffect(entity.TemplateName);
        return particleSystem;
    }

    public ThornComponent? CreatePlayerEngineEffect(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new ThornPlayerEngineEffect(SceneFrame, this, entity);
    }

    public void LoadCompound(int index, ref SupportObject? model, ref int instance, ref Liberty.Engine.Scene.Animation.ScriptSet? scripts, Csys origin, ref bool owned)
    {
        model = null;
        instance = -1;
        scripts = null;
        origin.SetIdentity();
        owned = false;

        global::Liberty.Engine.Thorn.ThornEntity entity = ThornScripts.RequireEntity(RequiredEngine, index);
        if (IsReference(entity))
        {
            PropObject? prop = Room.FindProp(entity.Label);
            if (prop == null)
            {
                GameLog.Error($"Cannot find referenced prop {entity.Label} in the set layer");
                return;
            }
            model = prop;
            instance = prop.GetInstance();
            scripts = prop.GetScriptSet();
            return;
        }

        PetalCategory category = PetalInterfaceDatabase.GetCategory(ThornScripts.GetUserString(RequiredEngine, index, "category"));
        if (category == PetalCategory.Ship && string.Equals(entity.TemplateName, PlayerShip, StringComparison.OrdinalIgnoreCase))
        {
            if (ShipObject.GetPlayer() == null)
            {
                GameLog.Error("No player ship");
            }
            ShipObject ship = ShipObject.RequiredPlayer;
            model = ship;
            instance = ship.GetInstance();
            scripts = null;
            int shipInstance = ship.GetInstance();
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
        string? loadout = ThornScripts.GetUserString(RequiredEngine, index, "loadout");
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

    public CharacterObject? LoadCharacter(global::Liberty.Engine.Thorn.ThornEntity entity, string? actor)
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
                GameLog.Error("Player hardpoint is missing, so script cannot connect to the player.");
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
                GameLog.Error("Invalid character binding method");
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
        int count = RequiredEngine.EntityCount;
        Components = new ThornComponent?[count];
        ComponentCount = count;
        for (int entityIndex = 0; entityIndex < count; entityIndex++)
        {
            Components[entityIndex] = null;
        }

        ThornComponent? scene = null;
        for (int entityIndex = 0; entityIndex < count; entityIndex++)
        {
            global::Liberty.Engine.Thorn.ThornEntity entity = ThornScripts.RequireEntity(RequiredEngine, entityIndex);
            bool reference = IsReference(entity);
            bool litAmbient = entity.LitAmbient;
            bool litDynamic = entity.LitDynamic;
            bool fog = ThornScripts.GetUserString(RequiredEngine, entityIndex, "nofog") == null;
            bool runningLights = ThornScripts.GetUserString(RequiredEngine, entityIndex, "running_lights") != null;
            string? priority = ThornScripts.GetUserString(RequiredEngine, entityIndex, "priority");
            if (priority != null && !RtcSlider.IsEnabled(priority))
            {
                continue;
            }

            ThornComponent? component = null;
            switch (entity.EntityType)
            {
                case global::Liberty.Engine.Thorn.ThornEntityType.Scene:
                    {
                        float start = 0;
                        int stringId = 0;
                        bool hasStart = ThornScripts.GetUserFloat(RequiredEngine, entityIndex, "TextStart", ref start);
                        bool hasString = ThornScripts.GetUserInt(RequiredEngine, entityIndex, "TextString", ref stringId);
                        if (hasStart && hasString)
                        {
                            NeuroNetArrivalText.ShowString(start, (StringId)stringId);
                        }
                        if (priority != null)
                        {
                            CameraPriority = LeadingNumber.Integer(priority);
                        }
                        component = scene = CreateScene(entity);
                    }
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Marker:
                    component = CreateMarker(entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Sound:
                    if (reference)
                    {
                        component = CreateSoundReference(entity);
                    }
                    else if (!string.Equals(entity.TemplateName, PlayerShipSound, StringComparison.OrdinalIgnoreCase))
                    {
                        component = CreateSound(entityIndex, entity);
                    }
                    else
                    {
                        component = CreatePlayerEngineSound(entity);
                    }
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Deformable:
                    component = CreateDeformable(entityIndex, entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Compound:
                    component = CreateCompound(entityIndex, entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Monitor:
                    component = CreateMonitor(entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Camera:
                    component = reference ? CreateCameraReference(entity) : CreateCamera(entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Light:
                    component = reference ? CreateLightReference(entity) : CreateLight(entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.ParticleSystem:
                    if (priority != null || RtcSlider.IsEnabled("script_particles"))
                    {
                        string? templateName = entity.TemplateName;
                        if (string.Equals(templateName, PlayerShipEngines, StringComparison.OrdinalIgnoreCase))
                        {
                            component = CreatePlayerEngineEffect(entity);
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

            if (component != null)
            {
                component.SetLighting(litAmbient, litDynamic, fog, runningLights);
            }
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
                RequiredEngine.Bind(entityIndex, component);
            }
        }

        for (int entityIndex = 0; entityIndex < count; entityIndex++)
        {
            ThornComponent? component = Components[entityIndex];
            if (component == null)
            {
                continue;
            }

            global::Liberty.Engine.Thorn.ThornEntity entity = ThornScripts.RequireEntity(RequiredEngine, entityIndex);
            if (component.IsBackground() || IsReference(entity))
            {
                continue;
            }

            global::Liberty.Engine.Thorn.ThornEntityType type = entity.EntityType;
            if (type == global::Liberty.Engine.Thorn.ThornEntityType.Camera)
            {
                global::Liberty.Engine.Thorn.ThornCameraProperties cameraProperties = ((global::Liberty.Engine.Thorn.ThornCameraEntity)entity).Properties;
                component.SetHorizontalFov(cameraProperties.HorizontalFov);
                component.SetNearPlaneDistance(cameraProperties.NearPlane);
                component.SetFarPlaneDistance(cameraProperties.FarPlane);
            }
            else if (type == global::Liberty.Engine.Thorn.ThornEntityType.Sound)
            {
                component.SetProperties(((global::Liberty.Engine.Thorn.ThornSoundEntity)entity).Properties, global::Liberty.Engine.Thorn.PropertySet<global::Liberty.Engine.Thorn.AudioPropertyIndex>.All);
            }

            if (PlaceEntities)
            {
                if (type == global::Liberty.Engine.Thorn.ThornEntityType.Compound || type == global::Liberty.Engine.Thorn.ThornEntityType.Deformable || type == global::Liberty.Engine.Thorn.ThornEntityType.Camera || type == global::Liberty.Engine.Thorn.ThornEntityType.Sound
                    || type == global::Liberty.Engine.Thorn.ThornEntityType.ParticleSystem)
                {
                    component.SetPosition(entity.Position);
                    component.SetOrientation(entity.Orientation);
                }
                if (type == global::Liberty.Engine.Thorn.ThornEntityType.Deformable)
                {
                    component.SetFloorHeight(((global::Liberty.Engine.Thorn.ThornCompoundEntity)entity).FloorHeight);
                }
            }

            if (type == global::Liberty.Engine.Thorn.ThornEntityType.Marker)
            {
                PlaceMarker(entity, component);
            }
            else if (type == global::Liberty.Engine.Thorn.ThornEntityType.Camera)
            {
                PlaceCamera(entity, component, ((global::Liberty.Engine.Thorn.ThornCameraEntity)entity).Properties);
            }
        }
    }

    public bool GetEventSound(int eventId, ScriptEventSound eventSound)
    {
        if (Engine == null)
        {
            return false;
        }

        global::Liberty.Engine.Thorn.ThornEvent @event = ThornScripts.RequireEvent(Engine, eventId);
        if (@event.EventType != global::Liberty.Engine.Thorn.ThornEventType.StartSound)
        {
            return false;
        }

        eventSound.End = @event.EventTime + (uint)@event.Duration;
        eventSound.Loop = ((global::Liberty.Engine.Thorn.ThornSoundEvent)@event).Loop;

        int index = @event.EntityIndex;
        global::Liberty.Engine.Thorn.ThornEntity entity = ThornScripts.RequireEntity(Engine, index);
        if (entity.EntityType != global::Liberty.Engine.Thorn.ThornEntityType.Sound || IsReference(entity))
        {
            return false;
        }

        eventSound.Spatial = entity.Is3DSound;
        if (string.Equals(entity.TemplateName, PlayerShipSound, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        ThornSound? sound = (ThornSound?)Components[index];
        if (sound == null)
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

        int count = Engine.EventCount;
        for (int eventIndex = 0; eventIndex < count; eventIndex++)
        {
            global::Liberty.Engine.Thorn.ThornEvent @event = ThornScripts.RequireEventAt(Engine, eventIndex);
            ScriptEventSound eventSound = new ScriptEventSound();
            eventSound.Entity = null;
            eventSound.End = 0;
            if (GetEventSound(@event.EventId, eventSound))
            {
                ScriptSound sound = new ScriptSound();
                sound.EventSound.CopyFrom(eventSound);
                sound.EventId = @event.EventId;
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

            ArchetypeClient.SoundArchetype? archetype = sound.EventSound.Archetype;
            if (archetype != null)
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

            ArchetypeClient.SoundArchetype? archetype = sound.EventSound.Archetype;
            if (archetype != null)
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

    public Sound.Source? PlaySound(uint id, int offset)
    {
        foreach (ScriptSound sound in Sounds)
        {
            if (sound.EventId == (int)id)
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
        if (GetEventSound((int)id, eventSound))
        {
            PlayOptions parameters = GetPlayOptions(eventSound, offset);
            Sound.Play(eventSound.Archetype, parameters, ref instance, false);
        }
        return instance;
    }

    public void Start(global::Liberty.Engine.Thorn.ThornPlayer? engine, string? name, ScriptBinding bindingMethod, bool looping, bool keepScript, bool placeEntities, int cameraPriority, bool fadeOut, string? trigger, bool roomProps, bool sequenceVolume)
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
        HeapStrings.Copy(ref this.Trigger, trigger);
        HeapStrings.Free(ref this.Name);
        HeapStrings.Copy(ref this.Name, name);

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

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        for (int entityIndex = 0; entityIndex < ComponentCount; entityIndex++)
        {
            if (Components[entityIndex] is ThornComponent component)
            {
                component.Draw(camera);
            }
        }
    }

    public void SetConnected(int entityIndex, bool connected)
    {
        Sequence.SetObjectConnected(Require(Components[entityIndex]).GetInstance(), connected);
    }

    public void Finish()
    {
        Finished = true;
    }

    public void Advance(float fraction)
    {
        uint left = Duration - RequiredEngine.CurrentTime;
        if (left != 0)
        {
            int milliseconds = DoubleToInt(global::System.Math.Floor(left * fraction + 0.5));
            if (fraction >= 1.0)
            {
                milliseconds++;
            }
            Update(milliseconds);
        }
    }

    public static void RequestMotionScripts(global::Liberty.Engine.Thorn.ThornPlayer? engine, bool request)
    {
        if (engine == null)
        {
            return;
        }

        int count = engine.EventCount;
        for (int eventIndex = 0; eventIndex < count; eventIndex++)
        {
            global::Liberty.Engine.Thorn.ThornEvent @event = ThornScripts.RequireEventAt(engine, eventIndex);
            if (@event.EventType == global::Liberty.Engine.Thorn.ThornEventType.StartMotion)
            {
                string? scriptName = ((global::Liberty.Engine.Thorn.ThornMotionEvent)@event).ScriptName;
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

    public static void FindBackgroundSounds(global::Liberty.Engine.Thorn.ThornPlayer? engine, out bool ambient, out bool music)
    {
        ambient = false;
        music = false;
        if (engine == null)
        {
            return;
        }

        int count = engine.EntityCount;
        for (int entityIndex = 0; entityIndex < count; entityIndex++)
        {
            global::Liberty.Engine.Thorn.ThornEntity entity = ThornScripts.RequireEntity(engine, entityIndex);
            if (entity.EntityType != global::Liberty.Engine.Thorn.ThornEntityType.Sound)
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

    internal static bool IsReference(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return entity.IsReference;
    }

    internal static bool HasPrefix([NotNullWhen(true)] string? text, string prefix)
    {
        return (text ?? "").StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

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
