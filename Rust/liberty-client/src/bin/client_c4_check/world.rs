use crate::Setup;
use crate::scenarios;
use liberty_client::ClientConfig;
use liberty_client::ClientMain;
use liberty_client::PerformanceOptions;
use liberty_client::common::*;
use liberty_client::flight::*;
use liberty_client::interface::WindowManager;
use liberty_client::remote_server::RemoteGameServer;
use liberty_client::screens::Player;
use liberty_client::test::TestDriver;
use liberty_engine::cameras::ViewPane;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IEngineComponent;
use liberty_engine::scene::SceneEngine;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::profile::ProfileFile;
use liberty_game::GameRandom;
use liberty_game::common::*;
use liberty_game::network::PacketFactory;
use liberty_game::network::ServerStub;
use liberty_game::server::IClient;
use liberty_game::server::IServer;
use liberty_game::server::ShipCreateInfo;
use liberty_graphics::BuffersInfo;
use liberty_graphics::ColorDepth;
use liberty_graphics::DrawTrace;
use liberty_graphics::RenderPipeline;
use liberty_graphics::textures::TextureLibrary;
use liberty_physics::world::PhysicsWorld;
use liberty_rendering::alchemy::FxRandom;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static OUTPUT: RefCell<String> = const { RefCell::new(String::new()) };
    static SENT: RefCell<Vec<String>> = const { RefCell::new(Vec::new()) };
}

pub fn take_output() -> String {
    OUTPUT.with(|output| output.take())
}

pub fn line(text: &str) {
    OUTPUT.with(|output| {
        let mut output = output.borrow_mut();
        output.push_str(text);
        output.push('\n');
    });
}

pub fn append(text: &str) {
    OUTPUT.with(|output| output.borrow_mut().push_str(text));
}

pub fn f(value: f32) -> String {
    if value.is_nan() {
        "nan".to_string()
    } else {
        format!("{:08x}", value.to_bits())
    }
}

pub fn v(value: Vector) -> String {
    format!("{} {} {}", f(value.x), f(value.y), f(value.z))
}

pub fn m(value: Matrix3) -> String {
    format!(
        "{} | {} | {}",
        v(value.get_i()),
        v(value.get_j()),
        v(value.get_k())
    )
}

pub fn t(value: Transform) -> String {
    format!("{} | {}", m(value.orientation), v(value.translation))
}

pub fn b(value: bool) -> i32 {
    i32::from(value)
}

pub fn fnv(text: &str) -> u64 {
    text.bytes().fold(0xcbf29ce484222325, |hash, value| {
        (hash ^ value as u64).wrapping_mul(0x100000001b3)
    })
}

