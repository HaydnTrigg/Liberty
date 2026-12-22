use crate::Setup;
use crate::more::every;
use crate::scenarios::*;
use crate::world::*;
use liberty_client::common::*;
use liberty_client::flight::*;
use liberty_client::interface::WindowManager;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::file_systems::FileSystem;
use liberty_game::common::*;
use liberty_graphics::DrawTrace;
use liberty_rendering::interop::RenderHost;
use std::cell::RefCell;
use std::rc::Rc;

fn traced(name: &str, body: impl FnOnce()) {
    let pipeline = RenderHost::pipeline();
    let trace = Rc::new(RefCell::new(DrawTrace::new()));
    pipeline.borrow_mut().set_trace(Some(trace.clone()));
    pipeline.borrow_mut().begin_scene();
    body();
    pipeline.borrow_mut().end_scene();
    pipeline.borrow_mut().present();
    pipeline.borrow_mut().set_trace(None);
    for entry in trace.borrow().lines() {
        line(&format!("{name}: {entry}"));
    }
}

pub fn run(setup: &Setup) {
    enter(setup, "li01", open_space());
    create_ship(
        0x201,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        open_space() + Vector::new(0.0, 0.0, -150.0),
        0.8,
    );
    create_ship(
        0x202,
        "li_cruiser",
        "li_n_li_cruiser",
        "li_n_grp",
        open_space() + Vector::new(-400.0, 20.0, -900.0),
        0.4,
    );
    third_person();
    play(3, false, 5, |_| {});
    boxes();
    draws();
    speaker();
    effects();
    census(setup);
}

fn camera() -> Rc<dyn IRenderCamera> {
    Space::instance().required_camera()
}

fn boxes() {
    let camera = camera();
    for id in [0x101, 0x201, 0x202] {
        let ship = find(id, ObjectKind::Ship).expect("a ship");
        for shields in [false, true] {
            let instance_box = InstanceBox::new();
            instance_box.set(ship.get_instance().as_ref(), ship.get_transform(), shields);
            let mut center = Vector::default();
            instance_box.get_sphere(&mut center);
            line(&format!(
                "box {id:x} {} {} {}",
                v(instance_box.get_min()),
                v(instance_box.get_max()),
                v(center)
            ));
            let radius =
                instance_box.get_instance_sphere(ship.get_instance().as_ref(), &mut center);
            line(&format!("sphere {} {}", f(radius), v(center)));
        }
    }
    let ignore = player_ship().required_common_object();
    for row in 0..12 {
        for column in 0..16 {
            let result = PickResult::pick_screen(
                Some(&camera),
                column as f32 * 64.0 + 7.0,
                row as f32 * 64.0 + 9.0,
                Some(&ignore),
                true,
            );
            let object = result
                .object
                .borrow()
                .clone()
                .map_or("-".to_string(), |object| {
                    format!(
                        "{:08x}",
                        object
                            .as_simple_object()
                            .expect("a simple object")
                            .get_id()
                            .value
                    )
                });
            line(&format!(
                "pick {column} {row} {object} {} {}",
                b(result.instance.borrow().is_some()),
                f(result.distance.get())
            ));
        }
    }
    for step in 0..40 {
        let cell = GroupCell::new();
        cell.position
            .set(Vector::new(step as f32 * 10.0, 20.0, 5.0));
        cell.half_height.set(4.0);
        cell.normal.set(Vector::new(0.6, 0.0, 0.8));
        cell.update_fade(
            Vector::new(100.0, 0.0, 50.0 + step as f32),
            20.0,
            60.0,
            200.0,
            300.0,
        );
        line(&format!(
            "cell {} {}",
            f(cell.fade.get()),
            b(cell.facing.get())
        ));
    }
    line(&format!(
        "math {} {}",
        f(SpaceMath::heading_angle(0.3, -0.7)),
        v(ColorMath::modulate(
            Vector::new(0.5, 0.6, 0.7),
            Vector::new(0.2, 0.9, 1.5)
        ))
    ));
}

