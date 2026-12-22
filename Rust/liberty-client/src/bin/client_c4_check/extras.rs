use crate::Setup;
use crate::scenarios::*;
use crate::world::*;
use liberty_audio::SoundSourceState;
use liberty_client::audio::ClientSoundManager;
use liberty_client::common::*;
use liberty_client::flight::*;
use liberty_client::screens::Player;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::*;
use liberty_game::server::CreateGuidedPacket;
use liberty_game::server::DestroyType;
use liberty_game::server::IClient;
use liberty_game::server::SimpleObjectUpdateInfo;
use std::rc::Rc;

pub fn run(setup: &Setup, scenario: &str) {
    match scenario {
        "effects" => all_effects(setup),
        "explosions" => explosions(setup),
        "sounds" => sounds(setup),
        "extras" => extras(setup),
        _ => panic!("unknown scenario"),
    }
}

fn all_archetypes() -> Vec<Rc<EffectArchetype>> {
    EffectArchetype::with_effects(|effects| effects.borrow().values().cloned().collect())
}

fn all_effects(setup: &Setup) {
    enter(setup, "li01", open_space());
    third_person();
    tick(STEP, false);
    let player = player_ship();
    let owner: Rc<dyn SpaceObject> = player.clone();
    for (index, archetype) in all_archetypes().into_iter().enumerate() {
        let instance = EffectInstance::new();
        let made = if index % 2 == 0 {
            let transform = Transform::from_translation(Vector::new(0.0, 0.0, -40.0));
            CreateEffectFactory::basic().create_archetype_owner_engine_instance(
                Some(&archetype),
                Some(&owner),
                player.get_instance().as_ref(),
                transform,
                Some(&instance),
            )
        } else {
            let transform =
                Transform::from_translation(player.get_position() + Vector::new(0.0, 5.0, -60.0));
            CreateEffectFactory::basic().create_archetype(
                Some(&archetype),
                transform,
                Vector::new(0.0, 3.0, 0.0),
                Some(&instance),
            )
        };
        line(&format!(
            "effect {:08x} {} {} {}",
            archetype.nickname.get().id,
            archetype.effect_type.get() as i32,
            b(made),
            instance_text(&instance)
        ));
        for number in 0..3 {
            tick(0.05, number == 2);
            line(&format!(
                "  {} {}",
                b(instance.alive()),
                instance_text(&instance)
            ));
        }
        instance.set_strength(0.5);
        instance.stop();
        instance.release();
        player.client_game_object_base().effects.purge();
    }
    dump_lists();
    let beams: Vec<Rc<BeamArchetype>> =
        BeamArchetype::with_beams(|beams| beams.borrow().values().cloned().collect());
    for beam in beams {
        for shot in [false, true] {
            let effect = BeamEffect::new(EffectType::CodeProjectileEffect);
            let archetype = EffectArchetype::new();
            *archetype.beam_effect.borrow_mut() = Some(beam.clone());
            let started = effect.start_effect(Some(&archetype));
            effect.player_shot.set(shot);
            effect.set_speed(500.0);
            effect.attach(
                Some(&owner),
                player.get_instance().as_ref(),
                Transform::from_translation(Vector::new(0.0, 2.0, -50.0)),
            );
            let shown: Rc<dyn Effect> = effect.clone();
            line(&format!(
                "beam {} {} {}",
                beam.nickname.borrow().value(),
                b(started),
                effect_text(Some(&shown))
            ));
            tick(0.05, true);
            tick(0.05, true);
            line(&format!("  {}", effect_text(Some(&shown))));
            effect.stop();
            effect.release();
        }
    }
    dump_lists();
}

fn explosions(setup: &Setup) {
    enter(setup, "li01", open_space());
    create_ship(
        0x201,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        open_space() + Vector::new(10.0, 0.0, -150.0),
        0.8,
    );
    third_person();
    let target = find(0x201, ObjectKind::Ship).expect("the target");
    let all: Vec<(u32, Rc<ArchetypeExplosion>)> = Archetype::with_explosions(|explosions| {
        explosions
            .borrow()
            .iter()
            .map(|(id, explosion)| (*id, explosion.clone()))
            .collect()
    });
    for (index, (id, explosion)) in all.into_iter().enumerate() {
        if (index + 1) % 3 != 0 && explosion.innards_debris_count.get() <= 0.0 {
            continue;
        }
        if explosion.process.get() != ExplosionProcess::None {
            line(&format!("explosion {id:08x} changes the object"));
            continue;
        }
        ExplosionResources::add_reference(Some(&explosion));
        line(&format!(
            "explosion {id:08x} {} {}",
            explosion.process.get() as i32,
            f(explosion.innards_debris_count.get())
        ));
        target
            .client_game_object_base()
            .actions
            .add(Some(&ExplosionAction::create(
                &explosion,
                &target,
                target.get_position(),
            )));
        for number in 0..12 {
            tick(0.1, number % 6 == 1);
        }
        dump_lists();
        dump_objects(&[ObjectKind::Object], false);
        ExplosionResources::release(Some(&explosion));
    }
    play(20, true, 10, |_| {});
}

