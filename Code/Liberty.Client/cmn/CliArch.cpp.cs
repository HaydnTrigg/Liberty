
namespace Liberty.Client;
using static Liberty.Client.CliArch_cpp;

public static partial class Archetype_Client
{

    public static void CopyArchetype(Archetype_Client.CliAsteroid? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliAsteroid? src = other as Archetype_Client.CliAsteroid;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliDynamicAsteroid? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliDynamicAsteroid? src = other as Archetype_Client.CliDynamicAsteroid;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliEQAttachedFX? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliEQAttachedFX? src = other as Archetype_Client.CliEQAttachedFX;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliEQEngine? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliEQEngine? src = other as Archetype_Client.CliEQEngine;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliEQGun? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliEQGun? src = other as Archetype_Client.CliEQGun;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliEQInternalFX? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliEQInternalFX? src = other as Archetype_Client.CliEQInternalFX;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliEQLauncher? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliEQLauncher? src = other as Archetype_Client.CliEQLauncher;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliEQLight? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliEQLight? src = other as Archetype_Client.CliEQLight;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliEQRepairDroid? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliEQRepairDroid? src = other as Archetype_Client.CliEQRepairDroid;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliEQShieldGenerator? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliEQShieldGenerator? src = other as Archetype_Client.CliEQShieldGenerator;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliEQThruster? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliEQThruster? src = other as Archetype_Client.CliEQThruster;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliEQTractor? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliEQTractor? src = other as Archetype_Client.CliEQTractor;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliEQTradeLane? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliEQTradeLane? src = other as Archetype_Client.CliEQTradeLane;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliMunition? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliMunition? src = other as Archetype_Client.CliMunition;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliProj? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliProj? src = other as Archetype_Client.CliProj;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliRoot? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliRoot? src = other as Archetype_Client.CliRoot;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliShip? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliShip? src = other as Archetype_Client.CliShip;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static void CopyArchetype(Archetype_Client.CliSolar? self, Archetype.ICliObj? other)
    {
        Archetype_Client.CliSolar? src = other as Archetype_Client.CliSolar;
        int refs = self.refCount;
        LodRanges? lods = self.lods;
        self.CopyFrom(src);
        self.refCount = refs;
        self.lods = lods;
        ArchLod_Copy(ref self.lods, src.lods);
    }

    public static Archetype.ICliObj? CreateCliObj<T>() where T : Archetype_Client.CliRoot, new()
    {
        T @object = new T();
        @object.AddRef();
        return @object;
    }
}

public static partial class Archetype_Client
{
    public partial class CliRoot
    {
        public CliRoot()
        {
            lods = null;
            distanceRender = -1.0f;
            lodRange = -1.0f;
            archetype = null;
            refCount = 0;
            loader = null;
            materialsLoaded = false;
            active = false;
            hookedUp = false;
            hitEffectsLoaded = false;
            lodsApplied = false;
        }

        protected virtual void Destruct()
        {
            ArchLod_Free(ref lods);
        }

        public void Delete() => Destruct();

        public override void set_archetype(Archetype.Root? arch)
        {
            archetype = arch;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }

        public override void AddRef()
        {
            refCount++;
        }

        public override void Release()
        {
            if (--refCount == 0)
            {
                unload();
                Delete();
                return;
            }
        }

        public void ApplyLods(LodRanges? src)
        {
            if (lods == null)
            {
                lodRange = -1.0f;
            }
            else if (archetype.is_loaded())
            {
                bool flag = archetype.get_class_type() == Archetype.AClassType.SHIP || archetype.get_class_type() == Archetype.AClassType.SOLAR;
                ApplyLodsTo(archetype.engineIndex, src, flag);
            }
        }

        public void ApplyLodsTo(int arch, LodRanges? src, bool flag)
        {
            if (lods == null)
            {
                lodRange = -1.0f;
            }
            else
            {
                lodRange = ArchLod_Apply(arch, lods, src, flag);
            }
        }

        public override void free_resources()
        {
            unload();
        }

        public virtual void unload()
        {
            if (materialsLoaded)
            {
                if (loader != null)
                {
                    SafeWaitForSingleObject(loader.handle, 60000);
                    loader.Delete();
                    loader = null;
                    activate();
                }

                foreach (ref MaterialLibEntry? lib in loadedLibs)
                {
                    MaterialLib_Release(ref lib);
                }
                loadedLibs.clear();

                materialsLoaded = false;
                active = false;
            }

            unload_hit_effects();
            hookedUp = false;
            lodsApplied = false;
        }