pub fn start_game(setup: &Setup) {
    assert!(
        ProfileFile::open_dacom(&FileSystem::join(&setup.exe, "dacom.ini")),
        "dacom.ini opens"
    );
    liberty_graphics::testing::set_detailed_trace(true);
    let dacom = ProfileFile::dacom();
    let pipeline =
        RenderPipeline::create(dacom.section("RenderPipeline")).expect("a graphics device");
    let textures = TextureLibrary::new(
        dacom.section("TextureLibrary"),
        dacom.section("TextureFormatMaps"),
        &pipeline,
    );
    RenderHost::start(&pipeline, &textures);
    let engine = SceneEngine::new();
    EngineHost::set_engine(engine.clone());
    engine.add_component(RenderHost::create_deformables(&engine) as Rc<dyn IEngineComponent>);
    engine.add_component(RenderHost::renderer() as Rc<dyn IEngineComponent>);
    engine.add_component(RenderHost::wires() as Rc<dyn IEngineComponent>);
    PerformanceOptions::with_enum_values(|values| values.borrow_mut().fill(1.0));
    ClientConfig::current().load();
    let requested = BuffersInfo {
        width: 1024,
        height: 768,
        color_depth: ColorDepth::Bits32,
        depth_bits: 24,
        stencil_bits: 8,
        presentation_interval: 0,
        buffer_count: 2,
        flip: true,
        ..Default::default()
    };
    let mut made = BuffersInfo::default();
    assert!(
        pipeline
            .borrow_mut()
            .create_buffers(0, &requested, &mut made),
        "the buffers are made"
    );
    DisplayManager::set_screen_width(1024);
    DisplayManager::set_screen_height(768);
    OpenGl::init();

    let factory = ArchetypeClientFactory::instance() as Rc<dyn ArchetypeIClientObjectFactory>;
    DataConfig::startup(
        &FileSystem::join(&setup.exe, "Liberty.ini"),
        Some(&factory),
        None,
    );
    for file in setup.values("sounds") {
        ArchetypeClientIniSound::load_file(&DataFolder::path(&file), false);
    }
    for file in setup.values("voices") {
        VoiceProfile::load_file(&DataFolder::path(&file));
    }
    for file in setup.values("effects") {
        EffectArchetype::load(&DataFolder::path(&file), false);
    }
    for file in setup.values("effect_shapes") {
        EffectSystem::add_shape_file(Some(&DataFolder::path(&file)));
    }
    for file in setup.values("debris") {
        DebrisType::load(&DataFolder::path(&file), false);
    }
    for file in setup.values("igraph") {
        GraphLibrary::load(&DataFolder::path(&file));
    }
    Sound::read_config(&DataFolder::path("audio\\SoundCFG.ini"));
    WindowManager::camera().set_pane(ViewPane {
        left: 0,
        top: 0,
        right: 1023,
        bottom: 767,
    });
    EffectSystem::load_shapes();
    LightAnimations::load_animations(&DataFolder::path("fx\\lightanim.ini"));
    ClientFuseDatabase::load();
    let tunnels = ClientConfig::current().gate_tunnels.borrow().clone();
    GateTunnel::load_all(&DataFolder::path(&tunnels));
    JumpEffect::load();

    let factory = PacketFactory::new();
    PacketFactory::register_client_packets(&factory);
    PacketFactory::register_common_packets(&factory);
    let server = RemoteGameServer::new();
    *server.server_stub_base().factory.borrow_mut() = Some(factory);
    *server.packet_hook.borrow_mut() = Some(Rc::new(|_, packet| {
        let kind = ((packet[1] as u32) << 16) | packet[0] as u32;
        let hex: String = packet.iter().map(|byte| format!("{byte:02x}")).collect();
        SENT.with(|sent| sent.borrow_mut().push(format!("{kind:x} {hex}")));
        true
    }));
    ClientMain::set_server(Some(server as Rc<dyn IServer>));
    GameMode::set_multiplayer(true);
    Timing::initialize();
}

pub fn seed(value: i32) {
    GameRandom::seed(value);
    FxRandom::reset();
    PhysicsWorld::set_random_seed(value);
}

pub fn load_system(setup: &Setup, name: &str) {
    let id = Universe::get_system_id(Some(name));
    Player::set_system(id);
    CurrentSystem::set_system(Universe::get_system(id));
    let file = FileSystem::join(&setup.systems, &format!("{name}.ini"));
    CurrentSystem::preload_solars(&file);
    PhysicsSystem::with_collision_filter(|cell| {
        *cell.borrow_mut() = Some(Rc::new(CurrentSystem::collision_filter))
    });
    PhysicsSystem::startup(id);
    CurrentSystem::load_file(&file);
    let mut archetypes = CurrentSystem::with_solar_archetypes(RefCell::take);
    CurrentSystem::release_list(&mut archetypes);
    CurrentSystem::set_music_loop(true);
    CurrentSystem::set_music_fade_time(-1.0);
    CurrentSystem::set_time_since_scanner_check(CurrentSystem::SCANNER_CHECK_DUE);
}

