using System;
using System.Collections.Generic;
using Liberty.Client.Audio;
using Liberty.Engine.Scene;
using Liberty.Files;
using Liberty.Files.Utf;
using static System.FormattableString;

namespace Liberty.Client.Common;

public static class ArchetypeClient
{
    public class HitEffect
    {
        public float Threshold;
        public List<uint> EffectIds = [];
        public List<EffectArchetype> Effects = [];

        public ArchetypeClient.HitEffect Clone() =>
            new ArchetypeClient.HitEffect { Threshold = Threshold, EffectIds = [.. EffectIds], Effects = [.. Effects] };

        internal static void ReadInto(IniFileReader ini, List<ArchetypeClient.HitEffect> effects)
        {
            ArchetypeClient.HitEffect effect = new() { Threshold = ini.GetValueFloat(0) };
            effects.Add(effect);
            for (uint valueIndex = 1; !ini.IsValueEmpty(valueIndex); valueIndex++)
            {
                effect.EffectIds.Add(new IdString(ini.GetValueString(valueIndex)).Id);
            }
        }

        internal static EffectArchetype? PickForHit(List<ArchetypeClient.HitEffect> effects, float hit)
        {
            if (effects.Count == 0)
            {
                return null;
            }

            for (int hitEffectIndex = 0; hitEffectIndex < effects.Count; hitEffectIndex++)
            {
                if (hit < effects[hitEffectIndex].Threshold)
                {
                    return hitEffectIndex != 0 ? effects[hitEffectIndex - 1].Pick() : null;
                }
            }
            return effects[^1].Pick();
        }

        public EffectArchetype? Pick()
        {
            if (Effects.Count == 0)
            {
                return null;
            }
            return Effects[GameRandom.Next(Effects.Count)];
        }

        public void Load()
        {
            if (Effects.Count != 0)
            {
                Unload();
            }

            foreach (uint id in EffectIds)
            {
                if (EffectArchetype.Find(id) is { } effect)
                {
                    effect.AddRef();
                    Effects.Add(effect);
                }
            }
        }

        public void Unload()
        {
            foreach (EffectArchetype effect in Effects)
            {
                effect.Release();
            }
            Effects.Clear();
        }
    }

    public class MaterialLibraryFile
    {
        public MaterialLibraryFile(in UniqueCacheString file, int id)
        {
            this.File = file;
            this.Id = id;
        }

        public UniqueCacheString File = new();
        public int Id;

        public ArchetypeClient.MaterialLibraryFile Clone() => new ArchetypeClient.MaterialLibraryFile(File, Id);
    }

    public class Root : Archetype.IClientObject
    {
        public LodRanges? Lods;
        public float DistanceRender;
        public float LodRange;
        public CacheString EnvmapMaterial = new();
        private Archetype.Root? _owner;
        public Archetype.Root Owner => _owner ?? throw new InvalidOperationException("The client object belongs to no archetype.");
        public int RefCount;
        public List<ArchetypeClient.MaterialLibraryFile> MaterialLibraries = [];
        public List<ModelLibraries> LoadedLibraries = [];
        public List<ArchetypeClient.HitEffect> SurfaceHitEffects = [];
        public bool MaterialsLoaded;
        public bool MaterialsActive;
        public bool MaterialsHookedUp;
        public bool HitEffectsLoaded;
        public bool LodsApplied;

        public void CopyFrom(ArchetypeClient.Root other)
        {
            Lods = other.Lods;
            DistanceRender = other.DistanceRender;
            LodRange = other.LodRange;
            EnvmapMaterial = other.EnvmapMaterial;
            _owner = other._owner;
            RefCount = other.RefCount;
            MaterialLibraries = other.MaterialLibraries.ConvertAll(lib => lib.Clone());
            LoadedLibraries = [.. other.LoadedLibraries];
            SurfaceHitEffects = other.SurfaceHitEffects.ConvertAll(effect => effect.Clone());
            MaterialsLoaded = other.MaterialsLoaded;
            MaterialsActive = other.MaterialsActive;
            MaterialsHookedUp = other.MaterialsHookedUp;
            HitEffectsLoaded = other.HitEffectsLoaded;
            LodsApplied = other.LodsApplied;
        }

        public Root()
        {
            DistanceRender = -1.0f;
            LodRange = -1.0f;
        }

        public virtual void Delete() => Lods = null;

        public virtual void SetArchetype(Archetype.Root? archetype) => _owner = archetype;

        public virtual void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);

        public virtual void AddReference() => RefCount++;

        public virtual void Release()
        {
            if (--RefCount == 0)
            {
                Unload();
                Delete();
            }
        }

        public void ApplyLods(LodRanges? source)
        {
            if (Lods == null)
            {
                LodRange = -1.0f;
            }
            else if (Owner.IsLoaded())
            {
                ApplyLodsTo(Owner.EngineArchetype, source);
            }
        }

        public void ApplyLodsTo(EngineArchetype? archetype, LodRanges? source)
        {
            if (Lods == null)
            {
                LodRange = -1.0f;
            }
            else
            {
                LodRange = LodRanges.ApplyList(archetype, Lods, source);
            }
        }

        public virtual void FreeResources() => Unload();

        public virtual void Unload()
        {
            if (MaterialsLoaded)
            {
                foreach (ModelLibraries loaded in LoadedLibraries)
                {
                    ModelLibraries? library = loaded;
                    ModelLibraryRegister.Release(ref library);
                }
                LoadedLibraries.Clear();

                MaterialsLoaded = false;
                MaterialsActive = false;
            }

            UnloadHitEffects();
            MaterialsHookedUp = false;
            LodsApplied = false;
        }

        public virtual bool Read(IniFileReader ini)
        {
            if (ini.IsValue("material_library"))
            {
                int id = !ini.IsValueEmpty(2) ? ini.GetValueInt(2) : -1;
                MaterialLibraries.Add(new ArchetypeClient.MaterialLibraryFile(new UniqueCacheString(ini.GetValueString()), id));
            }
            else if (LodRanges.ReadValue(ini, ref Lods))
            {
            }
            else if (ini.IsValue("distance_render"))
            {
                DistanceRender = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("envmap_material"))
            {
                EnvmapMaterial = new UniqueCacheString(ini.GetValueString());
            }
            else if (ini.IsValue("surface_hit_effects"))
            {
                ArchetypeClient.HitEffect.ReadInto(ini, SurfaceHitEffects);
            }
            else
            {
                return false;
            }
            return true;
        }

        public virtual void ReadLod(IniFileReader ini) => LodRanges.ReadSection(ini, ref Lods);

        public virtual void Redefine(Archetype.IClientObject? other)
        {
            ArchetypeClient.Root source = RequireSameClass<ArchetypeClient.Root>(other);

            Lods = LodRanges.CopyList(source.Lods);
            DistanceRender = source.DistanceRender;
            ApplyLods(null);
        }

        public bool LoadMaterials(bool preload)
        {
            if (!MaterialsLoaded)
            {
                MaterialsLoaded = true;

                foreach (ArchetypeClient.MaterialLibraryFile reference in MaterialLibraries)
                {
                    if (ModelLibraryRegister.Load(reference.File, !preload, reference.Id) is { } library)
                    {
                        LoadedLibraries.Add(library);
                    }
                }

                if (ModelLibraryRegister.Load(Owner.ArchetypeFile, !preload, -1) is { } archetypeLibrary)
                {
                    LoadedLibraries.Add(archetypeLibrary);
                }

                if (!preload)
                {
                    MaterialsActive = true;
                }
            }
            return true;
        }