fn state_text(sound: Option<Rc<dyn SoundSource>>) -> String {
    let Some(sound) =
        sound.filter(|sound| sound.sound_source_base().sound_archetype.borrow().is_some())
    else {
        return "-".to_string();
    };
    let mut state = SoundSourceState::new(sound.audio_source());
    sound.describe(&mut state);
    let vector =
        |value: liberty_audio::Vector3| format!("{},{},{}", f(value.x), f(value.y), f(value.z));
    format!(
        "{}{}{} {} {} {} {} {} {} {} {} {}",
        b(state.is_on),
        b(state.is_3d),
        b(state.is_looping),
        f(state.attenuation),
        f(state.pitch),
        f(state.pan),
        vector(state.position),
        f(state.min_distance),
        f(state.max_distance),
        vector(state.velocity),
        state.cone.inside,
        state.cone.outside
    )
}

fn sounds(setup: &Setup) {
    ClientSoundManager::set_current(Some(ClientSoundManager::new()));
    enter(setup, "li01", open_space());
    create_ship(
        0x201,
        "pi_fighter",
        "fc_lr_pi_fighter_loadout01",
        "fc_lr_grp",
        open_space() + Vector::new(10.0, 0.0, -300.0),
        0.0,
    );
    let player = player_ship();
    let player_client: Rc<dyn ClientGameObject> = player.clone();
    let guns = ids(&common(&player_client), EquipType::Gun);
    let thrusters = ids(&common(&player_client), EquipType::Thruster);
    third_person();
    play(240, true, 10, |tick| {
        if tick == 1 {
            camera(Space::instance().first_person.clone());
        }
        if tick == 100 {
            third_person();
        }
        if tick == 20 || tick == 120 {
            player.toggle_item(thrusters[0], true, Player::client_id());
            player.toggle_thrusters(true, Player::client_id());
        }
        if tick == 50 || tick == 150 {
            player.toggle_thrusters(false, Player::client_id());
        }
        if (60..80).contains(&tick) && tick % 4 == 0 {
            player.fire_weapons(
                &guns,
                guns.len() as u32,
                Some(player.get_position() + Vector::new(0.0, 0.0, -500.0)),
                Player::client_id(),
            );
        }
        engine(tick);
        if tick % 10 == 0 {
            line(&format!(
                "thruster {}",
                state_text(
                    player
                        .thruster_sound
                        .borrow()
                        .clone()
                        .map(|sound| sound as Rc<dyn SoundSource>)
                )
            ));
            for equipment in player
                .client_equipped_object_base()
                .client_equipment
                .borrow()
                .iter()
            {
                if let Some(engine) = equipment.downcast::<ClientEngine>() {
                    let text = |sound: &std::cell::RefCell<Option<Rc<EngineSource>>>| {
                        state_text(
                            sound
                                .borrow()
                                .clone()
                                .map(|sound| sound as Rc<dyn SoundSource>),
                        )
                    };
                    line(&format!("rumble {}", text(&engine.rumble)));
                    line(&format!("loop {}", text(&engine.character_loop)));
                    line(&format!("cruise {}", text(&engine.cruise_loop)));
                }
            }
        }
    });
}