fn sound_text(sound: Option<&Rc<dyn SoundSource>>) -> String {
    let Some(sound) = sound else {
        return "-".to_string();
    };
    let base = sound.sound_source_base();
    let archetype =
        base.sound_archetype
            .borrow()
            .as_ref()
            .map_or("none".to_string(), |archetype| {
                format!(
                    "{:08x}",
                    archetype
                        .archetype_client_sound_archetype_base()
                        .nickname
                        .get()
                        .id
                )
            });
    format!(
        "{archetype}:{}:{}{}:{}:{}:{}:{}",
        base.r#type.get() as i32,
        b(sound.is_on()),
        b(base.looping.get()),
        f(base.pitch.get()),
        f(base.volume.get()),
        f(sound.attenuation()),
        base.reference_count.get()
    )
}

pub fn light_text(light: Option<&dyn EngineLight>) -> String {
    let Some(light) = light else {
        return "-".to_string();
    };
    let base = light.engine_light_base();
    format!(
        "{}:{}:{}:{}:{}",
        base.r#type.get().0,
        b(base.enabled.get()),
        f(light.get_range()),
        v(base.transform.get().translation),
        v(base.color.get())
    )
}

fn effect_name(effect: &Rc<dyn Effect>) -> &'static str {
    let any: &dyn Any = &**effect;
    if any.is::<ParticleEffectBase>() {
        "ParticleEffect"
    } else if any.is::<EngineTrailEffect>() {
        "EngineTrailEffect"
    } else if any.is::<JumpParticles>() {
        "JumpParticles"
    } else if any.is::<TradeLaneParticleTunnel>() {
        "ParticleTunnel"
    } else if any.is::<BeamEffect>() {
        "BeamEffect"
    } else if any.is::<FlashLight>() {
        "FlashLight"
    } else if any.is::<TractorEffect>() {
        "TractorEffect"
    } else if any.is::<CameraFlash>() {
        "CameraFlash"
    } else {
        "?"
    }
}

pub fn effect_text(effect: Option<&Rc<dyn Effect>>) -> String {
    let Some(effect) = effect else {
        return "-".to_string();
    };
    let base = effect.effect_base();
    let mut text = format!(
        "{}:{}:{}{}:{}:{}:{}:{:016x}:{}",
        effect_name(effect),
        base.kind.get() as i32,
        b(base.stopped.get()),
        b(base.shown_this_frame.get()),
        f(base.priority.get()),
        base.reference_count.get(),
        b(effect.attached_instance().is_some()),
        fnv(&t(base.transform.get())),
        v(base.velocity.get())
    );
    if let Some(particles) = as_particle_effect(effect) {
        let base = particles.particle_effect_base();
        text += &format!(
            ":p{}{}{}{}{}:{}:{}:{}",
            b(base.alchemy_effect.borrow().is_some()),
            b(base.shown.get()),
            b(base.owns_alchemy.get()),
            b(base.owns_look.get()),
            b(base.started.get()),
            f(base.radius.get()),
            f(base.run_time_left.get()),
            f(base.lod.get())
        );
    }
    let any: &dyn Any = &**effect;
    if let Some(beam) = any.downcast_ref::<BeamEffect>() {
        text += &format!(
            ":b{}{}{}:{}:{}:{}:{}",
            b(beam.shown.get()),
            b(beam.hit.get()),
            b(beam.player_shot.get()),
            f(beam.radius),
            f(beam.elapsed.get()),
            f(beam.fade_time_left.get()),
            f(beam.pass_time.get())
        );
    }
    if let Some(flash) = any.downcast_ref::<FlashLight>() {
        text += &format!(
            ":f{}:{}:{}:{}:{}:{}",
            b(flash.headlight),
            f(flash.on_fraction.get()),
            f(flash.rate.get()),
            f(flash.phase.get()),
            f(flash.intensity.get()),
            light_text(
                flash
                    .light
                    .borrow()
                    .as_ref()
                    .map(|light| &**light as &dyn EngineLight)
            )
        );
    }
    text
}

