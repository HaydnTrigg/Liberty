using System.Collections.Generic;

namespace Liberty.Client.Common;

public static class ClientArchetypeCensus
{
    public class Kind
    {
        public string? Name;
        public required global::System.Action<Archetype.IArchetypeEnumerator> Enumerate;
    }

    public static void Write(CensusWriter census)
    {
        census.Section("client.cli_archetype");
        Kind[] kinds =
        [
            new Kind { Name = "simple", Enumerate = Archetype.EnumerateSimples },
            new Kind { Name = "equipment", Enumerate = Archetype.EnumerateEquipment },
            new Kind { Name = "ship", Enumerate = Archetype.EnumerateShips },
            new Kind { Name = "solar", Enumerate = Archetype.EnumerateSolars },
            new Kind { Name = "asteroid", Enumerate = Archetype.EnumerateAsteroids },
            new Kind { Name = "dynamic_asteroid", Enumerate = Archetype.EnumerateDynamicAsteroids },
        ];

        foreach (Kind kind in kinds)
        {
            int count = 0;
            ForEachArchetype(kind.Enumerate, (Archetype.Root archetype) =>
            {
                count++;
                using CensusScope scope = new(census, $"cli_archetype.{kind.Name} 0x{archetype.GetId():x8}");
                ArchetypeClient.Root? root = (ArchetypeClient.Root?)archetype.ClientObject;
                census.Flag("has_cli_obj", root != null);
                if (root != null)
                {
                    WriteObject(census, root);
                }
            });

            using CensusScope countScope = new(census, $"cli_archetype.{kind.Name}");
            census.Integer("count", count);
        }
    }

