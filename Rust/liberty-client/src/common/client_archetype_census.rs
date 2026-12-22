use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientAsteroid;
use crate::common::ArchetypeClientAttachedEffect;
use crate::common::ArchetypeClientDynamicAsteroid;
use crate::common::ArchetypeClientEngine;
use crate::common::ArchetypeClientGun;
use crate::common::ArchetypeClientHitEffect;
use crate::common::ArchetypeClientInternalEffect;
use crate::common::ArchetypeClientLauncher;
use crate::common::ArchetypeClientLight;
use crate::common::ArchetypeClientMunition;
use crate::common::ArchetypeClientProjectile;
use crate::common::ArchetypeClientRepairDroid;
use crate::common::ArchetypeClientRoot;
use crate::common::ArchetypeClientShield;
use crate::common::ArchetypeClientShieldGenerator;
use crate::common::ArchetypeClientShip;
use crate::common::ArchetypeClientSolar;
use crate::common::ArchetypeClientThruster;
use crate::common::ArchetypeClientTractor;
use crate::common::ArchetypeClientTradeLane;
use crate::common::LodRanges;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeIArchetypeEnumerator;
use liberty_game::common::ArchetypeIClientObject;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientArchetypeCensus;

pub type ArchetypeVisitor = Rc<dyn Fn(&Rc<dyn ArchetypeRoot>)>;

type Enumerate = fn(&Rc<dyn ArchetypeIArchetypeEnumerator>);