pub fn instance_text(instance: &Rc<EffectInstance>) -> String {
    format!(
        "({} {} {} {})",
        instance
            .archetype
            .borrow()
            .as_ref()
            .map_or("-".to_string(), |archetype| format!(
                "{:08x}",
                archetype.nickname.get().id
            )),
        effect_text(instance.effect.borrow().as_ref()),
        sound_text(instance.sound.borrow().as_ref()),
        light_text(
            instance
                .light
                .borrow()
                .as_ref()
                .map(|light| &**light as &dyn EngineLight)
        )
    )
}

fn equip_text(equipment: &Rc<dyn ClientEquip>) -> String {
    let base = equipment.client_equip_base();
    let any: &dyn Any = &**equipment;
    let mut details = String::new();
    let mut name = "ClientEquip";
    let engine_sound = |sound: &RefCell<Option<Rc<EngineSource>>>| {
        sound_text(
            sound
                .borrow()
                .clone()
                .map(|sound| sound as Rc<dyn SoundSource>)
                .as_ref(),
        )
    };
    if let Some(engine) = any.downcast_ref::<ClientEngine>() {
        name = "ClientEngine";
        details += &format!(
            " {} {} {} {} {} {}",
            f(engine.effect_throttle.get()),
            f(engine.steady_time.get()),
            f(engine.cruise_time.get()),
            f(engine.character_loop_attenuation.get()),
            f(engine.max_speed),
            engine.cruise_state.get() as i32
        );
        for sound in [
            &engine.rumble,
            &engine.character_start,
            &engine.character_loop,
            &engine.engine_kill,
            &engine.cruise_start,
            &engine.cruise_loop,
            &engine.cruise_stop,
            &engine.cruise_disrupt,
            &engine.cruise_backfire,
        ] {
            details += &format!(" {}", engine_sound(sound));
        }
        for nozzle in engine.nozzles.borrow().iter() {
            details += &format!(
                " nozzle {} {} {}",
                nozzle.archetype_group,
                effect_text(nozzle.flame.effect.borrow().as_ref()),
                effect_text(nozzle.trail.effect.borrow().as_ref())
            );
        }
    } else if let Some(launcher) = equipment.as_client_launcher() {
        let base = launcher.client_launcher_base();
        name = if any.is::<ClientGun>() {
            "ClientGun"
        } else if any.is::<ClientCounterMeasureDropper>() {
            "ClientCounterMeasureDropper"
        } else {
            "ClientLauncher"
        };
        details += &format!(
            " {}{}{}{}{}{} {} {}",
            b(base.script.handle.borrow().is_some()),
            b(base.dry_fire_sound.is_some()),
            b(base.shot_sound.is_some()),
            b(base.constant_effect.is_some()),
            b(base.explosion.is_some()),
            b(base.sparks_archetype.is_some()),
            sound_text(base.one_shot_source.borrow().as_ref()),
            instance_text(&base.sparks)
        );
        for flash in base.flashes.borrow().iter() {
            details += &format!(
                " flash {}",
                effect_text(Some(&(flash.clone() as Rc<dyn Effect>)))
            );
        }
        if let Some(gun) = any.downcast_ref::<ClientGun>() {
            details += &format!(" turret {}", sound_text(gun.turret_sound.as_ref()));
        }
    } else if let Some(thruster) = any.downcast_ref::<ClientThruster>() {
        name = "ClientThruster";
        details += &format!(" {}", instance_text(&thruster.flame));
    } else if let Some(shield) = any.downcast_ref::<ClientShield>() {
        name = "ClientShield";
        details += &format!(
            " {}{}",
            b(shield.collapse_sound.borrow().is_some()),
            b(shield.rebuilt_sound.borrow().is_some())
        );
    } else if let Some(tractor) = any.downcast_ref::<ClientTractor>() {
        name = "ClientTractor";
        details += &format!(
            " {} {}",
            instance_text(&tractor.beam),
            instance_text(&tractor.operating)
        );
    } else if let Some(light) = any.downcast_ref::<ClientRunningLight>() {
        name = "ClientRunningLight";
        details += &format!(" {}", instance_text(&light.light));
    } else if let Some(attached) = any.downcast_ref::<ClientAttachedEffect>() {
        name = "ClientAttachedEffect";
        details += &format!(" {}", instance_text(&attached.effect));
    } else if let Some(inside) = any.downcast_ref::<ClientInternalEffect>() {
        name = "ClientInternalEffect";
        details += &format!(" {}", sound_text(inside.sound.borrow().as_ref()));
    } else if let Some(droid) = any.downcast_ref::<ClientRepairDroid>() {
        name = "ClientRepairDroid";
        details += &format!(" {}", instance_text(&droid.active_effect));
    } else if let Some(lane) = any.downcast_ref::<ClientTradeLaneEquip>() {
        name = "ClientTradeLaneEquip";
        details += &format!(
            " {} {} {}",
            f(lane.angle.get()),
            f(lane.speed.get()),
            lane.disable_count.get()
        );
    } else if any.is::<ClientCloakingDevice>() {
        name = "ClientCloakingDevice";
    }
    let id = base
        .equipment
        .borrow()
        .as_ref()
        .map_or(0, |equipment| equipment.get_id());
    format!(
        "{name}:{id}:{:08x}:{}{details}",
        base.destroyed_message.get(),
        b(base.separation_explosion.is_some())
    )
}