    internal static void WriteHitEffects(CensusWriter census, string key, List<ArchetypeClient.HitEffect> effects)
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", effects.Count);
        for (int hitEffectIndex = 0; hitEffectIndex < effects.Count; hitEffectIndex++)
        {
            using CensusScope element = new(census, $"[{(uint)hitEffectIndex}]");
            census.Real("threshold", effects[hitEffectIndex].Threshold);
            census.Integer("effect.count", effects[hitEffectIndex].EffectIds.Count);
            for (int effectIndex = 0; effectIndex < effects[hitEffectIndex].EffectIds.Count; effectIndex++)
            {
                string name = $"effect[{effectIndex}]";
                census.Hex(name, effects[hitEffectIndex].EffectIds[effectIndex]);
            }
        }
    }

    internal static void WriteRoot(CensusWriter census, ArchetypeClient.Root root)
    {
        int index = 0;
        for (LodRanges? lod = root.Lods; lod != null; lod = lod.Next)
        {
            using CensusScope scope = new(census, $"lod[{index++}]");
            census.Hex("obj", lod.PartNameCrc);
            census.Integer("min_spec_lod", lod.MinSpecLod);
            for (int level = 0; level <= LodRanges.MaxLods; level++)
            {
                string name = $"range[{level}]";
                census.Real(name, lod.Ranges[level]);
            }
        }
        census.Integer("lod.count", index);
        census.Real("distance_render", root.DistanceRender);
        census.Text("envmap_material", root.EnvmapMaterial.Value);
        census.Integer("material_library.count", root.MaterialLibraries.Count);
        for (int library = 0; library < root.MaterialLibraries.Count; library++)
        {
            using CensusScope scope = new(census, $"material_library[{(uint)library}]");
            census.Text("file", root.MaterialLibraries[library].File.Value);
            census.Integer("id", root.MaterialLibraries[library].Id);
        }
        WriteHitEffects(census, "surface_hit_effects", root.SurfaceHitEffects);
    }

    internal static void WriteObject(CensusWriter census, ArchetypeClient.Root root)
    {
        WriteRoot(census, root);

        if (root is ArchetypeClient.Ship ship)
        {
            census.Text("type", "ship");
            census.Hex("bay_doors_open_snd", ship.BayDoorsOpenSound.Id);
            census.Hex("bay_doors_close_snd", ship.BayDoorsCloseSound.Id);
            census.Text("cockpit", ship.Cockpit.Value);
            census.Hex("pilot_mesh", ship.PilotMesh.Id);
            census.Real("camera_offset.x", ship.CameraOffsetUp);
            census.Real("camera_offset.y", ship.CameraOffsetBack);
            census.Real("camera_angular_acceleration", ship.CameraAngularAcceleration);
            census.Real("camera_angular_slerp_multiplier", ship.CameraAngularSlerpMultiplier);
            census.Real("camera_horizontal_turn_angle", ship.CameraHorizontalTurnAngle);
            census.Real("camera_vertical_turn_up_angle", ship.CameraVerticalTurnUpAngle);
            census.Real("camera_vertical_turn_down_angle", ship.CameraVerticalTurnDownAngle);
            census.Real("camera_turn_look_ahead_slerp_amount", ship.CameraTurnLookAheadSlerpAmount);
        }
        else if (root is ArchetypeClient.Solar solar)
        {
            census.Text("type", "solar");
            census.Hex("open_sound", solar.OpenSound.Id);
            census.Hex("close_sound", solar.CloseSound.Id);
            census.Text("shape_name", solar.ShapeName);
        }
        else if (root is ArchetypeClient.Projectile projectile)
        {
            census.Text("type", (root as ArchetypeClient.Munition) != null ? "munition" : "projectile");
            census.Real("const_effect_delay", projectile.ConstantEffectDelay);
            census.Hex("const_effect", projectile.ConstantEffect.Id);
            census.Hex("one_shot_sound", projectile.OneShotSound.Id);
            if (root is ArchetypeClient.Munition munition)
            {
                census.Text("hp_trail_parent", munition.HardpointTrailParent.Value);
                census.Integer("munition_hit_effect.count", munition.HitEffectIds.Count);
                for (int effectIndex = 0; effectIndex < munition.HitEffectIds.Count; effectIndex++)
                {
                    string name = $"munition_hit_effect[{effectIndex}]";
                    census.Hex(name, munition.HitEffectIds[effectIndex]);
                }
            }
        }
        else if ((root as ArchetypeClient.Asteroid) != null)
        {
            census.Text("type", "asteroid");
        }
        else if (root is ArchetypeClient.DynamicAsteroid asteroid)
        {
            census.Text("type", "dynamic_asteroid");
            census.Hex("particle_effect", asteroid.ParticleEffect.Id);
            census.Flag("has_particle_effect", asteroid.HasParticleEffect);
        }
        else if (root is ArchetypeClient.Engine engine)
        {
            census.Text("type", "engine");
            census.Integer("inside_sound_cone", engine.InsideSoundCone);
            census.Integer("outside_sound_cone", engine.OutsideSoundCone);
            census.Real("outside_cone_attenuation", engine.OutsideConeAttenuation);
            census.Hex("rumble_sound", engine.RumbleSound.Id);
            census.Integer("rumble_pitch_range.min", engine.RumblePitchMin);
            census.Integer("rumble_pitch_range.max", engine.RumblePitchMax);
            census.Integer("rumble_atten_range.min", engine.RumbleAttenuationMin);
            census.Integer("rumble_atten_range.max", engine.RumbleAttenuationMax);
            census.Hex("character_start_sound", engine.CharacterStartSound.Id);
            census.Hex("character_loop_sound", engine.CharacterLoopSound.Id);
            census.Integer("character_pitch_range.min", engine.CharacterPitchMin);
            census.Integer("character_pitch_range.max", engine.CharacterPitchMax);
            census.Hex("engine_kill_sound", engine.EngineKillSound.Id);
            census.Hex("cruise_start_sound", engine.CruiseStartSound.Id);
            census.Hex("cruise_loop_sound", engine.CruiseLoopSound.Id);
            census.Hex("cruise_stop_sound", engine.CruiseStopSound.Id);
            census.Hex("cruise_disrupt_sound", engine.CruiseDisruptSound.Id);
            census.Hex("cruise_backfire_sound", engine.CruiseBackfireSound.Id);
            census.Hex("flame_effect", engine.FlameEffect.Id);
            census.Hex("trail_effect", engine.TrailEffect.Id);
            census.Hex("trail_effect_player", engine.TrailEffectPlayer.Id);
            census.Hex("cruise_disrupt_effect", engine.CruiseDisruptEffect.Id);
        }
        else if (root is ArchetypeClient.ShieldGenerator shield)
        {
            census.Text("type", "shield_generator");
            census.Hex("shield_collapse_particle", shield.ShieldCollapseParticle.Id);
            census.Hex("shield_collapse_sound", shield.ShieldCollapseSound.Id);
            census.Hex("shield_rebuilt_sound", shield.ShieldRebuiltSound.Id);
            WriteHitEffects(census, "shield_hit_effects", shield.ShieldHitEffects);
        }
        else if (root is ArchetypeClient.Thruster thruster)
        {
            census.Text("type", "thruster");
            census.Hex("particles", thruster.Particles.Id);
            census.Text("hp_particles", thruster.HardpointParticles.Value);
        }
        else if (root is ArchetypeClient.Launcher launcher)
        {
            ArchetypeClient.Gun? gun = root as ArchetypeClient.Gun;
            census.Text("type", gun != null ? "gun" : "launcher");
            census.Hex("flash_particle_name", launcher.FlashParticleName.Id);
            census.Real("flash_radius", launcher.FlashRadius);
            census.Text("light_anim", launcher.LightAnimation);
            census.Hex("dry_fire_sound", launcher.DryFireSound.Id);
            if (gun != null)
            {
                census.Hex("turret_sound", gun.TurretSound.Id);
            }
        }
        else if (root is ArchetypeClient.Light light)
        {
            census.Text("type", "light");
            census.Vector("color", light.Color);
            census.Vector("glow_color", light.GlowColor);
            census.Vector("min_color", light.MinColor);
            census.Real("bulb_size", light.BulbSize);
            census.Real("glow_size", light.GlowSize);
            census.Real("avg_delay", light.AverageDelay);
            census.Real("blink_duration", light.BlinkDuration);
            census.Real("intensity", light.Intensity);
            census.Real("flare_cone.min", light.FlareConeMin);
            census.Real("flare_cone.max", light.FlareConeMax);
            census.Real("lightsource_cone", light.LightsourceCone);
        }
        else if (root is ArchetypeClient.Tractor tractor)
        {
            census.Text("type", "tractor");
            census.Integer("color.r", tractor.Color[0]);
            census.Integer("color.g", tractor.Color[1]);
            census.Integer("color.b", tractor.Color[2]);
            census.Hex("operating_effect", tractor.OperatingEffect.Id);
            census.Hex("tractor_complete_snd", tractor.TractorCompleteSound.Id);
        }
        else if (root is ArchetypeClient.AttachedEffect attached)
        {
            census.Text("type", "attached_fx");
            census.Hex("particles", attached.Particles.Id);
            census.Flag("use_throttle", attached.UseThrottle);
        }
        else if (root is ArchetypeClient.InternalEffect @internal)
        {
            census.Text("type", "internal_fx");
            census.Hex("use_sound", @internal.UseSound.Id);
        }
        else if (root is ArchetypeClient.TradeLane lane)
        {
            census.Text("type", "trade_lane");
            IdString[] ids =
            [
                lane.PlayerEnter, lane.PlayerTravel, lane.PlayerSplash, lane.PlayerExit,
                lane.PlayerDisrupt, lane.ShipEnter, lane.ShipTravel, lane.ShipSplash, lane.ShipExit,
                lane.ShipDisrupt, lane.RingActive, lane.RingShield, lane.RingTube
            ];
            string[] names =
            [
                "tl_player_enter", "tl_player_travel", "tl_player_splash", "tl_player_exit", "tl_player_disrupt",
                "tl_ship_enter", "tl_ship_travel", "tl_ship_splash", "tl_ship_exit", "tl_ship_disrupt", "tl_ring_active",
                "tl_ring_shield", "tl_ring_tube"
            ];
            for (int keyIndex = 0; keyIndex < ids.Length; keyIndex++)
            {
                census.Hex(names[keyIndex], ids[keyIndex].Id);
            }
            census.Real("secs_before_enter", lane.SecondsBeforeEnter);
            census.Real("secs_before_exit", lane.SecondsBeforeExit);
            census.Real("secs_before_splash", lane.SecondsBeforeSplash);
            census.Real("activation_start", lane.ActivationStart);
            census.Real("activation_end", lane.ActivationEnd);
            census.Real("spin_accel", lane.SpinAcceleration);
            census.Real("spin_max", lane.SpinMax);
        }
        else if (root is ArchetypeClient.RepairDroid droid)
        {
            census.Text("type", "repair_droid");
            census.Hex("active_effect", droid.ActiveEffect.Id);
        }
        else if ((root as ArchetypeClient.Shield) != null)
        {
            census.Text("type", "shield");
        }
        else
        {
            census.Text("type", "root");
        }
    }

    public class ArchetypeEnumerator : Archetype.IArchetypeEnumerator
    {
        public ArchetypeEnumerator(global::System.Action<Archetype.Root> function)
        {
            this.Function = function;
        }

        public bool Enumerate(Archetype.Root archetype)
        {
            Function(archetype);
            return true;
        }

        public global::System.Action<Archetype.Root> Function;
    }

    internal static void ForEachArchetype(global::System.Action<Archetype.IArchetypeEnumerator> enumerate, global::System.Action<Archetype.Root> function)
    {
        ArchetypeEnumerator enumerator = new(function);
        enumerate(enumerator);
    }
}
