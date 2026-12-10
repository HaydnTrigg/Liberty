
namespace Liberty.Client;

public static partial class Archetype_Client
{
    public partial class HitEffect : IClone<Archetype_Client.HitEffect>
    {
        public float threshold;
        public StdVector<uint> ids = new();
        public StdVector<EffectArch?> effects = new();

        public Archetype_Client.HitEffect Clone()
        {
            return new Archetype_Client.HitEffect { threshold = threshold, ids = ids.Clone(), effects = effects.Clone() };
        }
    }

    public partial class MaterialLibRef : IClone<Archetype_Client.MaterialLibRef>
    {
        public MaterialLibRef(in UniqueCacheString file, int id)
        {
            this.file = file;
            this.id = id;
        }

        public UniqueCacheString file = new();
        public int id;

        public Archetype_Client.MaterialLibRef Clone()
        {
            return new Archetype_Client.MaterialLibRef(file, id);
        }
    }

    public abstract partial class CliLoadThread
    {
        public abstract void run();

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public int unknown04;
        public object? handle;
    }

    public partial class CliRoot : Archetype.ICliObj
    {
        public LodRanges? lods;
        public float distanceRender;
        public float lodRange;
        public CacheString envmapMaterial = new();
        public Archetype.Root? archetype;
        public int refCount;
        public Archetype_Client.CliLoadThread? loader;
        public StdVector<Archetype_Client.MaterialLibRef> materialLibs = new();
        public StdVector<MaterialLibEntry?> loadedLibs = new();
        public StdVector<Archetype_Client.HitEffect> surfaceHitEffects = new(() => new Archetype_Client.HitEffect());
        public bool materialsLoaded;
        public bool active;
        public bool hookedUp;
        public bool hitEffectsLoaded;
        public bool lodsApplied;

        public void CopyFrom(Archetype_Client.CliRoot other)
        {
            lods = other.lods;
            distanceRender = other.distanceRender;
            lodRange = other.lodRange;
            envmapMaterial = other.envmapMaterial;
            archetype = other.archetype;
            refCount = other.refCount;
            loader = other.loader;
            materialLibs.CopyFromDeep(other.materialLibs);
            loadedLibs.CopyFrom(other.loadedLibs);
            surfaceHitEffects.CopyFromDeep(other.surfaceHitEffects);
            materialsLoaded = other.materialsLoaded;
            active = other.active;
            hookedUp = other.hookedUp;
            hitEffectsLoaded = other.hitEffectsLoaded;
            lodsApplied = other.lodsApplied;
        }
    }

    public partial class CliShip : Archetype_Client.CliRoot
    {
        public int unknown54;
        public ID_String bayDoorsOpenSnd = new();
        public ID_String bayDoorsCloseSnd = new();
        public CacheString cockpit = new();
        public ID_String pilotMesh = new();
        public float cameraOffsetX;
        public float cameraOffsetY;
        public float cameraAngularAcceleration;
        public float cameraAngularSlerpMultiplier;
        public float cameraHorizontalTurnAngle;
        public float cameraVerticalTurnUpAngle;
        public float cameraVerticalTurnDownAngle;
        public float cameraTurnLookAheadSlerpAmount;

        public void CopyFrom(Archetype_Client.CliShip other)
        {
            base.CopyFrom(other);
            unknown54 = other.unknown54;
            bayDoorsOpenSnd = other.bayDoorsOpenSnd;
            bayDoorsCloseSnd = other.bayDoorsCloseSnd;
            cockpit = other.cockpit;
            pilotMesh = other.pilotMesh;
            cameraOffsetX = other.cameraOffsetX;
            cameraOffsetY = other.cameraOffsetY;
            cameraAngularAcceleration = other.cameraAngularAcceleration;
            cameraAngularSlerpMultiplier = other.cameraAngularSlerpMultiplier;
            cameraHorizontalTurnAngle = other.cameraHorizontalTurnAngle;
            cameraVerticalTurnUpAngle = other.cameraVerticalTurnUpAngle;
            cameraVerticalTurnDownAngle = other.cameraVerticalTurnDownAngle;
            cameraTurnLookAheadSlerpAmount = other.cameraTurnLookAheadSlerpAmount;
        }
    }