fn object_name(client: &Rc<dyn ClientGameObject>) -> &'static str {
    let any: &dyn Any = &**client;
    if any.is::<ClientShip>() {
        "ClientShip"
    } else if any.is::<ClientSolar>() {
        "ClientSolar"
    } else if any.is::<ClientBeam>() {
        "ClientBeam"
    } else if any.is::<ClientGuided>() {
        "ClientGuided"
    } else if any.is::<ClientMine>() {
        "ClientMine"
    } else if any.is::<ClientCounterMeasure>() {
        "ClientCounterMeasure"
    } else if any.is::<ClientLoot>() {
        "ClientLoot"
    } else if any.is::<ClientAsteroidDynamicAsteroid>() {
        "DynamicAsteroid"
    } else if any.is::<Debris>() {
        "Debris"
    } else {
        "?"
    }
}

pub fn dump_object(client: &Rc<dyn ClientGameObject>, detail: bool) {
    let base = client.client_game_object_base();
    let common = client.required_common_object();
    let simple = common.as_simple_object();
    let mut center = Vector::default();
    let radius = client.get_radius(&mut center);
    let mut text = format!(
        "{} {:08x} {} {:08x} hp {} r {} {}",
        base.kind as i32,
        client.get_id().value,
        object_name(client),
        common
            .get_archetype()
            .archetype_root_base()
            .nickname
            .get()
            .id,
        f(simple.map_or(-1.0, |simple| simple.get_hit_points())),
        f(radius),
        v(center)
    );
    text += &format!(
        " at {} v {} w {}",
        t(common.get_transform()),
        v(common.get_velocity()),
        v(common.get_angular_velocity())
    );
    text += &format!(
        " {}{} zone {} exp {} hits {}",
        b(client.is_vanished()),
        b(client.is_fused()),
        f(base.zone_immersion.get()),
        b(base.explosion.borrow().is_some()),
        base.hit_sounds.borrow().len()
    );
    for hit in base.hit_effects.borrow().iter() {
        text += &format!(" {}", effect_text(hit.as_ref()));
    }
    if let Some(ship) = client.as_client::<ClientShip>() {
        let thruster = ship
            .thruster_sound
            .borrow()
            .clone()
            .map(|sound| sound as Rc<dyn SoundSource>);
        text += &format!(
            " ship {} {}{}{} pilot {} {} thruster {} burn {}",
            ship.jump_state.get() as i32,
            b(ship.hull_hit.get()),
            b(ship.shield_hit.get()),
            b(ship.landing.get()),
            b(ship.pilot_archetype.borrow().is_some()),
            t(ship.pilot_transform.get()),
            sound_text(thruster.as_ref()),
            instance_text(&ship.atmosphere_burn_effect)
        );
        let progress = ship.lane_state.progress.get();
        text += &format!(
            " lane {}{}{}{}{}{}{} {} {}",
            b(ship.lane_state.lane.borrow().is_some()),
            b(progress.traveling),
            b(progress.entered),
            b(progress.splashed),
            b(progress.exited),
            b(progress.lane_side),
            b(progress.ring_side),
            instance_text(&ship.lane_state.lane_effect),
            instance_text(&ship.lane_state.tunnel_effect)
        );
    }
    if let Some(solar) = client.as_client::<ClientSolar>() {
        text += &format!(
            " solar {}{} {:08x}",
            b(solar.ring_active.get()),
            b(solar.jump_gate_effect.borrow().is_some()),
            solar.jump_effect.get().id
        );
    }
    if let Some(projectile) = as_projectile(client) {
        let base = projectile.client_projectile_base();
        text += &format!(
            " projectile {} {}",
            f(base.constant_effect_delay.get()),
            instance_text(&base.constant_effect)
        );
    }
    if let Some(beam) = client.as_client::<ClientBeam>() {
        let hit = beam
            .hit_effect
            .borrow()
            .clone()
            .map(|effect| effect as Rc<dyn Effect>);
        text += &format!(
            " beam {} {}",
            instance_text(&beam.trail),
            effect_text(hit.as_ref())
        );
    }
    if let Some(debris) = client.as_client::<Debris>() {
        text += &format!(
            " debris {} {} {} {} {}",
            debris.death_method.get() as i32,
            f(debris.lifetime_min.get()),
            f(debris.lifetime_max.get()),
            f(debris.lifetime_left.get()),
            b(debris.visible.get())
        );
    }
    line(&text);
    for instance in base.effects.instances.borrow().iter() {
        line(&format!("  effect {}", instance_text(instance)));
    }
    if let Some(equipped) = client.as_client_equipped_object() {
        if detail {
            for equipment in equipped
                .client_equipped_object_base()
                .client_equipment
                .borrow()
                .iter()
            {
                line(&format!("  equip {}", equip_text(equipment)));
            }
        }
        for fuse in equipped.client_equipped_object_base().fuses.borrow().iter() {
            let base = fuse.fuse_base();
            let burnings: Vec<String> = base
                .burnings
                .borrow()
                .iter()
                .map(|burning| {
                    format!(
                        "{}:{}:{}:{}",
                        burning.sub_object.get(),
                        f(burning.start.get()),
                        f(burning.low.get()),
                        f(burning.high.get())
                    )
                })
                .collect();
            line(&format!(
                "  fuse {:08x} {}{}{} {} {}",
                fuse.get_name().id,
                b(fuse.is_burning()),
                b(fuse.is_spent()),
                b(fuse.is_death_fuse()),
                f(base.lifetime.get()),
                burnings.join(",")
            ));
        }
    }
}