impl ClientArchetypeCensus {
    const KINDS: [(&'static str, Enumerate); 6] = [
        ("simple", Archetype::enumerate_simples),
        ("equipment", Archetype::enumerate_equipment),
        ("ship", Archetype::enumerate_ships),
        ("solar", Archetype::enumerate_solars),
        ("asteroid", Archetype::enumerate_asteroids),
        ("dynamic_asteroid", Archetype::enumerate_dynamic_asteroids),
    ];
    pub fn write(census: &Rc<CensusWriter>) {
        census.section(Some("client.cli_archetype"));
        for (name, enumerate) in Self::KINDS {
            let count = Rc::new(Cell::new(0));
            let (writer, counter) = (census.clone(), count.clone());
            Self::for_each_archetype(
                enumerate,
                Rc::new(move |archetype| {
                    counter.set(counter.get() + 1);
                    let _scope = CensusScope::new(
                        writer.clone(),
                        &format!("cli_archetype.{name} 0x{:08x}", archetype.get_id().value),
                    );
                    let object = archetype
                        .archetype_root_base()
                        .client_object
                        .borrow()
                        .clone();
                    let root = object.map(|object| {
                        ArchetypeClient::cast_object::<dyn ArchetypeClientRoot>(&object)
                            .unwrap_or_else(|| panic!("Specified cast is not valid."))
                    });
                    writer.flag(Some("has_cli_obj"), root.is_some());
                    if let Some(root) = root {
                        Self::write_object(&writer, &root);
                    }
                }),
            );

            let _scope = CensusScope::new(census.clone(), &format!("cli_archetype.{name}"));
            census.integer(Some("count"), count.get());
        }
    }
    pub fn write_hit_effects(
        census: &Rc<CensusWriter>,
        key: &str,
        effects: &[Rc<ArchetypeClientHitEffect>],
    ) {
        let _scope = CensusScope::new(census.clone(), key);
        census.integer(Some("count"), effects.len() as i64);
        for (hit_effect_index, effect) in effects.iter().enumerate() {
            let _element = CensusScope::new(census.clone(), &format!("[{hit_effect_index}]"));
            census.real(Some("threshold"), effect.threshold);
            let effect_ids = effect.effect_ids.borrow();
            census.integer(Some("effect.count"), effect_ids.len() as i64);
            for (effect_index, id) in effect_ids.iter().enumerate() {
                census.hex(Some(&format!("effect[{effect_index}]")), *id);
            }
        }
    }
    pub fn write_root(census: &Rc<CensusWriter>, root: &Rc<dyn ArchetypeClientRoot>) {
        let base = root.archetype_client_root_base();
        let mut index = 0;
        let mut next = base.lods.borrow().clone();
        while let Some(lod) = next {
            let _scope = CensusScope::new(census.clone(), &format!("lod[{index}]"));
            index += 1;
            census.hex(Some("obj"), lod.part_name_crc.get());
            census.integer(Some("min_spec_lod"), i64::from(lod.min_spec_lod.get()));
            for level in 0..=LodRanges::MAX_LODS as usize {
                census.real(Some(&format!("range[{level}]")), lod.ranges.borrow()[level]);
            }
            next = lod.next.borrow().clone();
        }
        census.integer(Some("lod.count"), index);
        census.real(Some("distance_render"), base.distance_render.get());
        census.text(
            Some("envmap_material"),
            Some(&base.envmap_material.borrow().value),
        );
        let libraries = base.material_libraries.borrow();
        census.integer(Some("material_library.count"), libraries.len() as i64);
        for (library_index, library) in libraries.iter().enumerate() {
            let _scope = CensusScope::new(
                census.clone(),
                &format!("material_library[{library_index}]"),
            );
            census.text(Some("file"), Some(&library.file.value));
            census.integer(Some("id"), i64::from(library.id));
        }
        Self::write_hit_effects(
            census,
            "surface_hit_effects",
            &base.surface_hit_effects.borrow(),
        );
    }
    pub fn write_object(census: &Rc<CensusWriter>, root: &Rc<dyn ArchetypeClientRoot>) {
        Self::write_root(census, root);

        let object = root.clone() as Rc<dyn ArchetypeIClientObject>;
        if let Some(ship) = ArchetypeClient::cast_object::<ArchetypeClientShip>(&object) {
            census.text(Some("type"), Some("ship"));
            census.hex(
                Some("bay_doors_open_snd"),
                ship.bay_doors_open_sound.get().id,
            );
            census.hex(
                Some("bay_doors_close_snd"),
                ship.bay_doors_close_sound.get().id,
            );
            census.text(Some("cockpit"), Some(&ship.cockpit.borrow().value));
            census.hex(Some("pilot_mesh"), ship.pilot_mesh.get().id);
            census.real(Some("camera_offset.x"), ship.camera_offset_up.get());
            census.real(Some("camera_offset.y"), ship.camera_offset_back.get());
            census.real(
                Some("camera_angular_acceleration"),
                ship.camera_angular_acceleration.get(),
            );
            census.real(
                Some("camera_angular_slerp_multiplier"),
                ship.camera_angular_slerp_multiplier.get(),
            );
            census.real(
                Some("camera_horizontal_turn_angle"),
                ship.camera_horizontal_turn_angle.get(),
            );
            census.real(
                Some("camera_vertical_turn_up_angle"),
                ship.camera_vertical_turn_up_angle.get(),
            );
            census.real(
                Some("camera_vertical_turn_down_angle"),
                ship.camera_vertical_turn_down_angle.get(),
            );
            census.real(
                Some("camera_turn_look_ahead_slerp_amount"),
                ship.camera_turn_look_ahead_slerp_amount.get(),
            );
        } else if let Some(solar) = ArchetypeClient::cast_object::<ArchetypeClientSolar>(&object) {
            census.text(Some("type"), Some("solar"));
            census.hex(Some("open_sound"), solar.open_sound.get().id);
            census.hex(Some("close_sound"), solar.close_sound.get().id);
            census.text(Some("shape_name"), Some(&solar.shape_name.borrow()));
        } else if let Some(projectile) =
            ArchetypeClient::cast_object::<dyn ArchetypeClientProjectile>(&object)
        {
            let munition = ArchetypeClient::cast_object::<ArchetypeClientMunition>(&object);
            census.text(
                Some("type"),
                Some(if munition.is_some() {
                    "munition"
                } else {
                    "projectile"
                }),
            );
            let projectile = projectile.archetype_client_projectile_base();
            census.real(
                Some("const_effect_delay"),
                projectile.constant_effect_delay.get(),
            );
            census.hex(Some("const_effect"), projectile.constant_effect.get().id);
            census.hex(Some("one_shot_sound"), projectile.one_shot_sound.get().id);
            if let Some(munition) = munition {
                census.text(
                    Some("hp_trail_parent"),
                    Some(&munition.hardpoint_trail_parent.borrow().value),
                );
                let effect_ids = munition.hit_effect_ids.borrow();
                census.integer(Some("munition_hit_effect.count"), effect_ids.len() as i64);
                for (effect_index, id) in effect_ids.iter().enumerate() {
                    census.hex(Some(&format!("munition_hit_effect[{effect_index}]")), *id);
                }
            }
        } else if ArchetypeClient::cast_object::<ArchetypeClientAsteroid>(&object).is_some() {
            census.text(Some("type"), Some("asteroid"));
        } else if let Some(asteroid) =
            ArchetypeClient::cast_object::<ArchetypeClientDynamicAsteroid>(&object)
        {
            census.text(Some("type"), Some("dynamic_asteroid"));
            census.hex(Some("particle_effect"), asteroid.particle_effect.get().id);
            census.flag(
                Some("has_particle_effect"),
                asteroid.has_particle_effect.get(),
            );
        } else if let Some(engine) = ArchetypeClient::cast_object::<ArchetypeClientEngine>(&object)
        {
            census.text(Some("type"), Some("engine"));
            census.integer(
                Some("inside_sound_cone"),
                i64::from(engine.inside_sound_cone.get()),
            );
            census.integer(
                Some("outside_sound_cone"),
                i64::from(engine.outside_sound_cone.get()),
            );
            census.real(
                Some("outside_cone_attenuation"),
                engine.outside_cone_attenuation.get(),
            );
            census.hex(Some("rumble_sound"), engine.rumble_sound.get().id);
            census.integer(
                Some("rumble_pitch_range.min"),
                i64::from(engine.rumble_pitch_min.get()),
            );
            census.integer(
                Some("rumble_pitch_range.max"),
                i64::from(engine.rumble_pitch_max.get()),
            );
            census.integer(
                Some("rumble_atten_range.min"),
                i64::from(engine.rumble_attenuation_min.get()),
            );
            census.integer(
                Some("rumble_atten_range.max"),
                i64::from(engine.rumble_attenuation_max.get()),
            );
            census.hex(
                Some("character_start_sound"),
                engine.character_start_sound.get().id,
            );
            census.hex(
                Some("character_loop_sound"),
                engine.character_loop_sound.get().id,
            );
            census.integer(
                Some("character_pitch_range.min"),
                i64::from(engine.character_pitch_min.get()),
            );
            census.integer(
                Some("character_pitch_range.max"),
                i64::from(engine.character_pitch_max.get()),
            );
            census.hex(Some("engine_kill_sound"), engine.engine_kill_sound.get().id);
            census.hex(
                Some("cruise_start_sound"),
                engine.cruise_start_sound.get().id,
            );
            census.hex(Some("cruise_loop_sound"), engine.cruise_loop_sound.get().id);
            census.hex(Some("cruise_stop_sound"), engine.cruise_stop_sound.get().id);
            census.hex(
                Some("cruise_disrupt_sound"),
                engine.cruise_disrupt_sound.get().id,
            );
            census.hex(
                Some("cruise_backfire_sound"),
                engine.cruise_backfire_sound.get().id,
            );
            census.hex(Some("flame_effect"), engine.flame_effect.get().id);
            census.hex(Some("trail_effect"), engine.trail_effect.get().id);
            census.hex(
                Some("trail_effect_player"),
                engine.trail_effect_player.get().id,
            );
            census.hex(
                Some("cruise_disrupt_effect"),
                engine.cruise_disrupt_effect.get().id,
            );
        } else if let Some(shield) =
            ArchetypeClient::cast_object::<ArchetypeClientShieldGenerator>(&object)
        {
            census.text(Some("type"), Some("shield_generator"));
            census.hex(
                Some("shield_collapse_particle"),
                shield.shield_collapse_particle.get().id,
            );
            census.hex(
                Some("shield_collapse_sound"),
                shield.shield_collapse_sound.get().id,
            );
            census.hex(
                Some("shield_rebuilt_sound"),
                shield.shield_rebuilt_sound.get().id,
            );
            Self::write_hit_effects(
                census,
                "shield_hit_effects",
                &shield.shield_hit_effects.borrow(),
            );
        } else if let Some(thruster) =
            ArchetypeClient::cast_object::<ArchetypeClientThruster>(&object)
        {
            census.text(Some("type"), Some("thruster"));
            census.hex(Some("particles"), thruster.particles.get().id);
            census.text(
                Some("hp_particles"),
                Some(&thruster.hardpoint_particles.borrow().value),
            );
        } else if let Some(launcher) =
            ArchetypeClient::cast_object::<dyn ArchetypeClientLauncher>(&object)
        {
            let gun = ArchetypeClient::cast_object::<ArchetypeClientGun>(&object);
            census.text(
                Some("type"),
                Some(if gun.is_some() { "gun" } else { "launcher" }),
            );
            let launcher = launcher.archetype_client_launcher_base();
            census.hex(
                Some("flash_particle_name"),
                launcher.flash_particle_name.get().id,
            );
            census.real(Some("flash_radius"), launcher.flash_radius.get());
            census.text(Some("light_anim"), Some(&launcher.light_animation.borrow()));
            census.hex(Some("dry_fire_sound"), launcher.dry_fire_sound.get().id);
            if let Some(gun) = gun {
                census.hex(Some("turret_sound"), gun.turret_sound.get().id);
            }
        } else if let Some(light) = ArchetypeClient::cast_object::<ArchetypeClientLight>(&object) {
            census.text(Some("type"), Some("light"));
            census.vector(Some("color"), light.color.get());
            census.vector(Some("glow_color"), light.glow_color.get());
            census.vector(Some("min_color"), light.min_color.get());
            census.real(Some("bulb_size"), light.bulb_size.get());
            census.real(Some("glow_size"), light.glow_size.get());
            census.real(Some("avg_delay"), light.average_delay.get());
            census.real(Some("blink_duration"), light.blink_duration.get());
            census.real(Some("intensity"), light.intensity.get());
            census.real(Some("flare_cone.min"), light.flare_cone_min.get());
            census.real(Some("flare_cone.max"), light.flare_cone_max.get());
            census.real(Some("lightsource_cone"), light.lightsource_cone.get());
        } else if let Some(tractor) =
            ArchetypeClient::cast_object::<ArchetypeClientTractor>(&object)
        {
            census.text(Some("type"), Some("tractor"));
            census.integer(Some("color.r"), i64::from(tractor.color.borrow()[0]));
            census.integer(Some("color.g"), i64::from(tractor.color.borrow()[1]));
            census.integer(Some("color.b"), i64::from(tractor.color.borrow()[2]));
            census.hex(Some("operating_effect"), tractor.operating_effect.get().id);
            census.hex(
                Some("tractor_complete_snd"),
                tractor.tractor_complete_sound.get().id,
            );
        } else if let Some(attached) =
            ArchetypeClient::cast_object::<ArchetypeClientAttachedEffect>(&object)
        {
            census.text(Some("type"), Some("attached_fx"));
            census.hex(Some("particles"), attached.particles.get().id);
            census.flag(Some("use_throttle"), attached.use_throttle.get());
        } else if let Some(internal) =
            ArchetypeClient::cast_object::<ArchetypeClientInternalEffect>(&object)
        {
            census.text(Some("type"), Some("internal_fx"));
            census.hex(Some("use_sound"), internal.use_sound.get().id);
        } else if let Some(lane) = ArchetypeClient::cast_object::<ArchetypeClientTradeLane>(&object)
        {
            census.text(Some("type"), Some("trade_lane"));
            census.hex(Some("tl_player_enter"), lane.player_enter.get().id);
            census.hex(Some("tl_player_travel"), lane.player_travel.get().id);
            census.hex(Some("tl_player_splash"), lane.player_splash.get().id);
            census.hex(Some("tl_player_exit"), lane.player_exit.get().id);
            census.hex(Some("tl_player_disrupt"), lane.player_disrupt.get().id);
            census.hex(Some("tl_ship_enter"), lane.ship_enter.get().id);
            census.hex(Some("tl_ship_travel"), lane.ship_travel.get().id);
            census.hex(Some("tl_ship_splash"), lane.ship_splash.get().id);
            census.hex(Some("tl_ship_exit"), lane.ship_exit.get().id);
            census.hex(Some("tl_ship_disrupt"), lane.ship_disrupt.get().id);
            census.hex(Some("tl_ring_active"), lane.ring_active.get().id);
            census.hex(Some("tl_ring_shield"), lane.ring_shield.get().id);
            census.hex(Some("tl_ring_tube"), lane.ring_tube.get().id);
            census.real(Some("secs_before_enter"), lane.seconds_before_enter.get());
            census.real(Some("secs_before_exit"), lane.seconds_before_exit.get());
            census.real(Some("secs_before_splash"), lane.seconds_before_splash.get());
            census.real(Some("activation_start"), lane.activation_start.get());
            census.real(Some("activation_end"), lane.activation_end.get());
            census.real(Some("spin_accel"), lane.spin_acceleration.get());
            census.real(Some("spin_max"), lane.spin_max.get());
        } else if let Some(droid) =
            ArchetypeClient::cast_object::<ArchetypeClientRepairDroid>(&object)
        {
            census.text(Some("type"), Some("repair_droid"));
            census.hex(Some("active_effect"), droid.active_effect.get().id);
        } else if ArchetypeClient::cast_object::<ArchetypeClientShield>(&object).is_some() {
            census.text(Some("type"), Some("shield"));
        } else {
            census.text(Some("type"), Some("root"));
        }
    }
    pub fn for_each_archetype(enumerate: Enumerate, function: ArchetypeVisitor) {
        let enumerator = ClientArchetypeCensusArchetypeEnumerator::new(function)
            as Rc<dyn ArchetypeIArchetypeEnumerator>;
        enumerate(&enumerator);
    }
}

pub struct ClientArchetypeCensusArchetypeEnumerator {
    pub this: Weak<Self>,
    pub function: ArchetypeVisitor,
}

impl ClientArchetypeCensusArchetypeEnumerator {
    pub fn new(function: ArchetypeVisitor) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            function,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeIArchetypeEnumerator for ClientArchetypeCensusArchetypeEnumerator {
    fn enumerate(&self, archetype: &Rc<dyn ArchetypeRoot>) -> bool {
        (self.function)(archetype);
        true
    }
}