    public partial class CliSolar : Archetype_Client.CliRoot
    {
        public ID_String openSound = new();
        public ID_String closeSound = new();
        public string shapeName { get; set => field = Text.Fit(value, 31); } = "";
        public int idsInfo;
        public bool animatedTextures;

        public void CopyFrom(Archetype_Client.CliSolar other)
        {
            base.CopyFrom(other);
            openSound = other.openSound;
            closeSound = other.closeSound;
            shapeName = other.shapeName;
            idsInfo = other.idsInfo;
            animatedTextures = other.animatedTextures;
        }
    }

    public partial class CliProj : Archetype_Client.CliRoot
    {
        public float constEffectDelay;
        public ID_String constEffect = new();
        public ID_String oneShotSound = new();

        public void CopyFrom(Archetype_Client.CliProj other)
        {
            base.CopyFrom(other);
            constEffectDelay = other.constEffectDelay;
            constEffect = other.constEffect;
            oneShotSound = other.oneShotSound;
        }
    }

    public partial class CliMunition : Archetype_Client.CliProj
    {
        public void LoadHitEffects(bool param)
        {
            if (!hitEffects.empty())
            {
                UnloadHitEffects();
            }

            hitEffects.reserve(hitEffectIds.size());
            foreach (uint id in hitEffectIds)
            {
                EffectArch? effect = EffectArch_Find(id);
                if (effect != null)
                {
                    effect.AddRef(param);
                    hitEffects.push_back(effect);
                }
            }
        }

        public void UnloadHitEffects()
        {
            foreach (EffectArch? effect in hitEffects)
            {
                effect.Release();
            }
            hitEffects.clear();
        }

        public CacheString hpTrailParent = new();
        public StdVector<uint> hitEffectIds = new();
        public StdVector<EffectArch?> hitEffects = new();

        public void CopyFrom(Archetype_Client.CliMunition other)
        {
            base.CopyFrom(other);
            hpTrailParent = other.hpTrailParent;
            hitEffectIds.CopyFrom(other.hitEffectIds);
            hitEffects.CopyFrom(other.hitEffects);
        }
    }

    public partial class CliAsteroid : Archetype_Client.CliRoot
    {
    }

    public partial class CliDynamicAsteroid : Archetype_Client.CliRoot
    {
        public ID_String particleEffect = new();
        public bool hasParticleEffect;

        public void CopyFrom(Archetype_Client.CliDynamicAsteroid other)
        {
            base.CopyFrom(other);
            particleEffect = other.particleEffect;
            hasParticleEffect = other.hasParticleEffect;
        }
    }

    public partial class CliEQEngine : Archetype_Client.CliRoot
    {
        public uint insideSoundCone;
        public uint outsideSoundCone;
        public float outsideConeAttenuation;
        public ID_String rumbleSound = new();
        public int rumblePitchMin;
        public int rumblePitchMax;
        public int rumbleAttenMin;
        public int rumbleAttenMax;
        public ID_String characterStartSound = new();
        public ID_String characterLoopSound = new();
        public int characterPitchMin;
        public int characterPitchMax;
        public ID_String engineKillSound = new();
        public ID_String cruiseStartSound = new();
        public ID_String cruiseLoopSound = new();
        public ID_String cruiseStopSound = new();
        public ID_String cruiseDisruptSound = new();
        public ID_String cruiseBackfireSound = new();
        public ID_String flameEffect = new();
        public ID_String trailEffect = new();
        public ID_String trailEffectPlayer = new();
        public ID_String cruiseDisruptEffect = new();