fn as_projectile(client: &Rc<dyn ClientGameObject>) -> Option<Rc<dyn ClientProjectile>> {
    if let Some(value) = client.as_client::<ClientBeam>() {
        return Some(value);
    }
    if let Some(value) = client.as_client::<ClientGuided>() {
        return Some(value);
    }
    if let Some(value) = client.as_client::<ClientMine>() {
        return Some(value);
    }
    client
        .as_client::<ClientCounterMeasure>()
        .map(|value| value as Rc<dyn ClientProjectile>)
}

pub const MOVING: [ObjectKind; 7] = [
    ObjectKind::Ship,
    ObjectKind::Beam,
    ObjectKind::Guided,
    ObjectKind::Mine,
    ObjectKind::Countermeasure,
    ObjectKind::Loot,
    ObjectKind::Object,
];

pub fn each_object(kind: ObjectKind) -> Vec<Rc<dyn ClientGameObject>> {
    let mut objects = Vec::new();
    let mut object = ObjectDatabase::first(kind);
    while let Some(current) = object {
        object = current.client_game_object_base().next.borrow().clone();
        objects.push(current);
    }
    objects
}

pub fn dump_objects(kinds: &[ObjectKind], detail: bool) {
    for kind in kinds {
        for object in each_object(*kind) {
            dump_object(&object, detail);
        }
    }
}