fn draws() {
    let camera = camera();
    let flash = SubObjectFlash::new();
    for step in 0..6 {
        flash.update(0.11, if step < 3 { 1 } else { 40 });
        line(&format!(
            "flash {} {}",
            flash.sub_object.get(),
            f(flash.time_left.get())
        ));
        let mut place = Vector::new(100.3 + step as f32, 200.7, 0.0);
        traced("flash", || flash.draw(Some(&camera), &mut place));
    }

    let arrow = DamageArrow::new(Some("interface\\hud\\hud_damagetop.3db"), 90.0);
    line(&format!("arrow {}", b(arrow.model.instance().is_some())));
    DamageArrow::add_light(&arrow, 0.6);
    for _ in 0..4 {
        traced("arrow", || {
            arrow.draw(Rgba {
                r: 200,
                g: 30,
                b: 20,
                a: 255,
            })
        });
        DamageArrow::fade(&arrow, 0.2);
        line(&format!("arrow {}", f(arrow.light_left.get())));
    }
    DamageArrow::add_light(&arrow, 5.0);
    line(&format!("arrow {}", f(arrow.light_left.get())));
    arrow.delete();

    let batch = VertexBatch::new();
    *batch.pipeline.borrow_mut() = Some(RenderHost::pipeline());
    batch.reset();
    traced("batch", || {
        let begun = batch.begin(6);
        for step in 0..6 {
            let step = step as f32;
            batch.set_color(step * 0.3, 0.5, 1.0, 0.25 * step);
            batch.set_texture_coordinates(step * 0.1, 1.0 - step * 0.1);
            batch.vertex(step, step * 2.0, -10.0);
        }
        batch.end();
        line(&format!(
            "batch {} {} {:08x}",
            b(begun),
            batch.vertex_count.get(),
            batch.color.get()
        ));
    });
}

fn speaker() {
    let speaker = CommSpeaker::new();
    let view = &speaker.view;
    view.open();
    line(&format!(
        "view {}{}",
        b(view.is_open()),
        b(view.shown.get())
    ));
    view.finish();
    view.layout(&WindowManager::camera());
    let rect = view.static_rect.get();
    let corners: Vec<String> = view
        .corners
        .borrow()
        .iter()
        .map(|corner| t(*corner))
        .collect();
    line(&format!(
        "view {} {},{},{},{} {}",
        f(view.progress.get()),
        rect.left,
        rect.top,
        rect.right,
        rect.bottom,
        corners.join(" / ")
    ));
    view.corner_model
        .load(Some("interface\\hud\\hud_damagetop.3db"), None, false);
    traced("frame", || speaker.draw_frame());
    traced("corners", || view.draw());
    speaker.close_view();
    view.finish();
    line(&format!(
        "view {}{} {}",
        b(view.is_open()),
        b(view.shown.get()),
        f(view.progress.get())
    ));
    for y in [-40.0, -1.0, 0.0, 0.05, 3.0, 200.0] {
        for x in [-100.0, -2.0, 0.0, 0.05, 7.0] {
            line(&format!(
                "pan {} {}",
                f(speaker.get_pan(x, y, -50.0)),
                f(speaker.get_pan(x, y, 0.5))
            ));
        }
    }

    let ducking = CommDucking::new();
    for step in 0..60 {
        if step == 3 || step == 5 {
            ducking.hold();
        }
        if step == 20 || step == 30 {
            ducking.release();
        }
        line(&format!(
            "duck {} {}",
            f(ducking.fade(0.05)),
            f(ducking.fade_time_left.get())
        ));
    }

    let message = RadioMessage::new();
    message.sender.set(ObjectId::new(0x201));
    message.receiver.set(ObjectId::new(0x101));
    message.voice.set(NicknameId::create(Some("NNVoice")));
    message.line_count.set(2);
    message.lines.borrow_mut()[0] = NicknameId::create(Some("dock_granted"));
    message.lines.borrow_mut()[1] = NicknameId::create(Some("cannot_dock"));
    line(&format!(
        "radio {}{}",
        b(message.from_player()),
        b(message.to_player())
    ));
    speaker.speak(&message, true, false, true);
    let voice = speaker.comm_voice_base();
    line(&format!(
        "lines {} {} {:08x} {:08x} {}",
        voice.lines.borrow().len(),
        b(voice.waits_for_sender.get()),
        speaker.sender.get().value,
        speaker.last_line.get(),
        f(voice.silent_time_left.get())
    ));
    for _ in 0..5 {
        let done = speaker.update_message(1.0);
        line(&format!(
            "message {} {} {} {}",
            b(done),
            voice.lines.borrow().len(),
            f(voice.silent_time_left.get()),
            b(speaker.speaking.get())
        ));
    }
    CommVoice::delete(&*speaker);

    let inbox = RadioInbox::player();
    for step in 0..18 {
        message.line_count.set(step);
        inbox.push(&message);
    }
    let popped = RadioMessage::new();
    line(&format!(
        "inbox {} {}",
        inbox.count.get(),
        b(RadioInbox::others().peek(&popped))
    ));
    while inbox.peek(&popped) {
        inbox.pop(&popped);
        line(&format!(
            "popped {} {:08x}",
            popped.line_count.get(),
            popped.lines.borrow()[1]
        ));
    }
}