        public void CopyFrom(Archetype_Client.CliEQEngine other)
        {
            base.CopyFrom(other);
            insideSoundCone = other.insideSoundCone;
            outsideSoundCone = other.outsideSoundCone;
            outsideConeAttenuation = other.outsideConeAttenuation;
            rumbleSound = other.rumbleSound;
            rumblePitchMin = other.rumblePitchMin;
            rumblePitchMax = other.rumblePitchMax;
            rumbleAttenMin = other.rumbleAttenMin;
            rumbleAttenMax = other.rumbleAttenMax;
            characterStartSound = other.characterStartSound;
            characterLoopSound = other.characterLoopSound;
            characterPitchMin = other.characterPitchMin;
            characterPitchMax = other.characterPitchMax;
            engineKillSound = other.engineKillSound;
            cruiseStartSound = other.cruiseStartSound;
            cruiseLoopSound = other.cruiseLoopSound;
            cruiseStopSound = other.cruiseStopSound;
            cruiseDisruptSound = other.cruiseDisruptSound;
            cruiseBackfireSound = other.cruiseBackfireSound;
            flameEffect = other.flameEffect;
            trailEffect = other.trailEffect;
            trailEffectPlayer = other.trailEffectPlayer;
            cruiseDisruptEffect = other.cruiseDisruptEffect;
        }
    }

    public partial class CliEQShieldGenerator : Archetype_Client.CliRoot
    {
        public ID_String shieldCollapseParticle = new();
        public ID_String shieldCollapseSound = new();
        public ID_String shieldRebuiltSound = new();
        public StdVector<Archetype_Client.HitEffect> shieldHitEffects = new(() => new Archetype_Client.HitEffect());

        public void CopyFrom(Archetype_Client.CliEQShieldGenerator other)
        {
            base.CopyFrom(other);
            shieldCollapseParticle = other.shieldCollapseParticle;
            shieldCollapseSound = other.shieldCollapseSound;
            shieldRebuiltSound = other.shieldRebuiltSound;
            shieldHitEffects.CopyFromDeep(other.shieldHitEffects);
        }
    }

    public partial class CliEQThruster : Archetype_Client.CliRoot
    {
        public ID_String particles = new();
        public CacheString hpParticles = new();

        public void CopyFrom(Archetype_Client.CliEQThruster other)
        {
            base.CopyFrom(other);
            particles = other.particles;
            hpParticles = other.hpParticles;
        }
    }

    public partial class CliEQLauncher : Archetype_Client.CliRoot
    {
        public ID_String flashParticleName = new();
        public float flashRadius;
        public string lightAnim { get; set => field = Text.Fit(value, 31); } = "";
        public ID_String dryFireSound = new();

        public void CopyFrom(Archetype_Client.CliEQLauncher other)
        {
            base.CopyFrom(other);
            flashParticleName = other.flashParticleName;
            flashRadius = other.flashRadius;
            lightAnim = other.lightAnim;
            dryFireSound = other.dryFireSound;
        }
    }

    public partial class CliEQGun : Archetype_Client.CliEQLauncher
    {
        public ID_String turretSound = new();

        public void CopyFrom(Archetype_Client.CliEQGun other)
        {
            base.CopyFrom(other);
            turretSound = other.turretSound;
        }
    }

    public partial class CliEQLight : Archetype_Client.CliRoot
    {
        public Vector color;
        public Vector glowColor;
        public Vector minColor;
        public float bulbSize;
        public float glowSize;
        public float avgDelay;
        public float blinkDuration;
        public float intensity;
        public float flareConeMin;
        public float flareConeMax;
        public float lightsourceCone;

        public void CopyFrom(Archetype_Client.CliEQLight other)
        {
            base.CopyFrom(other);
            color = other.color;
            glowColor = other.glowColor;
            minColor = other.minColor;
            bulbSize = other.bulbSize;
            glowSize = other.glowSize;
            avgDelay = other.avgDelay;
            blinkDuration = other.blinkDuration;
            intensity = other.intensity;
            flareConeMin = other.flareConeMin;
            flareConeMax = other.flareConeMax;
            lightsourceCone = other.lightsourceCone;
        }
    }

    public partial class CliEQTractor : Archetype_Client.CliRoot
    {
        public byte[] color = new byte[3];
        public ID_String operatingEffect = new();
        public ID_String tractorCompleteSnd = new();

        public void CopyFrom(Archetype_Client.CliEQTractor other)
        {
            base.CopyFrom(other);
            global::System.Array.Copy(other.color, color, 3);
            operatingEffect = other.operatingEffect;
            tractorCompleteSnd = other.tractorCompleteSnd;
        }
    }