pub fn dump_sent() {
    for sent in SENT.with(|sent| sent.take()) {
        line(&format!("sent {sent}"));
    }
}

pub fn make_vibe(id: i32, faction: &str) -> i32 {
    ReputationVibe::ensure_exists(id);
    ReputationVibe::set_affiliation(id, Reputation::get_id(faction), false);
    ReputationVibe::set_rank(id, 5);
    if faction == "fc_lr_grp" {
        ReputationVibe::set_attitude_towards_player(id, -0.9);
    }
    id
}

pub fn set_player(ship: &str, loadout: &str) {
    Player::set_client_id(ClientId::new(1));
    Player::set_ship_id(ObjectId::new(0x101));
    Player::set_ship_archetype(Archetype::get_ship_id(IdString::new_name(Some(ship))));
    Player::set_hull_status(1.0);
    Player::set_reputation(make_vibe(1, "li_n_grp"));
    Player::set_equipment(EquipmentItemList::new_source(
        &Loadout::get(Loadout::get_id(Some(loadout)))
            .expect("a loadout")
            .equipment,
    ));
    Space::instance().create_player_ship();
}

pub fn client() -> Rc<liberty_client::GameClient> {
    liberty_client::GameClient::instance()
}

pub fn create_ship(id: u32, ship: &str, loadout: &str, faction: &str, position: Vector, yaw: f32) {
    let archetype = Archetype::require_ship(Archetype::get_ship_id(IdString::new_name(Some(ship))));
    let info = ShipCreateInfo::new();
    let base = &info.base;
    base.id.set(ObjectId::new(id));
    base.archetype_id.set(archetype.get_id());
    base.position.set(position);
    base.orientation.set(Quaternion::new(
        (yaw * 0.5).cos(),
        0.0,
        (yaw * 0.5).sin(),
        0.0,
    ));
    base.hit_points
        .set(archetype.archetype_root_base().hit_points.get() as i32);
    base.vibe.set(make_vibe(id as i32, faction));
    base.loadout.set(Loadout::get_id(Some(loadout)));
    let mut group = archetype
        .archetype_equipped_object_base()
        .collision_groups
        .borrow()
        .clone();
    while let Some(current) = group {
        base.collision_groups
            .borrow_mut()
            .push(CollisionGroupState {
                id: current.id.get(),
                health: 1.0,
            });
        group = current.next.borrow().clone();
    }
    client().send_create_ship(Player::client_id(), &info);
}

pub fn tick(delta: f32, traced: bool) {
    FrameTiming::set_clamped_delta(delta as f64);
    FrameTiming::set_total_time(FrameTiming::total_time() + delta as f64);
    FrameTiming::set_frame_count(FrameTiming::frame_count() + 1);
    ObjectDatabase::update(delta);
    AnimationDatabase::update(delta);
    PhysicsSystem::update(CurrentSystem::get_id(), delta);
    ObjectDatabase::move_beams(delta);
    CollisionPass::update();
    TradeLane::update_all(delta);
    GameLightBase::update_lights(delta);
    GameLightBase::build_tree();
    let camera = Space::instance().camera.borrow().clone();
    if let Some(camera) = &camera {
        camera.update(delta);
    }
    CurrentSystem::update(delta);
    ModelLibraryRegister::update(delta);
    if let Some(camera) = &camera {
        draw(camera, traced);
    }
    ObjectDatabase::remove_gone();
    ObjectDatabase::update_remote(delta);
}