fn effects() {
    let camera = camera();
    let player = player_ship();
    let velocity = Vector::new(1.0, 0.0, 0.0);
    for name in [
        "tlr_player_exit",
        "tlr_player_splash",
        "gf_tlr_player_exit",
        "fx_player_nuke",
        "explosion_starflier",
    ] {
        let made = CreateEffectFactory::camera().create(
            IdString::new_name(Some(name)),
            Transform::from_translation(player.get_position()),
            velocity,
            None,
        );
        line(&format!("camera effect {name} {}", b(made)));
    }
    let mut flashes = 0;
    let all: Vec<Rc<EffectArchetype>> =
        EffectArchetype::with_effects(|effects| effects.borrow().values().cloned().collect());
    for effect in all {
        let id = effect.nickname.get().id;
        if effect.visual_effect.borrow().is_some() && flashes < 12 && id.is_multiple_of(5) {
            let made = CreateEffectFactory::camera().create_archetype(
                Some(&effect),
                Transform::from_translation(player.get_position()),
                velocity,
                None,
            );
            line(&format!("camera effect {id:08x} {}", b(made)));
            flashes += 1;
        }
    }
    for archetype in every(Archetype::enumerate_equipment) {
        let object = archetype
            .archetype_root_base()
            .client_object
            .borrow()
            .clone();
        let Some(light) =
            object.and_then(|object| ArchetypeClient::cast_object::<ArchetypeClientLight>(&object))
        else {
            continue;
        };
        for head in [false, true] {
            let lamp = FlashLight::new(head);
            let made = lamp.init(light.clone());
            let owner: Rc<dyn SpaceObject> = player.clone();
            lamp.attach(
                Some(&owner),
                player.get_instance().as_ref(),
                Transform::from_translation(Vector::new(1.0, 2.0, 3.0)),
            );
            let mut center = Vector::default();
            let radius = lamp.get_sphere(&mut center);
            if head {
                lamp.update(0.1, &camera);
                let light = lamp.light.borrow().clone();
                if let Some(light) = light {
                    light.update(0.1);
                }
            }
            let effect: Rc<dyn Effect> = lamp.clone();
            line(&format!(
                "lamp {:08x} {} {} {} {}",
                archetype.archetype_root_base().nickname.get().id,
                b(made),
                f(radius),
                v(center),
                effect_text(Some(&effect))
            ));
            lamp.stop();
            lamp.release();
        }
    }
    play(12, false, 3, |_| {});
}

fn census(setup: &Setup) {
    let path = FileSystem::join(&setup.output, "census.tmp");
    let census = CensusWriter::create(&path).expect("the census opens");
    EffectTypes::write_census(&census);
    DebrisType::write_census(&census);
    EffectSystem::write_census(&census);
    GateTunnel::write_census(&census);
    JumpEffect::write_census(&census);
    LightAnimations::census_animations(&census);
    census.close();
    append(&String::from_utf8_lossy(
        &FileSystem::read_all_bytes(&path).expect("the census"),
    ));
    FileSystem::delete_file(&path).expect("the census");

    Space::instance().switch_camera(None, false);
    DepthSort::shutdown();
    CurrentSystem::unload(None);
    ClientFuseDatabase::shutdown_default();
    JumpEffect::unload();
    GateTunnel::unload_all();
    EffectSystem::remove_all();
    dump_lists();
    GameLightBase::clear_tree();
    GameLightBase::release_lights();
    LightAnimations::free_animations();
    line(&format!("lights [{}]", light_list()));
}