        public void InitMaterials(bool preload) => LoadMaterials(preload);

        public virtual void Activate()
        {
            if (!MaterialsActive)
            {
                MaterialsActive = true;
                foreach (ModelLibraries library in LoadedLibraries)
                {
                    ModelLibraryRegister.Activate(library);
                }
            }

            if (!MaterialsHookedUp)
            {
                MaterialsHookedUp = true;
                if (Owner.IsLoaded())
                {
                    MaterialHookups.HookUpArchetype(Owner.EngineArchetype);
                }
            }
        }

        public virtual void Load()
        {
            if (!MaterialsLoaded && LoadMaterials(false))
            {
                Activate();
            }

            if (!HitEffectsLoaded)
            {
                LoadHitEffects();
            }

            if (!LodsApplied)
            {
                if (Owner.IsLoaded())
                {
                    ApplyLods(null);
                }
                LodsApplied = true;
            }
        }

        public EffectArchetype? GetHitEffect(float hit) => ArchetypeClient.HitEffect.PickForHit(SurfaceHitEffects, hit);

        public virtual void LoadHitEffects()
        {
            HitEffectsLoaded = true;
            foreach (ArchetypeClient.HitEffect effect in SurfaceHitEffects)
            {
                effect.Load();
            }
        }

        public virtual void UnloadHitEffects()
        {
            if (HitEffectsLoaded)
            {
                foreach (ArchetypeClient.HitEffect effect in SurfaceHitEffects)
                {
                    effect.Unload();
                }
                HitEffectsLoaded = false;
            }
        }
    }

    public class Ship : ArchetypeClient.Root
    {
        public IdString BayDoorsOpenSound = new();
        public IdString BayDoorsCloseSound = new();
        public CacheString Cockpit = new();
        public IdString PilotMesh = new();
        public float CameraOffsetUp;
        public float CameraOffsetBack;
        public float CameraAngularAcceleration;
        public float CameraAngularSlerpMultiplier;
        public float CameraHorizontalTurnAngle;
        public float CameraVerticalTurnUpAngle;
        public float CameraVerticalTurnDownAngle;
        public float CameraTurnLookAheadSlerpAmount;

        public void CopyFrom(ArchetypeClient.Ship other)
        {
            base.CopyFrom(other);
            BayDoorsOpenSound = other.BayDoorsOpenSound;
            BayDoorsCloseSound = other.BayDoorsCloseSound;
            Cockpit = other.Cockpit;
            PilotMesh = other.PilotMesh;
            CameraOffsetUp = other.CameraOffsetUp;
            CameraOffsetBack = other.CameraOffsetBack;
            CameraAngularAcceleration = other.CameraAngularAcceleration;
            CameraAngularSlerpMultiplier = other.CameraAngularSlerpMultiplier;
            CameraHorizontalTurnAngle = other.CameraHorizontalTurnAngle;
            CameraVerticalTurnUpAngle = other.CameraVerticalTurnUpAngle;
            CameraVerticalTurnDownAngle = other.CameraVerticalTurnDownAngle;
            CameraTurnLookAheadSlerpAmount = other.CameraTurnLookAheadSlerpAmount;
        }

        internal static float ReadTurnAngle(IniFileReader ini)
        {
            float angle = ini.GetValueFloat(0);
            if (angle < 0.0f)
            {
                angle = 0.0f;
            }
            else if (angle > 90.0f)
            {
                angle = 90.0f;
            }
            return angle * MathConstants.DegreesToRadians;
        }

        public Ship()
        {
            CameraAngularAcceleration = 0.07f;
            CameraAngularSlerpMultiplier = 0.04f;
            CameraHorizontalTurnAngle = 0.2f;
            CameraVerticalTurnUpAngle = 0.2f;
            CameraVerticalTurnDownAngle = 0.2f;
            CameraTurnLookAheadSlerpAmount = 0.5f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("bay_doors_open_snd"))
            {
                BayDoorsOpenSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("bay_doors_close_snd"))
            {
                BayDoorsCloseSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("cockpit"))
            {
                Cockpit = new UniqueCacheString(ini.GetValueString());
            }
            else if (ini.IsValue("pilot_mesh"))
            {
                PilotMesh = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("camera_offset"))
            {
                CameraOffsetUp = ini.GetValueFloat(0);
                CameraOffsetBack = ini.GetValueFloat(1);
            }
            else if (ini.IsValue("camera_angular_slerp_multiplier"))
            {
                CameraAngularSlerpMultiplier = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("camera_angular_acceleration"))
            {
                CameraAngularAcceleration = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("camera_horizontal_turn_angle"))
            {
                CameraHorizontalTurnAngle = ReadTurnAngle(ini);
            }
            else if (ini.IsValue("camera_vertical_turn_up_angle"))
            {
                CameraVerticalTurnUpAngle = ReadTurnAngle(ini);
            }
            else if (ini.IsValue("camera_vertical_turn_down_angle"))
            {
                CameraVerticalTurnDownAngle = ReadTurnAngle(ini);
            }
            else if (ini.IsValue("camera_turn_look_ahead_slerp_amount"))
            {
                CameraTurnLookAheadSlerpAmount = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.Ship source = RequireSameClass<ArchetypeClient.Ship>(other);
            BayDoorsOpenSound = source.BayDoorsOpenSound;
            BayDoorsCloseSound = source.BayDoorsCloseSound;
            CameraAngularSlerpMultiplier = source.CameraAngularSlerpMultiplier;
            CameraAngularAcceleration = source.CameraAngularAcceleration;
            CameraHorizontalTurnAngle = source.CameraHorizontalTurnAngle;
            CameraVerticalTurnUpAngle = source.CameraVerticalTurnUpAngle;
            CameraVerticalTurnDownAngle = source.CameraVerticalTurnDownAngle;
            CameraTurnLookAheadSlerpAmount = source.CameraTurnLookAheadSlerpAmount;
            CameraOffsetUp = source.CameraOffsetUp;
            CameraOffsetBack = source.CameraOffsetBack;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class Solar : ArchetypeClient.Root
    {
        public IdString OpenSound = new();
        public IdString CloseSound = new();
        public string ShapeName = "";

        public void CopyFrom(ArchetypeClient.Solar other)
        {
            base.CopyFrom(other);
            OpenSound = other.OpenSound;
            CloseSound = other.CloseSound;
            ShapeName = other.ShapeName;
        }

        public Solar() => ShapeName = "DEFAULT_TEXTURE";

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("shape_name"))
            {
                ShapeName = ini.GetValueString();
            }
            else if (ini.IsValue("open_sound"))
            {
                OpenSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("close_sound"))
            {
                CloseSound = new IdString(ini.GetValueString());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.Solar source = RequireSameClass<ArchetypeClient.Solar>(other);
            OpenSound = source.OpenSound;
            CloseSound = source.CloseSound;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class Projectile : ArchetypeClient.Root
    {
        public float ConstantEffectDelay;
        public IdString ConstantEffect = new();
        public IdString OneShotSound = new();

        public void CopyFrom(ArchetypeClient.Projectile other)
        {
            base.CopyFrom(other);
            ConstantEffectDelay = other.ConstantEffectDelay;
            ConstantEffect = other.ConstantEffect;
            OneShotSound = other.OneShotSound;
        }

        public Projectile() => ConstantEffectDelay = 0.0f;

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("const_effect_delay"))
            {
                ConstantEffectDelay = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("const_effect"))
            {
                ConstantEffect = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("one_shot_sound"))
            {
                OneShotSound = new IdString(ini.GetValueString());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.Projectile source = RequireSameClass<ArchetypeClient.Projectile>(other);
            ConstantEffectDelay = source.ConstantEffectDelay;
            ConstantEffect = source.ConstantEffect;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class Munition : ArchetypeClient.Projectile
    {
        public void LoadMunitionHitEffects()
        {
            if (HitEffects.Count != 0)
            {
                UnloadMunitionHitEffects();
            }

            foreach (uint id in HitEffectIds)
            {
                if (EffectArchetype.Find(id) is { } effect)
                {
                    effect.AddRef();
                    HitEffects.Add(effect);
                }
            }
        }

        public void UnloadMunitionHitEffects()
        {
            foreach (EffectArchetype effect in HitEffects)
            {
                effect.Release();
            }
            HitEffects.Clear();
        }

        public CacheString HardpointTrailParent = new();
        public List<uint> HitEffectIds = [];
        public List<EffectArchetype> HitEffects = [];

        public void CopyFrom(ArchetypeClient.Munition other)
        {
            base.CopyFrom(other);
            HardpointTrailParent = other.HardpointTrailParent;
            HitEffectIds = [.. other.HitEffectIds];
            HitEffects = [.. other.HitEffects];
        }

        public override void Load()
        {
            bool loaded = MaterialsLoaded && HitEffectsLoaded;
            base.Load();
            if (!loaded)
            {
                LoadMunitionHitEffects();
            }
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("munition_hit_effect"))
            {
                HitEffectIds.Add(new IdString(ini.GetValueString()).Id);
            }
            else if (ini.IsValue("HP_trail_parent"))
            {
                HardpointTrailParent = new CacheString(ini.GetValueString());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.Munition source = RequireSameClass<ArchetypeClient.Munition>(other);
            HardpointTrailParent = source.HardpointTrailParent;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);

        public override void Unload()
        {
            UnloadMunitionHitEffects();
            base.Unload();
        }

        public EffectArchetype? GetHitEffect()
        {
            if (HitEffects.Count == 0)
            {
                return null;
            }
            return HitEffects[GameRandom.Next(HitEffects.Count)];
        }
    }

    public class Asteroid : ArchetypeClient.Root
    {
        public override bool Read(IniFileReader ini) => base.Read(ini);

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class DynamicAsteroid : ArchetypeClient.Root
    {
        public IdString ParticleEffect = new();
        public bool HasParticleEffect;

        public void CopyFrom(ArchetypeClient.DynamicAsteroid other)
        {
            base.CopyFrom(other);
            ParticleEffect = other.ParticleEffect;
            HasParticleEffect = other.HasParticleEffect;
        }

        public DynamicAsteroid() => HasParticleEffect = false;

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("particle_effect"))
            {
                ParticleEffect = ini.GetValueString();
                HasParticleEffect = true;
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class Engine : ArchetypeClient.Root
    {
        public uint InsideSoundCone;
        public uint OutsideSoundCone;
        public float OutsideConeAttenuation;
        public IdString RumbleSound = new();
        public int RumblePitchMin;
        public int RumblePitchMax;
        public int RumbleAttenuationMin;
        public int RumbleAttenuationMax;
        public IdString CharacterStartSound = new();
        public IdString CharacterLoopSound = new();
        public int CharacterPitchMin;
        public int CharacterPitchMax;
        public IdString EngineKillSound = new();
        public IdString CruiseStartSound = new();
        public IdString CruiseLoopSound = new();
        public IdString CruiseStopSound = new();
        public IdString CruiseDisruptSound = new();
        public IdString CruiseBackfireSound = new();
        public IdString FlameEffect = new();
        public IdString TrailEffect = new();
        public IdString TrailEffectPlayer = new();
        public IdString CruiseDisruptEffect = new();

        public void CopyFrom(ArchetypeClient.Engine other)
        {
            base.CopyFrom(other);
            InsideSoundCone = other.InsideSoundCone;
            OutsideSoundCone = other.OutsideSoundCone;
            OutsideConeAttenuation = other.OutsideConeAttenuation;
            RumbleSound = other.RumbleSound;
            RumblePitchMin = other.RumblePitchMin;
            RumblePitchMax = other.RumblePitchMax;
            RumbleAttenuationMin = other.RumbleAttenuationMin;
            RumbleAttenuationMax = other.RumbleAttenuationMax;
            CharacterStartSound = other.CharacterStartSound;
            CharacterLoopSound = other.CharacterLoopSound;
            CharacterPitchMin = other.CharacterPitchMin;
            CharacterPitchMax = other.CharacterPitchMax;
            EngineKillSound = other.EngineKillSound;
            CruiseStartSound = other.CruiseStartSound;
            CruiseLoopSound = other.CruiseLoopSound;
            CruiseStopSound = other.CruiseStopSound;
            CruiseDisruptSound = other.CruiseDisruptSound;
            CruiseBackfireSound = other.CruiseBackfireSound;
            FlameEffect = other.FlameEffect;
            TrailEffect = other.TrailEffect;
            TrailEffectPlayer = other.TrailEffectPlayer;
            CruiseDisruptEffect = other.CruiseDisruptEffect;
        }

        internal static void ReadRange(IniFileReader ini, ref int low, ref int high)
        {
            low = ini.GetValueInt(0);
            high = ini.GetValueInt(1);
            if (low > high)
            {
                high = low;
            }
        }

        public Engine() => OutsideSoundCone = global::Liberty.Audio.SoundCone.FullAngle;

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("flame_effect"))
            {
                FlameEffect = new IdString(ini.GetValueString(0));
            }
            else if (ini.IsValue("trail_effect"))
            {
                TrailEffect = new IdString(ini.GetValueString(0));
            }
            else if (ini.IsValue("trail_effect_player"))
            {
                TrailEffectPlayer = new IdString(ini.GetValueString(0));
            }
            else if (ini.IsValue("cruise_disrupt_effect"))
            {
                CruiseDisruptEffect = new IdString(ini.GetValueString(0));
            }
            else if (ini.IsValue("inside_sound_cone"))
            {
                InsideSoundCone = (uint)ini.GetValueInt(0);
            }
            else if (ini.IsValue("outside_sound_cone"))
            {
                OutsideSoundCone = (uint)ini.GetValueInt(0);
            }
            else if (ini.IsValue("outside_cone_attenuation"))
            {
                OutsideConeAttenuation = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("rumble_sound"))
            {
                RumbleSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("rumble_pitch_range"))
            {
                ReadRange(ini, ref RumblePitchMin, ref RumblePitchMax);
            }
            else if (ini.IsValue("rumble_atten_range"))
            {
                ReadRange(ini, ref RumbleAttenuationMin, ref RumbleAttenuationMax);
            }
            else if (ini.IsValue("character_start_sound"))
            {
                CharacterStartSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("character_loop_sound"))
            {
                CharacterLoopSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("character_pitch_range"))
            {
                ReadRange(ini, ref CharacterPitchMin, ref CharacterPitchMax);
            }
            else if (ini.IsValue("cruise_start_sound"))
            {
                CruiseStartSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("cruise_loop_sound"))
            {
                CruiseLoopSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("cruise_stop_sound"))
            {
                CruiseStopSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("cruise_disrupt_sound"))
            {
                CruiseDisruptSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("cruise_backfire_sound"))
            {
                CruiseBackfireSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("engine_kill_sound"))
            {
                EngineKillSound = new IdString(ini.GetValueString());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.Engine source = RequireSameClass<ArchetypeClient.Engine>(other);
            RumblePitchMin = source.RumblePitchMin;
            RumblePitchMax = source.RumblePitchMax;
            RumbleAttenuationMin = source.RumbleAttenuationMin;
            RumbleAttenuationMax = source.RumbleAttenuationMax;
            CharacterPitchMin = source.CharacterPitchMin;
            CharacterPitchMax = source.CharacterPitchMax;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class ShieldGenerator : ArchetypeClient.Root
    {
        public IdString ShieldCollapseParticle = new();
        public IdString ShieldCollapseSound = new();
        public IdString ShieldRebuiltSound = new();
        public List<ArchetypeClient.HitEffect> ShieldHitEffects = [];

        public void CopyFrom(ArchetypeClient.ShieldGenerator other)
        {
            base.CopyFrom(other);
            ShieldCollapseParticle = other.ShieldCollapseParticle;
            ShieldCollapseSound = other.ShieldCollapseSound;
            ShieldRebuiltSound = other.ShieldRebuiltSound;
            ShieldHitEffects = other.ShieldHitEffects.ConvertAll(effect => effect.Clone());
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("shield_collapse_particle"))
            {
                ShieldCollapseParticle = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("shield_collapse_sound"))
            {
                ShieldCollapseSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("shield_rebuilt_sound"))
            {
                ShieldRebuiltSound = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("shield_hit_effects"))
            {
                ArchetypeClient.HitEffect.ReadInto(ini, ShieldHitEffects);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.ShieldGenerator source = RequireSameClass<ArchetypeClient.ShieldGenerator>(other);
            ShieldCollapseParticle = source.ShieldCollapseParticle;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);

        public new EffectArchetype? GetHitEffect(float hit) => ArchetypeClient.HitEffect.PickForHit(ShieldHitEffects, hit);

        public override void LoadHitEffects()
        {
            base.LoadHitEffects();
            foreach (ArchetypeClient.HitEffect effect in ShieldHitEffects)
            {
                effect.Load();
            }
        }

        public override void UnloadHitEffects()
        {
            base.UnloadHitEffects();
            foreach (ArchetypeClient.HitEffect effect in ShieldHitEffects)
            {
                effect.Unload();
            }
        }
    }

    public class Thruster : ArchetypeClient.Root
    {
        public IdString Particles = new();
        public CacheString HardpointParticles = new();

        public void CopyFrom(ArchetypeClient.Thruster other)
        {
            base.CopyFrom(other);
            Particles = other.Particles;
            HardpointParticles = other.HardpointParticles;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("particles"))
            {
                Particles = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("hp_particles"))
            {
                HardpointParticles = new CacheString(ini.GetValueString());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.Thruster source = RequireSameClass<ArchetypeClient.Thruster>(other);
            Particles = source.Particles;
            HardpointParticles = source.HardpointParticles;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class Launcher : ArchetypeClient.Root
    {
        public IdString FlashParticleName = new();
        public float FlashRadius;
        public string LightAnimation = "";
        public IdString DryFireSound = new();

        public void CopyFrom(ArchetypeClient.Launcher other)
        {
            base.CopyFrom(other);
            FlashParticleName = other.FlashParticleName;
            FlashRadius = other.FlashRadius;
            LightAnimation = other.LightAnimation;
            DryFireSound = other.DryFireSound;
        }

        public Launcher() => FlashRadius = 4.0f;

        public override void Load()
        {
            bool loaded = MaterialsLoaded && HitEffectsLoaded;
            base.Load();
            if (!loaded)
            {
                Archetype.Launcher launcher = (Archetype.Launcher)Owner;
                if (!launcher.ProjectileArchetype.IsEmpty())
                {
                    Archetype.GetEquipment(new ArchetypeId(launcher.ProjectileArchetype.GetId()))?.RequiredClientObject.Load();
                }
            }
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("flash_radius"))
            {
                FlashRadius = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("light_anim"))
            {
                LightAnimation = ini.GetValueString();
            }
            else if (ini.IsValue("flash_particle_name"))
            {
                FlashParticleName = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("dry_fire_sound"))
            {
                DryFireSound = new IdString(ini.GetValueString());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.Launcher source = RequireSameClass<ArchetypeClient.Launcher>(other);
            FlashRadius = source.FlashRadius;
            LightAnimation = source.LightAnimation;
            FlashParticleName = source.FlashParticleName;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class Gun : ArchetypeClient.Launcher
    {
        public IdString TurretSound = new();

        public void CopyFrom(ArchetypeClient.Gun other)
        {
            base.CopyFrom(other);
            TurretSound = other.TurretSound;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("turret_sound"))
            {
                TurretSound = new IdString(ini.GetValueString());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class Light : ArchetypeClient.Root
    {
        public Vector Color;
        public Vector GlowColor;
        public Vector MinColor;
        public float BulbSize;
        public float GlowSize;
        public float AverageDelay;
        public float BlinkDuration;
        public float Intensity;
        public float FlareConeMin;
        public float FlareConeMax;
        public float LightsourceCone;

        public void CopyFrom(ArchetypeClient.Light other)
        {
            base.CopyFrom(other);
            Color = other.Color;
            GlowColor = other.GlowColor;
            MinColor = other.MinColor;
            BulbSize = other.BulbSize;
            GlowSize = other.GlowSize;
            AverageDelay = other.AverageDelay;
            BlinkDuration = other.BlinkDuration;
            Intensity = other.Intensity;
            FlareConeMin = other.FlareConeMin;
            FlareConeMax = other.FlareConeMax;
            LightsourceCone = other.LightsourceCone;
        }

        public Light()
        {
            BulbSize = 1.0f;
            GlowSize = 1.0f;
            BlinkDuration = 0.3f;
            FlareConeMin = -1.0f;
            FlareConeMax = -1.0f;
            LightsourceCone = 180.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("color"))
            {
                Color = ini.GetVector() / 255.0f;
                if (GlowColor.X == 0.0f && GlowColor.Y == 0.0f && GlowColor.Z == 0.0f)
                {
                    GlowColor = Color;
                }
            }
            else if (ini.IsValue("glow_color"))
            {
                GlowColor = ini.GetVector() / 255.0f;
            }
            else if (ini.IsValue("min_color"))
            {
                MinColor = ini.GetVector() / 255.0f;
            }
            else if (ini.IsValue("avg_delay"))
            {
                AverageDelay = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("intensity"))
            {
                Intensity = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("bulb_size"))
            {
                BulbSize = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("glow_size"))
            {
                GlowSize = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("blink_duration"))
            {
                BlinkDuration = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("flare_cone"))
            {
                float inner = ini.GetValueFloat(0);
                float outer = ini.GetValueFloat(1);
                FlareConeMin = (float)Math.Cos((double)(outer * MathConstants.DegreesToRadians));
                FlareConeMax = (float)Math.Cos((double)(inner * MathConstants.DegreesToRadians));
            }
            else if (ini.IsValue("lightsource_cone"))
            {
                LightsourceCone = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.Light source = RequireSameClass<ArchetypeClient.Light>(other);
            Color = source.Color;
            GlowColor = source.GlowColor;
            MinColor = source.MinColor;
            AverageDelay = source.AverageDelay;
            Intensity = source.Intensity;
            BulbSize = source.BulbSize;
            GlowSize = source.GlowSize;
            BlinkDuration = source.BlinkDuration;
            FlareConeMin = source.FlareConeMin;
            FlareConeMax = source.FlareConeMax;
            LightsourceCone = source.LightsourceCone;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class Tractor : ArchetypeClient.Root
    {
        public readonly byte[] Color = new byte[3];
        public IdString OperatingEffect = new();
        public IdString TractorCompleteSound = new();

        public void CopyFrom(ArchetypeClient.Tractor other)
        {
            base.CopyFrom(other);
            Array.Copy(other.Color, Color, 3);
            OperatingEffect = other.OperatingEffect;
            TractorCompleteSound = other.TractorCompleteSound;
        }

        public Tractor() => Color[0] = Color[1] = Color[2] = 255;

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("color"))
            {
                for (uint component = 0; component < 3; component++)
                {
                    Color[component] = (byte)FloatToInt(ini.GetValueFloat(component));
                }
            }
            else if (ini.IsValue("operating_effect"))
            {
                OperatingEffect = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("tractor_complete_snd"))
            {
                TractorCompleteSound = new IdString(ini.GetValueString());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.Tractor source = RequireSameClass<ArchetypeClient.Tractor>(other);
            for (int component = 0; component < 3; component++)
            {
                Color[component] = source.Color[component];
            }
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class AttachedEffect : ArchetypeClient.Root
    {
        public IdString Particles = new();
        public bool UseThrottle;

        public void CopyFrom(ArchetypeClient.AttachedEffect other)
        {
            base.CopyFrom(other);
            Particles = other.Particles;
            UseThrottle = other.UseThrottle;
        }

        public AttachedEffect() => UseThrottle = false;

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("particles"))
            {
                Particles = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("use_throttle"))
            {
                UseThrottle = ini.GetValueBool(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.AttachedEffect source = RequireSameClass<ArchetypeClient.AttachedEffect>(other);
            Particles = source.Particles;
            UseThrottle = source.UseThrottle;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class InternalEffect : ArchetypeClient.Root
    {
        public IdString UseSound = new();

        public void CopyFrom(ArchetypeClient.InternalEffect other)
        {
            base.CopyFrom(other);
            UseSound = other.UseSound;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("use_sound"))
            {
                UseSound = new IdString(ini.GetValueString());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.InternalEffect source = RequireSameClass<ArchetypeClient.InternalEffect>(other);
            UseSound = source.UseSound;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class TradeLane : ArchetypeClient.Root
    {
        public IdString PlayerEnter = new();
        public IdString PlayerTravel = new();
        public IdString PlayerSplash = new();
        public IdString PlayerExit = new();
        public IdString PlayerDisrupt = new();
        public IdString ShipEnter = new();
        public IdString ShipTravel = new();
        public IdString ShipSplash = new();
        public IdString ShipExit = new();
        public IdString ShipDisrupt = new();
        public IdString RingActive = new();
        public IdString RingShield = new();
        public IdString RingTube = new();
        public float SecondsBeforeEnter;
        public float SecondsBeforeExit;
        public float SecondsBeforeSplash;
        public float ActivationStart;
        public float ActivationEnd;
        public float SpinAcceleration;
        public float SpinMax;
        public int EffectReferences;
        private const int EffectCount = 5;
        public readonly EffectArchetype?[] Effects = new EffectArchetype?[EffectCount];

        public void CopyFrom(ArchetypeClient.TradeLane other)
        {
            base.CopyFrom(other);
            PlayerEnter = other.PlayerEnter;
            PlayerTravel = other.PlayerTravel;
            PlayerSplash = other.PlayerSplash;
            PlayerExit = other.PlayerExit;
            PlayerDisrupt = other.PlayerDisrupt;
            ShipEnter = other.ShipEnter;
            ShipTravel = other.ShipTravel;
            ShipSplash = other.ShipSplash;
            ShipExit = other.ShipExit;
            ShipDisrupt = other.ShipDisrupt;
            RingActive = other.RingActive;
            RingShield = other.RingShield;
            RingTube = other.RingTube;
            SecondsBeforeEnter = other.SecondsBeforeEnter;
            SecondsBeforeExit = other.SecondsBeforeExit;
            SecondsBeforeSplash = other.SecondsBeforeSplash;
            ActivationStart = other.ActivationStart;
            ActivationEnd = other.ActivationEnd;
            SpinAcceleration = other.SpinAcceleration;
            SpinMax = other.SpinMax;
            EffectReferences = other.EffectReferences;
            Array.Copy(other.Effects, Effects, EffectCount);
        }

        public TradeLane()
        {
            SecondsBeforeEnter = 1.0f;
            SecondsBeforeExit = 1.0f;
            SecondsBeforeSplash = 1.0f;
            ActivationStart = 600.0f;
            ActivationEnd = 300.0f;
            SpinAcceleration = 25.0f;
            SpinMax = 50.0f;
        }

        private static readonly (string name, Action<ArchetypeClient.TradeLane, IdString> member)[] s_readEffectKeys =
        [
            ("tl_player_enter", (self, value) => self.PlayerEnter = value),
            ("tl_player_travel", (self, value) => self.PlayerTravel = value),
            ("tl_player_splash", (self, value) => self.PlayerSplash = value),
            ("tl_player_exit", (self, value) => self.PlayerExit = value),
            ("tl_player_disrupt", (self, value) => self.PlayerDisrupt = value),
            ("tl_ship_enter", (self, value) => self.ShipEnter = value),
            ("tl_ship_travel", (self, value) => self.ShipTravel = value),
            ("tl_ship_splash", (self, value) => self.ShipSplash = value),
            ("tl_ship_exit", (self, value) => self.ShipExit = value),
            ("tl_ship_disrupt", (self, value) => self.ShipDisrupt = value),
            ("tl_ring_active", (self, value) => self.RingActive = value),
            ("tl_ring_shield", (self, value) => self.RingShield = value),
            ("tl_ring_tube", (self, value) => self.RingTube = value),
        ];

        private static readonly string[] s_readIgnoredKeys = ["tl_ring_active_start", "tl_ring_active_loop", "tl_ring_active_end"];

        private static readonly (string name, Action<ArchetypeClient.TradeLane, float> member)[] s_readFloatKeys =
        [
            ("secs_before_enter", (self, value) => self.SecondsBeforeEnter = value),
            ("secs_before_exit", (self, value) => self.SecondsBeforeExit = value),
            ("secs_before_splash", (self, value) => self.SecondsBeforeSplash = value),
            ("activation_start", (self, value) => self.ActivationStart = value),
            ("activation_end", (self, value) => self.ActivationEnd = value),
            ("spin_max", (self, value) => self.SpinMax = value),
            ("spin_accel", (self, value) => self.SpinAcceleration = value),
        ];

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }
            foreach ((string name, Action<ArchetypeClient.TradeLane, IdString> member) key in s_readEffectKeys)
            {
                if (ini.IsValue(key.name))
                {
                    key.member(this, new IdString(ini.GetValueString()));
                    return true;
                }
            }
            foreach ((string name, Action<ArchetypeClient.TradeLane, float> member) key in s_readFloatKeys)
            {
                if (ini.IsValue(key.name))
                {
                    key.member(this, ini.GetValueFloat(0));
                    return true;
                }
            }
            foreach (string key in s_readIgnoredKeys)
            {
                if (ini.IsValue(key))
                {
                    return true;
                }
            }
            return false;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            ArchetypeClient.TradeLane source = RequireSameClass<ArchetypeClient.TradeLane>(other);
            if (source == null)
            {
                return;
            }

            base.Redefine(other);

            static void Take(ref float value, float otherValue, string name)
            {
                if (otherValue != value)
                {
                    Log.Warning(Invariant($"{value:F6}: '{name}' changed to {otherValue:F6}."));
                    value = otherValue;
                }
            }
            Take(ref SpinMax, source.SpinMax, "spin_max");
            Take(ref SpinAcceleration, source.SpinAcceleration, "spin_accel");
            Take(ref SecondsBeforeEnter, source.SecondsBeforeEnter, "secs_before_enter");
            Take(ref SecondsBeforeSplash, source.SecondsBeforeSplash, "secs_before_splash");
            Take(ref SecondsBeforeExit, source.SecondsBeforeExit, "secs_before_exit");
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);

        public void LoadEffects()
        {
            if (EffectReferences == 0)
            {
                IdString[] player = [PlayerEnter, PlayerTravel, PlayerSplash, PlayerExit, PlayerDisrupt];
                IdString[] ship = [ShipEnter, ShipTravel, ShipSplash, ShipExit, ShipDisrupt];
                for (int effectIndex = 0; effectIndex < EffectCount; effectIndex++)
                {
                    EffectArchetype? effect = EffectArchetype.Find(player[effectIndex].Id);
                    if (effect == null)
                    {
                        effect = EffectArchetype.Find(ship[effectIndex].Id);
                    }
                    Effects[effectIndex] = effect;
                    effect?.AddRef();
                }
            }
            ++EffectReferences;
        }

        public void UnloadEffects()
        {
            if (--EffectReferences == 0)
            {
                foreach (ref EffectArchetype? effect in new Span<EffectArchetype?>(Effects))
                {
                    if (effect != null)
                    {
                        effect.Release();
                        effect = null;
                    }
                }
            }
        }
    }

    public class RepairDroid : ArchetypeClient.Root
    {
        public IdString ActiveEffect = new();

        public void CopyFrom(ArchetypeClient.RepairDroid other)
        {
            base.CopyFrom(other);
            ActiveEffect = other.ActiveEffect;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
                return true;
            }

            if (ini.IsValue("active_effect"))
            {
                ActiveEffect = new IdString(ini.GetValueString());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.IClientObject? other)
        {
            base.Redefine(other);

            ArchetypeClient.RepairDroid source = RequireSameClass<ArchetypeClient.RepairDroid>(other);
            ActiveEffect = source.ActiveEffect;
        }

        public override void Copy(Archetype.IClientObject? other) => CopyArchetype(this, other, CopyFrom);
    }

    public class Shield : ArchetypeClient.Root
    {
        public override void Activate()
        {
        }
    }

    public class Factory : Archetype.IClientObjectFactory
    {
        public void Create(Archetype.ClassType type, ref Archetype.IClientObject? clientObject) => clientObject = type switch
        {
            Archetype.ClassType.Ship => CreateObject<ArchetypeClient.Ship>(),
            Archetype.ClassType.Solar => CreateObject<ArchetypeClient.Solar>(),
            Archetype.ClassType.Munition => CreateObject<ArchetypeClient.Munition>(),
            Archetype.ClassType.Mine or Archetype.ClassType.CounterMeasure => CreateObject<ArchetypeClient.Projectile>(),
            Archetype.ClassType.Asteroid => CreateObject<ArchetypeClient.Asteroid>(),
            Archetype.ClassType.DynamicAsteroid => CreateObject<ArchetypeClient.DynamicAsteroid>(),
            Archetype.ClassType.Engine => CreateObject<ArchetypeClient.Engine>(),
            Archetype.ClassType.Shield => CreateObject<ArchetypeClient.Shield>(),
            Archetype.ClassType.ShieldGenerator => CreateObject<ArchetypeClient.ShieldGenerator>(),
            Archetype.ClassType.Gun => CreateObject<ArchetypeClient.Gun>(),
            Archetype.ClassType.MineDropper or Archetype.ClassType.CounterMeasureDropper => CreateObject<ArchetypeClient.Launcher>(),
            Archetype.ClassType.Light => CreateObject<ArchetypeClient.Light>(),
            Archetype.ClassType.Thruster => CreateObject<ArchetypeClient.Thruster>(),
            Archetype.ClassType.Tractor => CreateObject<ArchetypeClient.Tractor>(),
            Archetype.ClassType.AttachedFxEquip => CreateObject<ArchetypeClient.AttachedEffect>(),
            Archetype.ClassType.InternalFxEquip => CreateObject<ArchetypeClient.InternalEffect>(),
            Archetype.ClassType.TradeLaneEquip => CreateObject<ArchetypeClient.TradeLane>(),
            Archetype.ClassType.RepairDroid => CreateObject<ArchetypeClient.RepairDroid>(),
            _ => CreateObject<ArchetypeClient.Root>(),
        };

        public static readonly ArchetypeClient.Factory Instance = new();
    }

    private static TObject RequireSameClass<TObject>(Archetype.IClientObject? other) where TObject : ArchetypeClient.Root =>
        (TObject?)other ?? throw new InvalidOperationException("There is no client object of the same class.");

    public static void LoadEquipment(EquipmentItemVector equipment)
    {
        foreach (EquipmentItem item in equipment.Equip)
        {
            Archetype.Equipment? archetype = Archetype.GetEquipment(item.GetArchetypeId());
            if (archetype != null && !item.IsInternal() && item.IsEquipped())
            {
                archetype.RequiredClientObject.Load();
            }
        }
    }

    public abstract class SoundArchetype
    {
        public abstract global::Liberty.Audio.SoundArchetype? GetLoaded();

        public abstract string GetFile();

        public abstract SoundClass GetSoundType();

        public abstract bool AddRef();

        public abstract int Release();

        public abstract int GetReferenceCount();

        public abstract int GetAttenuation();

        public abstract float GetMinDistance();

        public abstract float GetMaxDistance();

        public abstract bool IsStreamed();

        public abstract bool Is2dSound();

        public abstract float GetPitch();

        public virtual ArchetypeClient.SoundArchetype? GetLodSound() => null;

        public virtual bool IsPitchBendable() => false;

        public virtual int GetPriority() => 0;

        public IdString Nickname = new();

        public static global::Liberty.Audio.SoundArchetype? Load(ArchetypeClient.SoundArchetype sound, UtfArchive? voice)
        {
            global::Liberty.Audio.SoundArchetype? loaded = null;
            if (!ClientSoundManager.IsAvailable || DataFolder.Root.Length == 0)
            {
                return loaded;
            }

            string file = sound.GetFile();
            if ((voice != null ? voice.Root.ReadAll(file) : DataFolder.ReadAllBytes(file)) is { } contents)
            {
                bool flat = PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.Use3DSounds) < 1.0f;
                bool pan = sound.Is2dSound() || flat;
                bool bend = ClientConfig.IsOptionOn(ConfigOption.Audio) && ClientConfig.IsOptionOn(ConfigOption.PitchBendSounds);
                global::Liberty.Audio.ArchetypeOptions options = new(Is3D: !pan, IsPan: pan, MutesAtMaxDistance: true,
                    HasFrequencyControl: sound.IsPitchBendable() && bend);

                loaded = ClientSoundManager.Current.CreateArchetype(contents, file, options);
            }
            else
            {
                Log.Warning($"Sound filename \"{file}\" not found.");
            }

            if (loaded == null)
            {
                Log.Warning($"Failed to create archetype for sound filename \"{file}\"");
            }

            return loaded;
        }
    }

    public abstract class VoiceMessageArchetype : ArchetypeClient.SoundArchetype
    {
    }

    public abstract class VoiceArchetype
    {
        public abstract void SetFile(uint lineId, string file);

        public abstract string GetFile(uint lineId);

        public abstract UtfArchive? Open();

        public abstract string GetName();

        public abstract ArchetypeClient.SoundArchetype? FindLine(uint lineId);

        public abstract List<string> GetScripts();
    }

    public static void CopyArchetype<T>(T self, Archetype.IClientObject? other, Action<T> copyFrom) where T : ArchetypeClient.Root
    {
        T source = RequireSameClass<T>(other);
        int referenceCount = self.RefCount;
        copyFrom(source);
        self.RefCount = referenceCount;
        self.Lods = LodRanges.CopyList(source.Lods);
    }

    public static Archetype.IClientObject? CreateObject<TObject>() where TObject : ArchetypeClient.Root, new()
    {
        TObject @object = new TObject();
        @object.AddReference();
        return @object;
    }

    public class IniSound : ArchetypeClient.SoundArchetype
    {
        public override string GetFile() => File.Value;

        public override SoundClass GetSoundType() => Type;

        public override int GetAttenuation() => Attenuation;

        public override float GetMinDistance() => MinDistance;

        public override float GetMaxDistance() => MaxDistance;

        public override bool IsStreamed() => Streamer;

        public override bool Is2dSound() => Is2d;

        public override bool IsPitchBendable() => PitchBendable;

        public UniqueCacheString File = new();
        public global::Liberty.Audio.SoundArchetype? Loaded;
        public float MinDistance = 50.0f;
        public float MaxDistance = 300.0f;
        public int Attenuation;
        public int PitchRange;
        public SoundClass Type;
        public SoundPersistence Persistence;
        public bool PitchBendable;
        public bool RandomPitch;
        public bool Streamer;
        public bool Is2d;
        public bool LodApplied;
        public readonly IdString[] LodSoundNicknames = new IdString[2];
        public ArchetypeClient.SoundArchetype? LodSound;
        public short LodReferenceCount;
        public short ReferenceCount;

        public IniSound Clone()
        {
            IniSound copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(IniSound other)
        {
            Nickname = other.Nickname;
            File = other.File;
            Loaded = other.Loaded;
            MinDistance = other.MinDistance;
            MaxDistance = other.MaxDistance;
            Attenuation = other.Attenuation;
            PitchRange = other.PitchRange;
            Type = other.Type;
            Persistence = other.Persistence;
            PitchBendable = other.PitchBendable;
            RandomPitch = other.RandomPitch;
            Streamer = other.Streamer;
            Is2d = other.Is2d;
            LodApplied = other.LodApplied;
            LodSoundNicknames[0] = other.LodSoundNicknames[0];
            LodSoundNicknames[1] = other.LodSoundNicknames[1];
            LodSound = other.LodSound;
            LodReferenceCount = other.LodReferenceCount;
            ReferenceCount = other.ReferenceCount;
        }

        public static void SetLodLevel(int level)
        {
            if (level != s_lodLevel)
            {
                s_lodLevel = level;
                foreach (ArchetypeClient.IniSound sound in s_sounds.Values)
                {
                    sound.SetLod(s_lodLevel);
                }
            }
        }

        public static void LoadPersistent(SoundPersistence persistence)
        {
            foreach (ArchetypeClient.IniSound sound in s_sounds.Values)
            {
                if (sound.Persistence == persistence)
                {
                    sound.AddRef();
                }
            }
        }

        public static void ReleasePersistent(SoundPersistence persistence)
        {
            foreach (ArchetypeClient.IniSound sound in s_sounds.Values)
            {
                if (sound.Persistence == persistence)
                {
                    sound.Release();
                }
            }
        }

        public static ArchetypeClient.SoundArchetype? Find(in IdString nickname)
        {
            ArchetypeClient.IniSound? sound = null;
            if (!nickname.IsEmpty())
            {
                sound = Lookup(nickname);
            }

            if (sound == null)
            {
                Log.Warning($"unknown Sound archetype '{nickname.GetString()}'");
            }

            return sound;
        }

        public static void LoadFile(string file, bool reload)
        {
            IniFileReader ini = new();
            if (!ini.Open(file))
            {
                return;
            }

            while (ini.ReadHeader())
            {
                if (!ini.IsHeader("Sound"))
                {
                    continue;
                }

                ArchetypeClient.IniSound sound = new();
                sound.MinDistance = sound.MaxDistance = -1.0f;
                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        sound.Nickname = ini.GetValueString();
                    }
                    else
                    {
                        sound.Read(ini);
                    }
                }

                if (sound.Nickname.IsEmpty())
                {
                    Log.Error($"Sound has no nickname.  Skipping. Filename({sound.File.Value}) IniFile({file}).");
                    continue;
                }

                float attenuation = (float)sound.Attenuation;
                float clamped = attenuation > 0.0f ? 0.0f : (attenuation < MinAttenuation ? MinAttenuation : attenuation);
                if (clamped != attenuation)
                {
                    Log.Warning($"sound \"{sound.File.Value}\" has attenuation out of valid range (0, -96)");
                }

                sound.Attenuation = FloatToInt(clamped);

                if (sound.MinDistance < 0.0f)
                {
                    sound.MinDistance = sound.MaxDistance = -1.0f;
                }
                else if (sound.MinDistance >= sound.MaxDistance)
                {
                    Log.Warning($"Sound archetype '{sound.Nickname.GetString()}' has invalid range.");
                }

                Add(sound.Nickname, sound, reload);
            }
        }

        public static void Shutdown()
        {
            foreach (ArchetypeClient.IniSound sound in s_sounds.Values)
            {
                while (sound.Release() != 0)
                {
                }
            }

            s_sounds.Clear();
        }

        public static void WriteCensus(CensusWriter census)
        {
            census.Section("client.sound");
            foreach ((uint id, ArchetypeClient.IniSound sound) in s_sounds)
            {
                using CensusScope scope = new(census, $"sound 0x{id:x8}");
                census.Text("nickname", sound.Nickname.GetString());
                census.Text("file", sound.File.Value);
                census.Real("min_distance", sound.MinDistance);
                census.Real("max_distance", sound.MaxDistance);
                census.Integer("attenuation", sound.Attenuation);
                census.Integer("crv_pitch", sound.PitchRange);
                census.Integer("type", (uint)sound.Type);
                census.Hex("persistent", (uint)sound.Persistence);
                census.Flag("pitch_bendable", sound.PitchBendable);
                census.Flag("random_pitch", sound.RandomPitch);
                census.Flag("streamer", sound.Streamer);
                census.Flag("is_2d", sound.Is2d);
                census.Hex("lod1", sound.LodSoundNicknames[0].Id);
                census.Hex("lod2", sound.LodSoundNicknames[1].Id);
            }
            using CensusScope countScope = new(census, "sound");
            census.Integer("count", s_sounds.Count);
        }

        internal const float MinAttenuation = -96.0f;
        internal const float RangeScale = 30.0f;
        internal static readonly (string name, SoundClass type)[] s_soundTypes =
        {
            ("normal", SoundClass.Effect),
            ("interface", SoundClass.Interface),
            ("voice", SoundClass.Voice),
            ("music", SoundClass.Music),
            ("ambience", SoundClass.Ambience),
        };
        internal static readonly uint s_noneId = NicknameId.Create("NONE");
        internal static int s_lodLevel;
        internal static readonly SortedDictionary<uint, ArchetypeClient.IniSound> s_sounds = [];

        internal static ArchetypeClient.IniSound? Lookup(in IdString nickname) => s_sounds.GetValueOrDefault(nickname.Id);

        internal static void Add(in IdString nickname, ArchetypeClient.IniSound sound, bool reload)
        {
            ArchetypeClient.IniSound? existing = null;
            if (!nickname.IsEmpty())
            {
                existing = Lookup(nickname);
            }

            if (existing != null)
            {
                if (string.Equals(existing.Nickname.GetString(), nickname.GetString(), StringComparison.OrdinalIgnoreCase))
                {
                    Log.Warning($"Redefining sound '{nickname.GetString()}'.");
                    existing.Assign(sound, reload);
                    return;
                }

                Log.Error($"Sound nickname collision ({existing.Nickname.GetString()}) and ({nickname.GetString()})");
                return;
            }

            s_sounds.TryAdd(sound.Nickname.Id, sound.Clone());
        }

        public override bool AddRef()
        {
            if (GetLodSound() == this)
            {
                if (Loaded == null && ClientSoundManager.IsAvailable)
                {
                    Loaded = Load(this, null);
                }

                ReferenceCount++;
                return Loaded != null;
            }

            if (LodSound != null)
            {
                return LodSound.AddRef();
            }

            LodReferenceCount++;
            return true;
        }

        public override int Release()
        {
            if (GetLodSound() == this)
            {
                if (ReferenceCount != 0)
                {
                    ReferenceCount--;
                }

                if (ReferenceCount <= 0 && Loaded != null)
                {
                    ClientSoundManager.Current.DestroyArchetype(Loaded);
                    Loaded = null;
                }

                return ReferenceCount;
            }

            if (LodSound != null)
            {
                return LodSound.Release();
            }

            if (LodReferenceCount != 0)
            {
                LodReferenceCount--;
            }

            return LodReferenceCount;
        }

        public override int GetReferenceCount()
        {
            if (GetLodSound() == this)
            {
                return ReferenceCount;
            }

            if (LodSound != null)
            {
                return LodSound.GetReferenceCount();
            }

            return LodReferenceCount;
        }

        public override global::Liberty.Audio.SoundArchetype? GetLoaded()
        {
            if (GetLodSound() == this)
            {
                return Loaded;
            }

            if (LodSound != null)
            {
                return LodSound.GetLoaded();
            }

            return null;
        }

        public override float GetPitch()
        {
            if (GetLodSound() == this)
            {
                float pitch = 0.0f;
                if (RandomPitch && PitchRange > 0)
                {
                    pitch = GameRandom.Next(-PitchRange, PitchRange + 1);
                }

                return pitch;
            }

            if (LodSound != null)
            {
                return LodSound.GetPitch();
            }

            return 0.0f;
        }

        public override ArchetypeClient.SoundArchetype? GetLodSound()
        {
            if (!LodApplied)
            {
                SetLod(s_lodLevel);
            }

            return LodSound;
        }

        public void SetLod(int level)
        {
            LodApplied = true;
            if (LodSound == null)
            {
                LodSound = this;
            }

            ArchetypeClient.SoundArchetype? sound;
            if (level > 0 && !LodSoundNicknames[level - 1].IsEmpty() && LodSoundNicknames[level - 1].Id != Nickname.Id)
            {
                if (LodSoundNicknames[level - 1].Id == s_noneId)
                {
                    sound = null;
                }
                else
                {
                    sound = Find(LodSoundNicknames[level - 1]);
                    if (sound == null)
                    {
                        Log.Error($"[Sound] {Nickname.GetString()}. Specified 'lod{level} = {LodSoundNicknames[level - 1].GetString()}' not found.  Sound won't play.");
                    }
                }
            }
            else
            {
                sound = this;
            }

            if (sound != LodSound)
            {
                int count = GetReferenceCount();
                for (int reference = count; reference > 0; reference--)
                {
                    Release();
                    sound?.AddRef();
                }

                LodSound = sound;
            }
        }

        public void Read(IniFileReader ini)
        {
            if (ini.IsValue("file"))
            {
                File = new UniqueCacheString(ini.GetValueString());
                return;
            }

            if (ini.IsValue("attenuation"))
            {
                Attenuation = FloatToInt(ini.GetValueFloat(0));
                return;
            }

            if (ini.IsValue("range"))
            {
                MinDistance = ini.GetValueFloat(0);
                if (ini.IsValueEmpty(1))
                {
                    MaxDistance = RangeScale * MinDistance;
                }
                else
                {
                    MaxDistance = ini.GetValueFloat(1);
                }

                return;
            }

            if (ini.IsValue("persistent"))
            {
                string? value = ini.GetValueString();
                if (string.Equals("space", value, StringComparison.OrdinalIgnoreCase))
                {
                    Persistence = SoundPersistence.Space;
                }
                else if (string.Equals("gameflow", value, StringComparison.OrdinalIgnoreCase))
                {
                    Persistence = SoundPersistence.Gameflow;
                }
                else
                {
                    Log.Warning($"unknown 'persistent' value {value}.");
                }

                return;
            }

            if (ini.IsValue("type"))
            {
                string? value = ini.GetValueString();
                foreach (var entry in s_soundTypes)
                {
                    if (string.Equals(value, entry.name, StringComparison.OrdinalIgnoreCase))
                    {
                        Type = entry.type;
                        return;
                    }
                }

                Log.Warning($"unknown 'type' value {value}.");
                return;
            }

            if (ini.IsValue("streamer"))
            {
                Streamer = ini.GetBool(0);
                return;
            }

            if (ini.IsValue("is_2d"))
            {
                Is2d = ini.GetValueBool(0);
                return;
            }

            if (ini.IsValue("pitch_bendable"))
            {
                PitchBendable = ini.GetBool(0);
                return;
            }

            if (ini.IsValue("crv_pitch"))
            {
                RandomPitch = true;
                PitchBendable = true;
                PitchRange = FloatToInt(ini.GetValueFloat(0));
                return;
            }

            int level;
            if (ini.IsValue("lod1"))
            {
                level = 0;
            }
            else if (ini.IsValue("lod2"))
            {
                level = 1;
            }
            else
            {
                Log.Warning($"unknown [Sound] parameter {ini.GetValueName()}.");
                return;
            }

            IdString name = new();
            name = ini.GetValueString();
            for (; level < 2; level++)
            {
                LodSoundNicknames[level] = name;
            }
        }

        public void Assign(ArchetypeClient.IniSound other, bool reload)
        {
            if (!reload && string.CompareOrdinal(File.Value, other.File.Value) == 0)
            {
                global::Liberty.Audio.SoundArchetype? keptLoaded = Loaded;
                short keptReferenceCount = ReferenceCount;
                short keptLodReferenceCount = LodReferenceCount;
                ArchetypeClient.SoundArchetype? keptLodSound = LodSound;
                bool keptLodApplied = LodApplied;
                CopyFrom(other);
                Loaded = keptLoaded;
                ReferenceCount = keptReferenceCount;
                LodReferenceCount = keptLodReferenceCount;
                LodSound = keptLodSound;
                LodApplied = keptLodApplied;
                return;
            }

            int count = GetReferenceCount();
            for (int reference = count; reference > 0; reference--)
            {
                Release();
            }

            CopyFrom(other);
            for (int reference = count; reference > 0; reference--)
            {
                AddRef();
            }
        }
    }
}