fn draw(camera: &Rc<dyn GameCamera>, traced: bool) {
    let pipeline = RenderHost::pipeline();
    let trace = Rc::new(RefCell::new(DrawTrace::new()));
    if traced {
        pipeline.borrow_mut().set_trace(Some(trace.clone()));
    }
    pipeline.borrow_mut().begin_scene();
    camera.setup();
    camera.render_own();
    pipeline.borrow_mut().end_scene();
    pipeline.borrow_mut().present();
    if !traced {
        return;
    }
    pipeline.borrow_mut().set_trace(None);
    let trace = trace.borrow();
    if std::env::var("C4_TRACE").is_ok() {
        for entry in trace.lines() {
            line(&format!("draw: {entry}"));
        }
    } else {
        line(&format!(
            "draws {} {:016x}",
            trace.lines().len(),
            fnv(&trace.lines().join("\n"))
        ));
    }
}

fn camera_name(camera: &Rc<dyn GameCamera>) -> &'static str {
    let any: &dyn Any = &**camera;
    if any.is::<FirstPersonCamera>() {
        "FirstPersonCamera"
    } else if any.is::<ThirdPersonCamera>() {
        "ThirdPersonCamera"
    } else if any.is::<TurretCamera>() {
        "TurretCamera"
    } else if any.is::<RearViewCamera>() {
        "RearViewCamera"
    } else if any.is::<SpaceDeathCamera>() {
        "DeathCamera"
    } else if any.is::<StaticCamera>() {
        "StaticCamera"
    } else if any.is::<ScriptCamera>() {
        "ScriptCamera"
    } else if any.is::<StaticDockingCamera>() {
        "StaticDockingCamera"
    } else {
        "?"
    }
}

pub fn heading(camera: &Rc<dyn GameCamera>) {
    line(&format!("-- {}", camera_name(camera)));
}

pub fn dump_camera() {
    let camera = Space::instance().camera.borrow().clone();
    if let Some(camera) = camera {
        let base = camera.game_camera_base();
        let engine = camera.engine_camera_base();
        line(&format!(
            "camera {} {} v {} fov {} {} clip {} {} clear {},{},{} {}{}",
            camera_name(&camera),
            t(Transform::new(camera.orientation(), camera.position())),
            v(camera.get_velocity()),
            f(camera.fov_x()),
            f(camera.fov_y()),
            f(camera.z_near()),
            f(camera.z_far()),
            base.clear_red.get(),
            base.clear_green.get(),
            base.clear_blue.get(),
            b(engine.cut.get()),
            b(camera.is_finished())
        ));
    }
}

pub fn dump_music() {
    line(&format!(
        "music {} {:08x} {} {} {} {}",
        CurrentSystem::music_category() as i32,
        CurrentSystem::current_music(),
        b(CurrentSystem::crossfading()),
        f(CurrentSystem::crossfade_time()),
        f(CurrentSystem::time_since_scanner_check()),
        b(CurrentSystem::static_hostile_on_scanner())
    ));
}

pub fn dump_lists() {
    let mut text = "effects".to_string();
    for list in EffectSystem::with_lists(|lists| lists.borrow().clone()) {
        let mut count = 0;
        let mut link = list.tail.borrow().clone();
        while let Some(current) = link {
            count += 1;
            link = current.previous.borrow().clone();
        }
        text += &format!(" {count}");
    }
    text += &format!(
        " beams {} random {}",
        BeamEffect::alive_count(),
        f(GameRandom::next_single())
    );
    line(&text);
}

pub fn dump(setup: &Setup, scenario: &str) {
    start_game(setup);
    seed(1234);
    TestDriver::set_gun_aim(Some(Vector::new(0.0, 0.0, 0.0)));
    HudCameraBase::set_visit_timer(-1.0e9);
    scenarios::run(setup, scenario);
    dump_sent();
}