    public partial class CliEQAttachedFX : Archetype_Client.CliRoot
    {
        public ID_String particles = new();
        public bool useThrottle;

        public void CopyFrom(Archetype_Client.CliEQAttachedFX other)
        {
            base.CopyFrom(other);
            particles = other.particles;
            useThrottle = other.useThrottle;
        }
    }

    public partial class CliEQInternalFX : Archetype_Client.CliRoot
    {
        public ID_String useSound = new();
        public float insideSoundCone;
        public float outsideSoundCone;
        public float outsideConeAttenuation;

        public void CopyFrom(Archetype_Client.CliEQInternalFX other)
        {
            base.CopyFrom(other);
            useSound = other.useSound;
            insideSoundCone = other.insideSoundCone;
            outsideSoundCone = other.outsideSoundCone;
            outsideConeAttenuation = other.outsideConeAttenuation;
        }
    }

    public partial class CliEQTradeLane : Archetype_Client.CliRoot
    {
        public ID_String tlPlayerEnter = new();
        public ID_String tlPlayerTravel = new();
        public ID_String tlPlayerSplash = new();
        public ID_String tlPlayerExit = new();
        public ID_String tlPlayerDisrupt = new();
        public ID_String tlShipEnter = new();
        public ID_String tlShipTravel = new();
        public ID_String tlShipSplash = new();
        public ID_String tlShipExit = new();
        public ID_String tlShipDisrupt = new();
        public ID_String tlRingActive = new();
        public ID_String tlRingShield = new();
        public ID_String tlRingTube = new();
        public ID_String tlRingActiveStart = new();
        public ID_String tlRingActiveLoop = new();
        public ID_String tlRingActiveEnd = new();
        public float secsBeforeEnter;
        public float secsBeforeExit;
        public float secsBeforeSplash;
        public float activationStart;
        public float activationEnd;
        public float spinAccel;
        public float spinMax;
        public int effectRefs;
        public EffectArch?[] effects = new EffectArch?[5];

        public void CopyFrom(Archetype_Client.CliEQTradeLane other)
        {
            base.CopyFrom(other);
            tlPlayerEnter = other.tlPlayerEnter;
            tlPlayerTravel = other.tlPlayerTravel;
            tlPlayerSplash = other.tlPlayerSplash;
            tlPlayerExit = other.tlPlayerExit;
            tlPlayerDisrupt = other.tlPlayerDisrupt;
            tlShipEnter = other.tlShipEnter;
            tlShipTravel = other.tlShipTravel;
            tlShipSplash = other.tlShipSplash;
            tlShipExit = other.tlShipExit;
            tlShipDisrupt = other.tlShipDisrupt;
            tlRingActive = other.tlRingActive;
            tlRingShield = other.tlRingShield;
            tlRingTube = other.tlRingTube;
            tlRingActiveStart = other.tlRingActiveStart;
            tlRingActiveLoop = other.tlRingActiveLoop;
            tlRingActiveEnd = other.tlRingActiveEnd;
            secsBeforeEnter = other.secsBeforeEnter;
            secsBeforeExit = other.secsBeforeExit;
            secsBeforeSplash = other.secsBeforeSplash;
            activationStart = other.activationStart;
            activationEnd = other.activationEnd;
            spinAccel = other.spinAccel;
            spinMax = other.spinMax;
            effectRefs = other.effectRefs;
            global::System.Array.Copy(other.effects, effects, 5);
        }
    }

    public partial class CliEQRepairDroid : Archetype_Client.CliRoot
    {
        public ID_String activeEffect = new();

        public void CopyFrom(Archetype_Client.CliEQRepairDroid other)
        {
            base.CopyFrom(other);
            activeEffect = other.activeEffect;
        }
    }

    public partial class CliEQShield : Archetype_Client.CliRoot
    {
        public override void activate()
        {
        }
    }

    public partial class CliFactory : Archetype.ICliObjFactory
    {
    }
}

public static partial class Globals
{
    public static Archetype_Client.CliFactory cliFactory = new();
}