        public override bool read(INI_Reader ini)
        {
            if (ini.is_value("material_library"))
            {
                int id = !ini.is_value_empty(2) ? ini.get_value_int(2) : -1;
                materialLibs.push_back(new Archetype_Client.MaterialLibRef(new UniqueCacheString(ini.get_value_string()), id));
            }
            else if (ArchLod_ReadValue(ini, ref lods))
            {
            }
            else if (ini.is_value("distance_render"))
            {
                distanceRender = ini.get_value_float(0);
            }
            else if (ini.is_value("envmap_material"))
            {
                envmapMaterial = new UniqueCacheString(ini.get_value_string());
            }
            else if (ini.is_value("surface_hit_effects"))
            {
                ReadHitEffect(ini, surfaceHitEffects);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override bool read_lod(INI_Reader ini)
        {
            return ArchLod_ReadSection(ini, ref lods);
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            Archetype_Client.CliRoot? src = (Archetype_Client.CliRoot?)other;

            ArchLod_Copy(ref lods, src.lods);
            distanceRender = src.distanceRender;
            ApplyLods(null);
        }

        public bool LoadMaterials(bool preload)
        {
            if (!materialsLoaded)
            {
                materialsLoaded = true;

                foreach (Archetype_Client.MaterialLibRef @ref in materialLibs)
                {
                    MaterialLibEntry? lib = MaterialLib_Load(@ref.file, !preload, @ref.id);
                    if (lib != null)
                    {
                        loadedLibs.push_back(lib);
                    }
                }

                MaterialLibEntry? lib2 = MaterialLib_Load(archetype.archName, !preload, -1);
                if (lib2 != null)
                {
                    loadedLibs.push_back(lib2);
                }

                if (!preload)
                {
                    active = true;
                }
            }
            return true;
        }

        public bool InitMaterials(bool preload)
        {
            return LoadMaterials(preload);
        }

        public virtual void activate()
        {
            if (!active)
            {
                active = true;
                foreach (MaterialLibEntry? lib in loadedLibs)
                {
                    MaterialLib_Activate(lib);
                }
            }

            if (!hookedUp)
            {
                hookedUp = true;
                if (archetype.is_loaded())
                {
                    ShapeDB_HookUpMaterials(archetype.engineIndex);
                }
            }
        }

        public override void load(bool arg0)
        {
            if (!materialsLoaded && LoadMaterials(false))
            {
                activate();
            }

            if (!hitEffectsLoaded)
            {
                load_hit_effects(false);
            }

            if (!lodsApplied)
            {
                if (archetype.is_loaded())
                {
                    ApplyLods(null);
                }
                lodsApplied = true;
            }
        }

        public EffectArch? GetHitEffect(float hit)
        {
            return PickHitEffect(surfaceHitEffects, hit);
        }

        public virtual void load_hit_effects(bool param)
        {
            hitEffectsLoaded = true;
            foreach (Archetype_Client.HitEffect effect in surfaceHitEffects)
            {
                effect.Load(param);
            }
        }

        public virtual void unload_hit_effects()
        {
            if (hitEffectsLoaded)
            {
                foreach (Archetype_Client.HitEffect effect in surfaceHitEffects)
                {
                    effect.Unload();
                }
                hitEffectsLoaded = false;
            }
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliShip
    {
        public CliShip()
        {
            unknown54 = 0;
            cameraOffsetX = 0.0f;
            cameraOffsetY = 0.0f;
            cameraAngularAcceleration = 0.07f;
            cameraAngularSlerpMultiplier = 0.04f;
            cameraHorizontalTurnAngle = 0.2f;
            cameraVerticalTurnUpAngle = 0.2f;
            cameraVerticalTurnDownAngle = 0.2f;
            cameraTurnLookAheadSlerpAmount = 0.5f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("bay_doors_open_snd"))
            {
                bayDoorsOpenSnd = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("bay_doors_close_snd"))
            {
                bayDoorsCloseSnd = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("cockpit"))
            {
                cockpit = new UniqueCacheString(ini.get_value_string());
            }
            else if (ini.is_value("pilot_mesh"))
            {
                pilotMesh = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("camera_offset"))
            {
                cameraOffsetX = ini.get_value_float(0);
                cameraOffsetY = ini.get_value_float(1);
            }
            else if (ini.is_value("camera_angular_slerp_multiplier"))
            {
                cameraAngularSlerpMultiplier = ini.get_value_float(0);
            }
            else if (ini.is_value("camera_angular_acceleration"))
            {
                cameraAngularAcceleration = ini.get_value_float(0);
            }
            else if (ini.is_value("camera_horizontal_turn_angle"))
            {
                cameraHorizontalTurnAngle = ReadTurnAngle(ini);
            }
            else if (ini.is_value("camera_vertical_turn_up_angle"))
            {
                cameraVerticalTurnUpAngle = ReadTurnAngle(ini);
            }
            else if (ini.is_value("camera_vertical_turn_down_angle"))
            {
                cameraVerticalTurnDownAngle = ReadTurnAngle(ini);
            }
            else if (ini.is_value("camera_turn_look_ahead_slerp_amount"))
            {
                cameraTurnLookAheadSlerpAmount = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliShip? src = (Archetype_Client.CliShip?)other;
            bayDoorsOpenSnd = src.bayDoorsOpenSnd;
            bayDoorsCloseSnd = src.bayDoorsCloseSnd;
            cameraAngularSlerpMultiplier = src.cameraAngularSlerpMultiplier;
            cameraAngularAcceleration = src.cameraAngularAcceleration;
            cameraHorizontalTurnAngle = src.cameraHorizontalTurnAngle;
            cameraVerticalTurnUpAngle = src.cameraVerticalTurnUpAngle;
            cameraVerticalTurnDownAngle = src.cameraVerticalTurnDownAngle;
            cameraTurnLookAheadSlerpAmount = src.cameraTurnLookAheadSlerpAmount;
            cameraOffsetX = src.cameraOffsetX;
            cameraOffsetY = src.cameraOffsetY;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliSolar
    {
        public CliSolar()
        {
            shapeName = "DEFAULT_TEXTURE";
            idsInfo = 0;
            animatedTextures = false;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("shape_name"))
            {
                shapeName = ini.get_value_string();
            }
            else if (ini.is_value("infocard_ids") || ini.is_value("ids_info"))
            {
                idsInfo = ini.get_value_int(0);
            }
            else if (ini.is_value("open_sound"))
            {
                openSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("close_sound"))
            {
                closeSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("animated_textures"))
            {
                animatedTextures = ini.get_value_bool(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliSolar? src = (Archetype_Client.CliSolar?)other;
            openSound = src.openSound;
            closeSound = src.closeSound;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliProj
    {
        public CliProj()
        {
            constEffectDelay = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("const_effect_delay"))
            {
                constEffectDelay = ini.get_value_float(0);
            }
            else if (ini.is_value("const_effect"))
            {
                constEffect = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("one_shot_sound"))
            {
                oneShotSound = new ID_String(ini.get_value_string());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliProj? src = (Archetype_Client.CliProj?)other;
            constEffectDelay = src.constEffectDelay;
            constEffect = src.constEffect;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliMunition
    {
        public override void load(bool param)
        {
            bool loaded = materialsLoaded && hitEffectsLoaded;
            base.load(param);
            if (!loaded)
            {
                LoadHitEffects(param);
            }
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("munition_hit_effect"))
            {
                hitEffectIds.push_back(new ID_String(ini.get_value_string()).id);
            }
            else if (ini.is_value("HP_trail_parent"))
            {
                hpTrailParent = new CacheString(ini.get_value_string());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliMunition? src = (Archetype_Client.CliMunition?)other;
            hpTrailParent = src.hpTrailParent;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }

        public override void unload()
        {
            UnloadHitEffects();
            base.unload();
        }

        public EffectArch? GetHitEffect()
        {
            if (hitEffects.empty())
            {
                return null;
            }
            return hitEffects[(int)((ulong)hitEffects.size() * (ulong)CRuntime.rand() / (ulong)(CRuntime.RAND_MAX + 1))];
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliAsteroid
    {
        public CliAsteroid()
        {
        }

        public override bool read(INI_Reader ini)
        {
            return base.read(ini);
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliDynamicAsteroid
    {
        public CliDynamicAsteroid()
        {
            hasParticleEffect = false;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("particle_effect"))
            {
                particleEffect = ini.get_value_string();
                hasParticleEffect = true;
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliEQEngine
    {
        public CliEQEngine()
        {
            insideSoundCone = 0;
            outsideSoundCone = 360;
            outsideConeAttenuation = 0.0f;
            rumblePitchMin = 0;
            rumblePitchMax = 0;
            rumbleAttenMin = 0;
            rumbleAttenMax = 0;
            characterPitchMin = 0;
            characterPitchMax = 0;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("flame_effect"))
            {
                flameEffect = new ID_String(ini.get_value_string(0));
            }
            else if (ini.is_value("trail_effect"))
            {
                trailEffect = new ID_String(ini.get_value_string(0));
            }
            else if (ini.is_value("trail_effect_player"))
            {
                trailEffectPlayer = new ID_String(ini.get_value_string(0));
            }
            else if (ini.is_value("cruise_disrupt_effect"))
            {
                cruiseDisruptEffect = new ID_String(ini.get_value_string(0));
            }
            else if (ini.is_value("inside_sound_cone"))
            {
                insideSoundCone = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("outside_sound_cone"))
            {
                outsideSoundCone = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("outside_cone_attenuation"))
            {
                outsideConeAttenuation = ini.get_value_float(0);
            }
            else if (ini.is_value("rumble_sound"))
            {
                rumbleSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("rumble_pitch_range"))
            {
                ReadRange(ini, ref rumblePitchMin, ref rumblePitchMax, "rumble_pitch_range out of order!");
            }
            else if (ini.is_value("rumble_atten_range"))
            {
                ReadRange(ini, ref rumbleAttenMin, ref rumbleAttenMax, "rumble_atten_range out of order!");
            }
            else if (ini.is_value("character_start_sound"))
            {
                characterStartSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("character_loop_sound"))
            {
                characterLoopSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("character_pitch_range"))
            {
                ReadRange(ini, ref characterPitchMin, ref characterPitchMax, "character_pitch_range out of order!");
            }
            else if (ini.is_value("cruise_start_sound"))
            {
                cruiseStartSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("cruise_loop_sound"))
            {
                cruiseLoopSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("cruise_stop_sound"))
            {
                cruiseStopSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("cruise_disrupt_sound"))
            {
                cruiseDisruptSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("cruise_backfire_sound"))
            {
                cruiseBackfireSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("engine_kill_sound"))
            {
                engineKillSound = new ID_String(ini.get_value_string());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliEQEngine? src = (Archetype_Client.CliEQEngine?)other;
            rumblePitchMin = src.rumblePitchMin;
            rumblePitchMax = src.rumblePitchMax;
            rumbleAttenMin = src.rumbleAttenMin;
            rumbleAttenMax = src.rumbleAttenMax;
            characterPitchMin = src.characterPitchMin;
            characterPitchMax = src.characterPitchMax;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliEQShieldGenerator
    {
        public CliEQShieldGenerator()
        {
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("shield_collapse_particle"))
            {
                shieldCollapseParticle = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("shield_collapse_sound"))
            {
                shieldCollapseSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("shield_rebuilt_sound"))
            {
                shieldRebuiltSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("shield_hit_effects"))
            {
                ReadHitEffect(ini, shieldHitEffects);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliEQShieldGenerator? src = (Archetype_Client.CliEQShieldGenerator?)other;
            shieldCollapseParticle = src.shieldCollapseParticle;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }

        public new EffectArch? GetHitEffect(float hit)
        {
            return PickHitEffect(shieldHitEffects, hit);
        }

        public override void load_hit_effects(bool param)
        {
            base.load_hit_effects(param);
            foreach (Archetype_Client.HitEffect effect in shieldHitEffects)
            {
                effect.Load(param);
            }
        }

        public override void unload_hit_effects()
        {
            base.unload_hit_effects();
            foreach (Archetype_Client.HitEffect effect in shieldHitEffects)
            {
                effect.Unload();
            }
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliEQThruster
    {
        public CliEQThruster()
        {
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("particles"))
            {
                particles = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("hp_particles"))
            {
                hpParticles = new CacheString(ini.get_value_string());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliEQThruster? src = (Archetype_Client.CliEQThruster?)other;
            particles = src.particles;
            hpParticles = src.hpParticles;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliEQLauncher
    {
        public CliEQLauncher()
        {
            flashRadius = 4.0f;
        }

        public override void load(bool param)
        {
            bool loaded = materialsLoaded && hitEffectsLoaded;
            base.load(param);
            if (!loaded)
            {
                Archetype.Launcher? launcher = (Archetype.Launcher?)archetype;
                if (!launcher.projectileArchID.IsEmpty())
                {
                    Archetype.Equipment? projectile = Archetype.GetEquipment(launcher.projectileArchID.get_id());
                    if (projectile != null)
                    {
                        projectile.cliObj.load(param);
                    }
                }
            }
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("flash_radius"))
            {
                flashRadius = ini.get_value_float(0);
            }
            else if (ini.is_value("light_anim"))
            {
                lightAnim = ini.get_value_string();
            }
            else if (ini.is_value("flash_particle_name"))
            {
                flashParticleName = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("dry_fire_sound"))
            {
                dryFireSound = new ID_String(ini.get_value_string());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliEQLauncher? src = (Archetype_Client.CliEQLauncher?)other;
            flashRadius = src.flashRadius;
            lightAnim = src.lightAnim;
            flashParticleName = src.flashParticleName;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliEQGun
    {
        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("turret_sound"))
            {
                turretSound = new ID_String(ini.get_value_string());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliEQLight
    {
        public CliEQLight()
        {
            color = new Vector(0.0f, 0.0f, 0.0f);
            glowColor = new Vector(0.0f, 0.0f, 0.0f);
            minColor = new Vector(0.0f, 0.0f, 0.0f);
            bulbSize = 1.0f;
            glowSize = 1.0f;
            avgDelay = 0.0f;
            blinkDuration = 0.3f;
            intensity = 0.0f;
            flareConeMin = -1.0f;
            flareConeMax = -1.0f;
            lightsourceCone = 180.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("color"))
            {
                color = ini.get_vector() / 255.0f;
                if (glowColor.X == 0.0f && glowColor.Y == 0.0f && glowColor.Z == 0.0f)
                {
                    glowColor = color;
                }
            }
            else if (ini.is_value("glow_color"))
            {
                glowColor = ini.get_vector() / 255.0f;
            }
            else if (ini.is_value("min_color"))
            {
                minColor = ini.get_vector() / 255.0f;
            }
            else if (ini.is_value("avg_delay"))
            {
                avgDelay = ini.get_value_float(0);
            }
            else if (ini.is_value("intensity"))
            {
                intensity = ini.get_value_float(0);
            }
            else if (ini.is_value("bulb_size"))
            {
                bulbSize = ini.get_value_float(0);
            }
            else if (ini.is_value("glow_size"))
            {
                glowSize = ini.get_value_float(0);
            }
            else if (ini.is_value("blink_duration"))
            {
                blinkDuration = ini.get_value_float(0);
            }
            else if (ini.is_value("flare_cone"))
            {
                float inner = ini.get_value_float(0);
                float outer = ini.get_value_float(1);
                flareConeMin = (float)global::System.Math.Cos((double)(outer * MathConstants.DegreesToRadians));
                flareConeMax = (float)global::System.Math.Cos((double)(inner * MathConstants.DegreesToRadians));
            }
            else if (ini.is_value("lightsource_cone"))
            {
                lightsourceCone = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliEQLight? src = (Archetype_Client.CliEQLight?)other;
            color = src.color;
            glowColor = src.glowColor;
            minColor = src.minColor;
            avgDelay = src.avgDelay;
            intensity = src.intensity;
            bulbSize = src.bulbSize;
            glowSize = src.glowSize;
            blinkDuration = src.blinkDuration;
            flareConeMin = src.flareConeMin;
            flareConeMax = src.flareConeMax;
            lightsourceCone = src.lightsourceCone;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliEQTractor
    {
        public CliEQTractor()
        {
            color[0] = color[1] = color[2] = 255;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("color"))
            {
                for (uint i = 0; i < 3; i++)
                {
                    color[i] = (byte)FloatToInt(ini.get_value_float(i));
                }
            }
            else if (ini.is_value("operating_effect"))
            {
                operatingEffect = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("tractor_complete_snd"))
            {
                tractorCompleteSnd = new ID_String(ini.get_value_string());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliEQTractor? src = (Archetype_Client.CliEQTractor?)other;
            for (int i = 0; i < 3; i++)
            {
                color[i] = src.color[i];
            }
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliEQAttachedFX
    {
        public CliEQAttachedFX()
        {
            useThrottle = false;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("particles"))
            {
                particles = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("use_throttle"))
            {
                useThrottle = ini.get_value_bool(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliEQAttachedFX? src = (Archetype_Client.CliEQAttachedFX?)other;
            particles = src.particles;
            useThrottle = src.useThrottle;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliEQInternalFX
    {
        public CliEQInternalFX()
        {
            insideSoundCone = 360.0f;
            outsideSoundCone = 360.0f;
            outsideConeAttenuation = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("use_sound"))
            {
                useSound = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("inside_sound_cone"))
            {
                insideSoundCone = ini.get_value_float(0);
            }
            else if (ini.is_value("outside_sound_cone"))
            {
                outsideSoundCone = ini.get_value_float(0);
            }
            else if (ini.is_value("outside_cone_attenuation"))
            {
                outsideConeAttenuation = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliEQInternalFX? src = (Archetype_Client.CliEQInternalFX?)other;
            useSound = src.useSound;
            insideSoundCone = src.insideSoundCone;
            outsideSoundCone = src.outsideSoundCone;
            outsideConeAttenuation = src.outsideConeAttenuation;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliEQTradeLane
    {
        public CliEQTradeLane()
        {
            secsBeforeEnter = 1.0f;
            secsBeforeExit = 1.0f;
            secsBeforeSplash = 1.0f;
            activationStart = 600.0f;
            activationEnd = 300.0f;
            spinAccel = 25.0f;
            spinMax = 50.0f;
            effectRefs = 0;
        }

        private static readonly (string name, global::System.Action<Archetype_Client.CliEQTradeLane, ID_String> member)[] read_effectKeys =
        [
            ("tl_player_enter", (self, value) => self.tlPlayerEnter = value),
            ("tl_player_travel", (self, value) => self.tlPlayerTravel = value),
            ("tl_player_splash", (self, value) => self.tlPlayerSplash = value),
            ("tl_player_exit", (self, value) => self.tlPlayerExit = value),
            ("tl_player_disrupt", (self, value) => self.tlPlayerDisrupt = value),
            ("tl_ship_enter", (self, value) => self.tlShipEnter = value),
            ("tl_ship_travel", (self, value) => self.tlShipTravel = value),
            ("tl_ship_splash", (self, value) => self.tlShipSplash = value),
            ("tl_ship_exit", (self, value) => self.tlShipExit = value),
            ("tl_ship_disrupt", (self, value) => self.tlShipDisrupt = value),
            ("tl_ring_active", (self, value) => self.tlRingActive = value),
            ("tl_ring_shield", (self, value) => self.tlRingShield = value),
            ("tl_ring_tube", (self, value) => self.tlRingTube = value),
            ("tl_ring_active_start", (self, value) => self.tlRingActiveStart = value),
            ("tl_ring_active_loop", (self, value) => self.tlRingActiveLoop = value),
            ("tl_ring_active_end", (self, value) => self.tlRingActiveEnd = value),
        ];

        private static readonly (string name, global::System.Action<Archetype_Client.CliEQTradeLane, float> member)[] read_floatKeys =
        [
            ("secs_before_enter", (self, value) => self.secsBeforeEnter = value),
            ("secs_before_exit", (self, value) => self.secsBeforeExit = value),
            ("secs_before_splash", (self, value) => self.secsBeforeSplash = value),
            ("activation_start", (self, value) => self.activationStart = value),
            ("activation_end", (self, value) => self.activationEnd = value),
            ("spin_max", (self, value) => self.spinMax = value),
            ("spin_accel", (self, value) => self.spinAccel = value),
        ];

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
                return true;
            }
            foreach ((string name, global::System.Action<Archetype_Client.CliEQTradeLane, ID_String> member) key in read_effectKeys)
            {
                if (ini.is_value(key.name))
                {
                    key.member(this, new ID_String(ini.get_value_string()));
                    return true;
                }
            }
            foreach ((string name, global::System.Action<Archetype_Client.CliEQTradeLane, float> member) key in read_floatKeys)
            {
                if (ini.is_value(key.name))
                {
                    key.member(this, ini.get_value_float(0));
                    return true;
                }
            }
            return false;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            Archetype_Client.CliEQTradeLane? src = (Archetype_Client.CliEQTradeLane?)other;
            if (src == null)
            {
                return;
            }

            base.redefine(other);

            static void take(ref float value, float other_value, string name)
            {
                if (other_value != value)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %f: '%s' changed to %f.", "Lancer/cmn/CliArch.cpp", 1277, value, name,
                        other_value);
                    value = other_value;
                }
            }
            take(ref spinMax, src.spinMax, "spin_max");
            take(ref spinAccel, src.spinAccel, "spin_accel");
            take(ref secsBeforeEnter, src.secsBeforeEnter, "secs_before_enter");
            take(ref secsBeforeSplash, src.secsBeforeSplash, "secs_before_splash");
            take(ref secsBeforeExit, src.secsBeforeExit, "secs_before_exit");
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }

        public int load_effects()
        {
            if (effectRefs == 0)
            {
                ID_String[] player = [tlPlayerEnter, tlPlayerTravel, tlPlayerSplash, tlPlayerExit, tlPlayerDisrupt];
                ID_String[] ship = [tlShipEnter, tlShipTravel, tlShipSplash, tlShipExit, tlShipDisrupt];
                for (int i = 0; i < 5; i++)
                {
                    effects[i] = EffectArch_Find(player[i].id);
                    if (effects[i] == null)
                    {
                        effects[i] = EffectArch_Find(ship[i].id);
                    }
                    if (effects[i] != null)
                    {
                        effects[i].AddRef(false);
                    }
                }
            }
            return ++effectRefs;
        }

        public int unload_effects()
        {
            if (--effectRefs == 0)
            {
                foreach (ref EffectArch? effect in new global::System.Span<EffectArch?>(effects))
                {
                    if (effect != null)
                    {
                        effect.Release();
                        effect = null;
                    }
                }
            }
            return effectRefs;
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliEQRepairDroid
    {
        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("active_effect"))
            {
                activeEffect = new ID_String(ini.get_value_string());
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.ICliObj? other)
        {
            base.redefine(other);

            Archetype_Client.CliEQRepairDroid? src = (Archetype_Client.CliEQRepairDroid?)other;
            activeEffect = src.activeEffect;
        }

        public override void copy(Archetype.ICliObj? other)
        {
            CopyArchetype(this, other);
        }
    }
}

public static partial class Archetype_Client
{
    public partial class CliFactory
    {
        public override int create(Archetype.AClassType type, ref Archetype.ICliObj? obj)
        {
            switch (type)
            {
                case Archetype.AClassType.SHIP:
                    obj = CreateCliObj<Archetype_Client.CliShip>();
                    break;
                case Archetype.AClassType.SOLAR:
                    obj = CreateCliObj<Archetype_Client.CliSolar>();
                    break;
                case Archetype.AClassType.MUNITION:
                    obj = CreateCliObj<Archetype_Client.CliMunition>();
                    break;
                case Archetype.AClassType.MINE:
                case Archetype.AClassType.COUNTER_MEASURE:
                    obj = CreateCliObj<Archetype_Client.CliProj>();
                    break;
                case Archetype.AClassType.ASTEROID:
                    obj = CreateCliObj<Archetype_Client.CliAsteroid>();
                    break;
                case Archetype.AClassType.DYNAMIC_ASTEROID:
                    obj = CreateCliObj<Archetype_Client.CliDynamicAsteroid>();
                    break;
                case Archetype.AClassType.ENGINE:
                    obj = CreateCliObj<Archetype_Client.CliEQEngine>();
                    break;
                case Archetype.AClassType.SHIELD:
                    obj = CreateCliObj<Archetype_Client.CliEQShield>();
                    break;
                case Archetype.AClassType.SHIELD_GENERATOR:
                    obj = CreateCliObj<Archetype_Client.CliEQShieldGenerator>();
                    break;
                case Archetype.AClassType.GUN:
                    obj = CreateCliObj<Archetype_Client.CliEQGun>();
                    break;
                case Archetype.AClassType.MINE_DROPPER:
                case Archetype.AClassType.COUNTER_MEASURE_DROPPER:
                    obj = CreateCliObj<Archetype_Client.CliEQLauncher>();
                    break;
                case Archetype.AClassType.LIGHT:
                    obj = CreateCliObj<Archetype_Client.CliEQLight>();
                    break;
                case Archetype.AClassType.THRUSTER:
                    obj = CreateCliObj<Archetype_Client.CliEQThruster>();
                    break;
                case Archetype.AClassType.TRACTOR:
                    obj = CreateCliObj<Archetype_Client.CliEQTractor>();
                    break;
                case Archetype.AClassType.ATTACHED_FX_EQUIP:
                    obj = CreateCliObj<Archetype_Client.CliEQAttachedFX>();
                    break;
                case Archetype.AClassType.INTERNAL_FX_EQUIP:
                    obj = CreateCliObj<Archetype_Client.CliEQInternalFX>();
                    break;
                case Archetype.AClassType.TRADE_LANE_EQUIP:
                    obj = CreateCliObj<Archetype_Client.CliEQTradeLane>();
                    break;
                case Archetype.AClassType.REPAIR_DROID:
                    obj = CreateCliObj<Archetype_Client.CliEQRepairDroid>();
                    break;
                default:
                    obj = CreateCliObj<Archetype_Client.CliRoot>();
                    break;
            }
            return 0;
        }
    }
}

public static partial class Globals
{
    public partial class CensusCliArchetypes_Kind
    {
        public string? name;
        public global::System.Action<Archetype.ArchEnumerator?>? enumerate;
    }

    public static void CensusCliArchetypes(CensusWriter census)
    {
        census.section("client.cli_archetype");
        CensusCliArchetypes_Kind[] KINDS =
        [
            new CensusCliArchetypes_Kind { name = "simple", enumerate = Archetype.EnumSimples },
            new CensusCliArchetypes_Kind { name = "equipment", enumerate = Archetype.EnumEquipment },
            new CensusCliArchetypes_Kind { name = "ship", enumerate = Archetype.EnumShips },
            new CensusCliArchetypes_Kind { name = "solar", enumerate = Archetype.EnumSolars },
            new CensusCliArchetypes_Kind { name = "asteroid", enumerate = Archetype.EnumAsteroids },
            new CensusCliArchetypes_Kind { name = "dynamic_asteroid", enumerate = Archetype.EnumDynamicAsteroids },
        ];

        foreach (CensusCliArchetypes_Kind kind in KINDS)
        {
            int count = 0;
            ForEachArchetype(kind.enumerate, (Archetype.Root arch) =>
            {
                count++;
                using CensusScope scope = new(census, "cli_archetype.%s 0x%08x", kind.name, arch.get_id());
                Archetype_Client.CliRoot? root = (Archetype_Client.CliRoot?)arch.cliObj;
                census.flag("has_cli_obj", root != null);
                if (root != null)
                {
                    WriteCliObject(census, root);
                }
            });

            using CensusScope scope2 = new(census, "cli_archetype.%s", kind.name);
            census.integer("count", count);
        }
    }
}

internal static partial class CliArch_cpp
{
    internal static void ReadHitEffect(INI_Reader ini, StdVector<Archetype_Client.HitEffect> effects)
    {
        float threshold = ini.get_value_float(0);
        effects.push_back(new Archetype_Client.HitEffect());
        Archetype_Client.HitEffect effect = effects.back();
        effect.threshold = threshold;
        for (uint i = 1; !ini.is_value_empty(i); i++)
        {
            effect.ids.push_back(new ID_String(ini.get_value_string(i)).id);
        }
    }

    internal static EffectArch? PickHitEffect(StdVector<Archetype_Client.HitEffect> effects, float hit)
    {
        if (effects.empty())
        {
            return null;
        }

        for (int i = 0; i < effects.size(); i++)
        {
            if (hit < effects[i].threshold)
            {
                return i != 0 ? effects[i - 1].Pick() : null;
            }
        }
        return effects.back().Pick();
    }

    internal static float ReadTurnAngle(INI_Reader ini)
    {
        float angle = ini.get_value_float(0);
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

    internal static void ReadRange(INI_Reader ini, ref int low, ref int high, string? message)
    {
        low = ini.get_value_int(0);
        high = ini.get_value_int(1);
        if (low > high)
        {
            ini.log_link(message);
            high = low;
        }
    }

    internal static void WriteHitEffects(CensusWriter census, string? key, StdVector<Archetype_Client.HitEffect> effects)
    {
        using CensusScope scope = new(census, "%s", key);
        census.integer("count", effects.size());
        for (int i = 0; i < effects.size(); i++)
        {
            using CensusScope element = new(census, "[%u]", (uint)i);
            census.real("threshold", effects[i].threshold);
            census.integer("effect.count", effects[i].ids.size());
            for (int j = 0; j < effects[i].ids.size(); j++)
            {
                string name = Text.Fit(CFormat.Sprintf("effect[%u]", (uint)j), 31);
                census.hex(name, effects[i].ids[j]);
            }
        }
    }

    internal static void WriteCliRoot(CensusWriter census, Archetype_Client.CliRoot root)
    {
        int index = 0;
        for (LodRanges? lod = root.lods; lod != null; lod = lod.next)
        {
            using CensusScope scope = new(census, "lod[%d]", index++);
            census.hex("obj", lod.crc);
            census.integer("min_spec_lod", lod.minSpecLod);
            for (int i = 0; i <= MAX_LODS; i++)
            {
                string name = Text.Fit(CFormat.Sprintf("range[%d]", i), 31);
                census.real(name, lod.ranges[i]);
            }
        }
        census.integer("lod.count", index);
        census.real("distance_render", root.distanceRender);
        census.text("envmap_material", root.envmapMaterial.value);
        census.integer("material_library.count", root.materialLibs.size());
        for (int i = 0; i < root.materialLibs.size(); i++)
        {
            using CensusScope scope = new(census, "material_library[%u]", (uint)i);
            census.text("file", root.materialLibs[i].file.value);
            census.integer("id", root.materialLibs[i].id);
        }
        WriteHitEffects(census, "surface_hit_effects", root.surfaceHitEffects);
    }

    internal static void WriteCliObject(CensusWriter census, Archetype_Client.CliRoot root)
    {
        WriteCliRoot(census, root);

        if (root is Archetype_Client.CliShip ship)
        {
            census.text("type", "ship");
            census.hex("bay_doors_open_snd", ship.bayDoorsOpenSnd.id);
            census.hex("bay_doors_close_snd", ship.bayDoorsCloseSnd.id);
            census.text("cockpit", ship.cockpit.value);
            census.hex("pilot_mesh", ship.pilotMesh.id);
            census.real("camera_offset.x", ship.cameraOffsetX);
            census.real("camera_offset.y", ship.cameraOffsetY);
            census.real("camera_angular_acceleration", ship.cameraAngularAcceleration);
            census.real("camera_angular_slerp_multiplier", ship.cameraAngularSlerpMultiplier);
            census.real("camera_horizontal_turn_angle", ship.cameraHorizontalTurnAngle);
            census.real("camera_vertical_turn_up_angle", ship.cameraVerticalTurnUpAngle);
            census.real("camera_vertical_turn_down_angle", ship.cameraVerticalTurnDownAngle);
            census.real("camera_turn_look_ahead_slerp_amount", ship.cameraTurnLookAheadSlerpAmount);
        }
        else if (root is Archetype_Client.CliSolar solar)
        {
            census.text("type", "solar");
            census.hex("open_sound", solar.openSound.id);
            census.hex("close_sound", solar.closeSound.id);
            census.text("shape_name", solar.shapeName);
            census.integer("ids_info", solar.idsInfo);
            census.flag("animated_textures", solar.animatedTextures);
        }
        else if (root is Archetype_Client.CliProj projectile)
        {
            census.text("type", (root as Archetype_Client.CliMunition) != null ? "munition" : "projectile");
            census.real("const_effect_delay", projectile.constEffectDelay);
            census.hex("const_effect", projectile.constEffect.id);
            census.hex("one_shot_sound", projectile.oneShotSound.id);
            if (root is Archetype_Client.CliMunition munition)
            {
                census.text("hp_trail_parent", munition.hpTrailParent.value);
                census.integer("munition_hit_effect.count", munition.hitEffectIds.size());
                for (int i = 0; i < munition.hitEffectIds.size(); i++)
                {
                    string name = Text.Fit(CFormat.Sprintf("munition_hit_effect[%u]", (uint)i), 47);
                    census.hex(name, munition.hitEffectIds[i]);
                }
            }
        }
        else if ((root as Archetype_Client.CliAsteroid) != null)
        {
            census.text("type", "asteroid");
        }
        else if (root is Archetype_Client.CliDynamicAsteroid asteroid)
        {
            census.text("type", "dynamic_asteroid");
            census.hex("particle_effect", asteroid.particleEffect.id);
            census.flag("has_particle_effect", asteroid.hasParticleEffect);
        }
        else if (root is Archetype_Client.CliEQEngine engine)
        {
            census.text("type", "engine");
            census.integer("inside_sound_cone", engine.insideSoundCone);
            census.integer("outside_sound_cone", engine.outsideSoundCone);
            census.real("outside_cone_attenuation", engine.outsideConeAttenuation);
            census.hex("rumble_sound", engine.rumbleSound.id);
            census.integer("rumble_pitch_range.min", engine.rumblePitchMin);
            census.integer("rumble_pitch_range.max", engine.rumblePitchMax);
            census.integer("rumble_atten_range.min", engine.rumbleAttenMin);
            census.integer("rumble_atten_range.max", engine.rumbleAttenMax);
            census.hex("character_start_sound", engine.characterStartSound.id);
            census.hex("character_loop_sound", engine.characterLoopSound.id);
            census.integer("character_pitch_range.min", engine.characterPitchMin);
            census.integer("character_pitch_range.max", engine.characterPitchMax);
            census.hex("engine_kill_sound", engine.engineKillSound.id);
            census.hex("cruise_start_sound", engine.cruiseStartSound.id);
            census.hex("cruise_loop_sound", engine.cruiseLoopSound.id);
            census.hex("cruise_stop_sound", engine.cruiseStopSound.id);
            census.hex("cruise_disrupt_sound", engine.cruiseDisruptSound.id);
            census.hex("cruise_backfire_sound", engine.cruiseBackfireSound.id);
            census.hex("flame_effect", engine.flameEffect.id);
            census.hex("trail_effect", engine.trailEffect.id);
            census.hex("trail_effect_player", engine.trailEffectPlayer.id);
            census.hex("cruise_disrupt_effect", engine.cruiseDisruptEffect.id);
        }
        else if (root is Archetype_Client.CliEQShieldGenerator shield)
        {
            census.text("type", "shield_generator");
            census.hex("shield_collapse_particle", shield.shieldCollapseParticle.id);
            census.hex("shield_collapse_sound", shield.shieldCollapseSound.id);
            census.hex("shield_rebuilt_sound", shield.shieldRebuiltSound.id);
            WriteHitEffects(census, "shield_hit_effects", shield.shieldHitEffects);
        }
        else if (root is Archetype_Client.CliEQThruster thruster)
        {
            census.text("type", "thruster");
            census.hex("particles", thruster.particles.id);
            census.text("hp_particles", thruster.hpParticles.value);
        }
        else if (root is Archetype_Client.CliEQLauncher launcher)
        {
            Archetype_Client.CliEQGun? gun = root as Archetype_Client.CliEQGun;
            census.text("type", gun != null ? "gun" : "launcher");
            census.hex("flash_particle_name", launcher.flashParticleName.id);
            census.real("flash_radius", launcher.flashRadius);
            census.text("light_anim", launcher.lightAnim);
            census.hex("dry_fire_sound", launcher.dryFireSound.id);
            if (gun != null)
            {
                census.hex("turret_sound", gun.turretSound.id);
            }
        }
        else if (root is Archetype_Client.CliEQLight light)
        {
            census.text("type", "light");
            census.vector("color", light.color);
            census.vector("glow_color", light.glowColor);
            census.vector("min_color", light.minColor);
            census.real("bulb_size", light.bulbSize);
            census.real("glow_size", light.glowSize);
            census.real("avg_delay", light.avgDelay);
            census.real("blink_duration", light.blinkDuration);
            census.real("intensity", light.intensity);
            census.real("flare_cone.min", light.flareConeMin);
            census.real("flare_cone.max", light.flareConeMax);
            census.real("lightsource_cone", light.lightsourceCone);
        }
        else if (root is Archetype_Client.CliEQTractor tractor)
        {
            census.text("type", "tractor");
            census.integer("color.r", tractor.color[0]);
            census.integer("color.g", tractor.color[1]);
            census.integer("color.b", tractor.color[2]);
            census.hex("operating_effect", tractor.operatingEffect.id);
            census.hex("tractor_complete_snd", tractor.tractorCompleteSnd.id);
        }
        else if (root is Archetype_Client.CliEQAttachedFX attached)
        {
            census.text("type", "attached_fx");
            census.hex("particles", attached.particles.id);
            census.flag("use_throttle", attached.useThrottle);
        }
        else if (root is Archetype_Client.CliEQInternalFX @internal)
        {
            census.text("type", "internal_fx");
            census.hex("use_sound", @internal.useSound.id);
            census.real("inside_sound_cone", @internal.insideSoundCone);
            census.real("outside_sound_cone", @internal.outsideSoundCone);
            census.real("outside_cone_attenuation", @internal.outsideConeAttenuation);
        }
        else if (root is Archetype_Client.CliEQTradeLane lane)
        {
            census.text("type", "trade_lane");
            ID_String[] ids =
            [
                lane.tlPlayerEnter, lane.tlPlayerTravel, lane.tlPlayerSplash, lane.tlPlayerExit,
                lane.tlPlayerDisrupt, lane.tlShipEnter, lane.tlShipTravel, lane.tlShipSplash, lane.tlShipExit,
                lane.tlShipDisrupt, lane.tlRingActive, lane.tlRingShield, lane.tlRingTube,
                lane.tlRingActiveStart, lane.tlRingActiveLoop, lane.tlRingActiveEnd
            ];
            string[] names =
            [
                "tl_player_enter", "tl_player_travel", "tl_player_splash", "tl_player_exit", "tl_player_disrupt",
                "tl_ship_enter", "tl_ship_travel", "tl_ship_splash", "tl_ship_exit", "tl_ship_disrupt", "tl_ring_active",
                "tl_ring_shield", "tl_ring_tube", "tl_ring_active_start", "tl_ring_active_loop", "tl_ring_active_end"
            ];
            for (int i = 0; i < ids.Length; i++)
            {
                census.hex(names[i], ids[i].id);
            }
            census.real("secs_before_enter", lane.secsBeforeEnter);
            census.real("secs_before_exit", lane.secsBeforeExit);
            census.real("secs_before_splash", lane.secsBeforeSplash);
            census.real("activation_start", lane.activationStart);
            census.real("activation_end", lane.activationEnd);
            census.real("spin_accel", lane.spinAccel);
            census.real("spin_max", lane.spinMax);
        }
        else if (root is Archetype_Client.CliEQRepairDroid droid)
        {
            census.text("type", "repair_droid");
            census.hex("active_effect", droid.activeEffect.id);
        }
        else if ((root as Archetype_Client.CliEQShield) != null)
        {
            census.text("type", "shield");
        }
        else
        {
            census.text("type", "root");
        }
    }

    public partial class ForEachArchetype_Enumerator : Archetype.ArchEnumerator
    {
        public ForEachArchetype_Enumerator(global::System.Action<Archetype.Root> function)
        {
            this.function = function;
        }

        public bool enumerate(Archetype.Root? arch)
        {
            function(arch);
            return true;
        }

        public global::System.Action<Archetype.Root> function;
    }

    internal static void ForEachArchetype(global::System.Action<Archetype.ArchEnumerator?>? enumerate, global::System.Action<Archetype.Root> function)
    {
        ForEachArchetype_Enumerator enumerator = new(function);
        enumerate(enumerator);
    }
}