fn extras(setup: &Setup) {
    enter(setup, "li01", open_space());
    create_ship(
        0x201,
        "li_elite",
        "MSN04_Nomad_Liberty_Heavy_Fighter_Pursuer",
        "fc_n_grp",
        open_space() + Vector::new(10.0, 0.0, -150.0),
        0.8,
    );
    create_ship(
        0x202,
        "li_fighter",
        "MSN01b_Epsilon",
        "li_n_grp",
        open_space() + Vector::new(-150.0, 20.0, -200.0),
        0.4,
    );
    third_person();
    let player = player_ship();
    let player_client: Rc<dyn ClientGameObject> = player.clone();
    let player_object: Rc<dyn SpaceObject> = player.clone();
    let cloaked = find(0x201, ObjectKind::Ship).expect("the cloaked ship");
    let friend = find(0x202, ObjectKind::Ship).expect("the friend");
    let cloaks = ids(&common(&cloaked), EquipType::CloakingDevice);
    line(&format!("cloaks {}", join(&cloaks)));
    let missile = Archetype::get_equipment_id(IdString::new_name(Some("missile01_mark01_ammo")));
    let planet = find_solar(ObjectType::Planet, |_| true);
    for scale in [0.0, 0.5, 0.7, 1.0] {
        ClientSolar::set_lod_scale(scale);
    }
    play(200, true, 10, |tick| {
        if tick == 5 || tick == 60 {
            for cloak in &cloaks {
                cloaked.toggle_item(*cloak, tick == 5, ClientId::none());
            }
        }
        if tick == 20 {
            let packet = CreateGuidedPacket::new();
            packet.id.set(ObjectId::new(0x301));
            packet.archetype_id.set(missile);
            packet
                .position
                .set(player.get_position() + Vector::new(0.0, 0.0, -60.0));
            packet.orientation.set(Quaternion::new(0.0, 0.0, 1.0, 0.0));
            packet.target_id.set(player.get_id());
            packet.target_sub_object.set(SubObjectIds::ROOT);
            packet.owner_id.set(friend.get_id());
            client().send_create_guided(Player::client_id(), &packet);
        }
        if tick > 20
            && tick < 60
            && let Some(guided) = find(0x301, ObjectKind::Guided)
        {
            let update = SimpleObjectUpdateInfo::new();
            update.object_id.set(guided.get_id());
            update.position.set(
                player.get_position() + Vector::new(0.0, 0.0, -60.0 + (tick - 20) as f32 * 4.0),
            );
            update.direction.set(Quaternion::new(0.0, 0.0, 1.0, 0.0));
            update.timestamp.set(tick as f32 * STEP);
            update.throttle.set(1.0);
            client().send_update_object(Player::client_id(), &update);
        }
        if tick == 65 {
            let contact = CollisionContact::new();
            contact.position.set(planet.get_position());
            contact.normal.set(Vector::new(0.0, 1.0, 0.0));
            contact.impulse.set(Vector::new(0.0, 9000.0, 0.0));
            planet.hit_by_object(&contact, SubObjectIds::ROOT, &player_client);
            friend.hit_by_object(&contact, SubObjectIds::ROOT, &player_client);
            friend.collide(&contact, &player_client, SubObjectIds::ROOT);
            player.hit_object(&friend, SubObjectIds::ROOT);
        }
        if tick == 70 {
            let gun = ids(&common(&friend), EquipType::Gun)[0];
            friend.set_remote_gun_target(gun, player.get_id(), SubObjectIds::ROOT);
            friend.set_gun_target(
                gun,
                Some(&player_object),
                SubObjectIds::ROOT,
                ClientId::none(),
            );
            let others: [Rc<dyn SpaceObject>; 2] = [cloaked.clone(), friend.clone()];
            player.tractor_all(&others);
            player.tractor_object(Some(&others[1]));
            line(&format!(
                "single {}",
                friend.tractor_single(0, Some(&player_object), ClientId::none()) as i32
            ));
            let cargo = EquipmentItemVector::new();
            let result = friend.scan_cargo(&player_object, &cargo) as i32;
            line(&format!("scan {result} {}", cargo.equip.borrow().len()));
        }
        if tick == 80 {
            let up = Vector::new(0.0, 1.0, 0.0);
            let beside = Vector::new(1.0, 2.0, 3.0);
            for effect in all_archetypes().into_iter().take(10) {
                player.add_hit_effect(
                    friend.get_id(),
                    Some(&effect),
                    player.get_position() + beside,
                    up,
                );
                player.add_impact_effect(
                    Some(&effect),
                    player.get_position(),
                    up,
                    Vector::new(3.0, 0.0, 40.0),
                    None,
                );
                friend.add_hit_effect(
                    player.get_id(),
                    Some(&effect),
                    friend.get_position() + beside,
                    up,
                );
            }
        }
        if tick == 100 {
            SpaceDust::set_detail(0.0);
        }
        if tick == 110 {
            SpaceDust::set_detail(0.6);
            EffectSystem::set_minimum_priority(0.4);
        }
        if tick == 120 {
            EffectSystem::set_minimum_priority(0.0);
            friend.destroy(DestroyType::Fuse);
            CurrentSystem::set_star_sphere_detail(0.6);
        }
        dump_sent();
    });

    let mut loaded = Vec::new();
    for file in [
        "ships\\liberty\\li_elite\\li_elite.cmp",
        "solar\\dockable\\jump_gatel.cmp",
        "solar\\dockable\\docking_ringx2_lod.cmp",
    ] {
        let animations = ModelAnimations::new();
        let instance =
            ModelLoader::load_instance(Some(file), Some(&animations), None, Some(&mut loaded));
        let names: Vec<String> = animations
            .names
            .borrow()
            .iter()
            .map(|name| name.clone().unwrap_or_default())
            .collect();
        let durations: Vec<String> = animations
            .durations
            .borrow()
            .iter()
            .map(|duration| f(*duration))
            .collect();
        let count = animations.count.get();
        line(&format!(
            "model {file} {} {count} {} {} {} {}",
            b(instance.is_some()),
            names.join(","),
            durations.join(","),
            animations.find(Some("no such")),
            if count != 0 {
                animations.find(Some(&names[0]))
            } else {
                -2
            }
        ));
        if count != 0 {
            let mut script = animations.create_script_instance(instance.as_ref(), 0);
            line(&format!("script {}", b(script.is_some())));
            animations.release_script(&mut script);
            line(&format!("script {}", b(script.is_some())));
        }
        animations.delete();
        line(&format!("model {}", animations.count.get()));
        if let Some(instance) = instance {
            instance.destroy();
        }
    }
}
