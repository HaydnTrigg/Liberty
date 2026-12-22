use crate::Setup;
use liberty_client::CommandLine;
use liberty_client::common::ArchetypeClientIniSound;
use liberty_client::common::ArchetypeClientSoundArchetype;
use liberty_client::common::ArchetypeClientVoiceArchetype;
use liberty_client::common::DisplayMode;
use liberty_client::common::EngineCamera;
use liberty_client::common::EngineCameraBase;
use liberty_client::common::EngineLight;
use liberty_client::common::EngineLightBase;
use liberty_client::common::FrameTiming;
use liberty_client::common::Graph;
use liberty_client::common::GraphElementType;
use liberty_client::common::GraphLibrary;
use liberty_client::common::GraphRange;
use liberty_client::common::ObjectHandle;
use liberty_client::common::ObjectHandleBase;
use liberty_client::common::RayPick;
use liberty_client::common::Rgb;
use liberty_client::common::Sound;
use liberty_client::common::SoundClass;
use liberty_client::common::SoundSource;
use liberty_client::common::SoundSource3D;
use liberty_client::common::SoundSource3DBase;
use liberty_client::common::SoundSourceBase;
use liberty_client::common::SoundStreamedSource;
use liberty_client::common::SoundViewMode;
use liberty_client::common::VoiceProfile;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::profile::ProfileFile;
use liberty_game::common::CensusWriter;
use liberty_game::common::IdString;
use liberty_graphics::PipelineLight;
use liberty_graphics::RenderPipeline;
use liberty_graphics::textures::TextureLibrary;
use liberty_platform::LightType;
use liberty_rendering::interop::RenderHost;
use liberty_thorn::D3DColorValue;
use liberty_thorn::D3DLight;
use std::fmt::Write;
use std::rc::Rc;

fn f(value: f32) -> String {
    if value.is_nan() {
        "nan".to_string()
    } else {
        format!("{:08x}", value.to_bits())
    }
}

fn d(value: f64) -> String {
    format!("{:016x}", value.to_bits())
}

fn v(value: Vector) -> String {
    format!("{} {} {}", f(value.x), f(value.y), f(value.z))
}

fn m(value: Matrix3) -> String {
    format!(
        "{} | {} | {}",
        v(value.get_i()),
        v(value.get_j()),
        v(value.get_k())
    )
}

fn t(value: Transform) -> String {
    format!("{} | {}", m(value.orientation), v(value.translation))
}

fn b(value: bool) -> &'static str {
    if value { "1" } else { "0" }
}

fn turned() -> Transform {
    Transform::new(
        Matrix3::new(
            [0.8660254, 0.0, 0.5],
            [0.0, 1.0, 0.0],
            [-0.5, 0.0, 0.8660254],
        ),
        Vector::new(10.0, -5.0, 100.0),
    )
}

pub fn dump(setup: &Setup, out: &mut String) {
    let census_path = setup.path("engine-census.tmp");
    let census = CensusWriter::create(&census_path).expect("census");
    guard(out, "sound config", |_| {
        Sound::read_config(&DataFolder::path("audio\\SoundCFG.ini"))
    });
    Sound::write_config_census(&census);
    for voices in setup.values("voices") {
        VoiceProfile::load_file(&DataFolder::path(&voices));
    }
    VoiceProfile::write_census(&census);
    for igraph in setup.values("igraph") {
        GraphLibrary::load(&DataFolder::path(&igraph));
    }
    GraphLibrary::write_census(&census);
    census.close();
    out.push_str(&String::from_utf8_lossy(
        &FileSystem::read_all_bytes(&census_path).expect("census"),
    ));
    FileSystem::delete_file(&census_path).expect("census");

    dump_voices(out);
    dump_graphs(out);
    dump_display_modes(out);
    dump_cameras(out);
    dump_ray_picks(out);
    dump_frame_timing(out);
    dump_sounds(out);
    dump_object_handle(out);
    dump_lights(setup, out);
    guard(out, "sound archetypes", |out| {
        dump_sound_archetypes(setup, out)
    });
}

fn guard(out: &mut String, name: &str, dump: impl FnOnce(&mut String)) {
    let mut part = String::new();
    if std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| dump(&mut part))).is_err() {
        let _ = writeln!(part, "{} panicked", name);
    }
    out.push_str(&part);
}

fn dump_sound_archetypes(setup: &Setup, out: &mut String) {
    out.push_str("[sound archetypes]\n");
    for sounds in setup.values("sounds") {
        ArchetypeClientIniSound::load_file(&DataFolder::path(&sounds), false);
    }
    let all: Vec<(u32, Rc<ArchetypeClientIniSound>)> =
        ArchetypeClientIniSound::with_sounds(|sounds| {
            sounds
                .borrow()
                .iter()
                .map(|(id, sound)| (*id, sound.clone()))
                .collect()
        });
    let step = (all.len() / 60).max(1);
    for (index, (id, sound)) in all.iter().enumerate() {
        if index % step != 0 {
            continue;
        }
        let nickname = IdString { id: *id };
        let found = ArchetypeClientIniSound::find(nickname);
        let same = found.as_ref().is_some_and(|found| {
            Rc::ptr_eq(
                found,
                &(sound.clone() as Rc<dyn ArchetypeClientSoundArchetype>),
            )
        });
        let source: Rc<dyn SoundSource> = if sound.is_streamed() {
            SoundStreamedSource::new()
        } else {
            SoundSourceBase::new_rc(true)
        };
        let base = source.sound_source_base();
        *base.sound_archetype.borrow_mut() = sound.get_lod_sound();
        base.r#type.set(sound.get_sound_type());
        base.pitch.set(7.0);
        source.set_volume(-3.0);
        source.update_priority(Vector::new(1.0, 2.0, 3.0));
        let lod = base
            .sound_archetype
            .borrow()
            .as_ref()
            .map_or("none".to_string(), |lod| {
                format!(
                    "{:08x}",
                    lod.archetype_client_sound_archetype_base()
                        .nickname
                        .get()
                        .id
                )
            });
        let _ = write!(
            out,
            "sound {:08x} found={} streamed={} lod={}",
            id,
            b(same),
            b(sound.is_streamed()),
            lod
        );
        let _ = write!(
            out,
            " att={} shift={} min={} class={} priority={}",
            f(source.attenuation()),
            f(source.pitch_shift()),
            f(source.min_distance()),
            base.r#type.get() as i32,
            f(base.priority.get())
        );
        *base.sound_archetype.borrow_mut() = None;
        source.release();
        let played = Sound::play(found.as_ref(), None, false);
        let _ = writeln!(
            out,
            " played={} count={}",
            b(played),
            Sound::count_playing(found.as_ref())
        );
    }
    if let Some((id, _)) = all.first() {
        Sound::play_music(IdString { id: *id }, true, -1.0);
    }
    let mut music: Option<Rc<dyn SoundSource>> = None;
    let has_music = Sound::get_music(&mut music);
    let _ = writeln!(
        out,
        "music={} sources={}",
        b(has_music),
        Sound::source_count()
    );
}

fn dump_voices(out: &mut String) {
    out.push_str("[voices]\n");
    let voices: Vec<(u32, Rc<VoiceProfile>)> = VoiceProfile::with_voices(|voices| {
        voices
            .borrow()
            .iter()
            .map(|(id, voice)| (*id, voice.clone()))
            .collect()
    });
    for (id, voice) in voices.iter().take(8) {
        let found = VoiceProfile::find(*id).is_some_and(|found| Rc::ptr_eq(&found, voice));
        let _ = writeln!(
            out,
            "voice {:08x} name={} found={} scripts={} open={}",
            id,
            voice.get_name(),
            b(found),
            voice.get_scripts().len(),
            b(!voice.utf_path.borrow().is_empty())
        );
        let lines: Vec<_> = voice
            .lines
            .borrow()
            .iter()
            .take(4)
            .map(|(id, line)| (*id, line.clone()))
            .collect();
        for (line_id, line) in &lines {
            let found = voice.find_line(*line_id).is_some_and(|found| {
                Rc::ptr_eq(
                    &found,
                    &(line.clone() as Rc<dyn ArchetypeClientSoundArchetype>),
                )
            });
            let lod = line.get_lod_sound().is_some_and(|lod| {
                Rc::ptr_eq(
                    &lod,
                    &(line.clone() as Rc<dyn ArchetypeClientSoundArchetype>),
                )
            });
            let _ = writeln!(
                out,
                "  line {:08x} file={} own={} found={} type={} att={} pri={} min={} max={} streamed={} flat={} pitch={} refs={} lod={}",
                line_id,
                voice.get_file(*line_id),
                line.get_file(),
                b(found),
                line.get_sound_type() as i32,
                line.get_attenuation(),
                line.get_priority(),
                f(line.get_min_distance()),
                f(line.get_max_distance()),
                b(line.is_streamed()),
                b(line.is2d_sound()),
                f(line.get_pitch()),
                line.get_reference_count(),
                b(lod)
            );
        }
    }
    let _ = writeln!(
        out,
        "missing={}",
        b(VoiceProfile::find(0x12345678).is_none())
    );
}

fn dump_graphs(out: &mut String) {
    out.push_str("[graphs]\n");
    let ranges = [
        GraphRange::new(true, 0.0, 1.0),
        GraphRange::new(false, -1.0, 3.0),
        GraphRange::new(true, 2.0, 2.5),
        GraphRange::new(false, 0.0, 0.3),
    ];
    let inputs = [
        -1.0f32, 0.0, 0.1, 0.25, 0.5, 0.75, 0.999, 1.0, 1.5, 2.25, 10.0, 123.4,
    ];
    for range in &ranges {
        let _ = write!(
            out,
            "range {} {} {}:",
            b(range.clamp),
            f(range.low.get()),
            f(range.high.get())
        );
        for input in inputs {
            let _ = write!(
                out,
                " {}/{}",
                f(range.wrap(input)),
                f(range.normalize(input))
            );
        }
        out.push('\n');
    }

    let graphs = GraphLibrary::with_graphs(|graphs| graphs.borrow().clone());
    for graph in &graphs {
        let _ = writeln!(
            out,
            "graph {} refs={}",
            graph.get_name(),
            graph.reference_count.get()
        );
        for input in inputs {
            let _ = write!(
                out,
                "  {}: {} {:08x}",
                f(input),
                f(graph.get_value(input, None)),
                graph.get_packed(input, None)
            );
            for range in &ranges {
                let _ = write!(
                    out,
                    " {} {:08x}",
                    f(graph.get_value(input, Some(range))),
                    graph.get_packed(input, Some(range))
                );
            }
            out.push('\n');
        }
    }
    let name = graphs
        .first()
        .map(|graph| graph.get_name().to_uppercase())
        .unwrap_or_default();
    let _ = writeln!(out, "find={}", b(GraphLibrary::find(Some(&name)).is_some()));
    if let Some(graph) = graphs.first() {
        graph.release();
        let _ = writeln!(out, "refs after release={}", graph.reference_count.get());
    }
}

fn dump_display_modes(out: &mut String) {
    out.push_str("[display modes]\n");
    let lines = [
        "",
        "-f",
        "+f -m800",
        "-w -b",
        "+b -M1024",
        "-mfoo",
        "-m512 junk -m320",
        "--x +F",
        "-",
        "+",
        "-m",
        "x -W -f -B",
    ];
    for line in lines {
        let command_line = CommandLine::new();
        command_line.parse(line);
        let mode = DisplayMode::new();
        mode.parse(&command_line);
        let copy = DisplayMode::duplicate(&mode);
        let _ = writeln!(
            out,
            "'{}': {}x{} color={} depth={} stencil={} present={} buffers={} flip={} full={}",
            line,
            copy.width.get(),
            copy.height.get(),
            copy.color_bpp.get(),
            copy.depth_bpp.get(),
            copy.stencil_bpp.get(),
            copy.present_interval.get(),
            copy.buffer_count.get(),
            b(copy.flip.get()),
            copy.window_mode.get().name()
        );
    }
}

fn dump_camera(out: &mut String, camera: &Rc<EngineCameraBase>) {
    let _ = writeln!(
        out,
        "  center {} {} half {} {} ppu {} {}",
        f(camera.center_x.get()),
        f(camera.center_y.get()),
        f(camera.half_width.get()),
        f(camera.half_height.get()),
        f(camera.pixels_per_unit_x.get()),
        f(camera.pixels_per_unit_y.get())
    );
    let _ = writeln!(
        out,
        "  right {} top {} fov {} {} {} {}",
        v(camera.right.get()),
        v(camera.top.get()),
        f(camera.half_fov_x.get()),
        f(camera.half_fov_y.get()),
        f(camera.fov_x()),
        f(camera.fov_y())
    );
    let _ = writeln!(
        out,
        "  aspect {} {} clip {} {} {} {} proj {} {}",
        f(camera.aspect_ratio.get()),
        f(camera.aspect()),
        f(camera.near_clip.get()),
        f(camera.far_clip.get()),
        f(camera.z_near()),
        f(camera.z_far()),
        f(camera.horizontal_projection_constant()),
        f(camera.vertical_projection_constant())
    );
    let pane = camera.pane();
    let _ = writeln!(
        out,
        "  pane {} {} {} {} position {} orientation {}",
        pane.left,
        pane.top,
        pane.right,
        pane.bottom,
        v(camera.position()),
        m(camera.orientation())
    );
    let _ = writeln!(
        out,
        "  inverse {} velocity {}",
        t(camera.inverse_transform()),
        v(camera.get_velocity())
    );
}

fn dump_cameras(out: &mut String) {
    out.push_str("[cameras]\n");
    let camera = EngineCameraBase::new_rc();
    out.push_str("default\n");
    dump_camera(out, &camera);
    let setups = [
        (
            ViewPane::new(0, 0, 639, 479),
            35.0f32,
            false,
            3.0f32,
            250000.0f32,
            Transform::identity(),
        ),
        (
            ViewPane::new(0, 0, 1023, 767),
            50.5,
            false,
            1.0,
            10000.0,
            turned(),
        ),
        (
            ViewPane::new(10, 20, 809, 619),
            30.0,
            true,
            2.5,
            5000.0,
            turned(),
        ),
        (
            ViewPane::new(0, 0, 1919, 1079),
            70.0,
            false,
            0.5,
            100000.0,
            Transform::from_translation(Vector::new(-3.0, 4.0, 5.0)),
        ),
    ];
    let screens = [
        (0.0f32, 0.0f32),
        (320.0, 240.0),
        (100.0, 400.0),
        (639.0, 479.0),
        (1500.0, 20.0),
    ];
    let worlds = [
        Vector::new(0.0, 0.0, -10.0),
        Vector::new(5.0, 3.0, -100.0),
        Vector::new(-50.0, 20.0, -30.0),
        Vector::new(0.0, 0.0, 5.0),
        Vector::new(1.0, 1.0, -2.9),
        Vector::new(12.0, -4.0, 80.0),
    ];
    let views = [
        (Vector::new(0.0, 0.0, -10.0), 1.0f32),
        (Vector::new(0.0, 0.0, -2.0), 0.5),
        (Vector::new(100.0, 0.0, -10.0), 5.0),
        (Vector::new(0.0, 0.0, -300000.0), 10.0),
        (Vector::new(0.0, 0.0, -249995.0), 10.0),
        (Vector::new(3.0, 3.0, -5.0), 1.0),
        (Vector::new(0.0, 0.0, 1.0), 5.0),
        (Vector::new(-7.0, 6.0, -12.0), 4.0),
        (Vector::new(0.0, 40.0, -60.0), 2.0),
    ];
    let render_camera: Rc<dyn IRenderCamera> = camera.clone();
    for (index, (pane, fov, vertical, near, far, transform)) in setups.into_iter().enumerate() {
        let _ = writeln!(out, "setup {}", index);
        camera.set_clip(near, far);
        camera.set_viewport(pane);
        if vertical {
            camera.set_fov_y(fov);
        } else {
            camera.set_fov_x(fov);
        }
        camera.set_transform(transform);
        dump_camera(out, &camera);
        for (x, y) in screens {
            let mut world = Vector::default();
            let near = camera.screen_to_point(&mut world, x, y);
            let _ = writeln!(
                out,
                "  screen {} {}: view {} point {} {}",
                f(x),
                f(y),
                v(camera.screen_to_view(x, y)),
                v(world),
                f(near)
            );
        }
        for world in worlds {
            let (mut screen_x, mut screen_y, mut depth) = (-1.0f32, -1.0f32, -1.0f32);
            let visible = camera.point_to_screen(&mut screen_x, &mut screen_y, &mut depth, world);
            let mut screen = Vector::new(-2.0, -2.0, -2.0);
            let vector = camera.vector_to_screen(&mut screen, world);
            let _ = writeln!(
                out,
                "  world {}: {} {} {} {} {} {} sphere {} {}",
                v(world),
                b(visible),
                f(screen_x),
                f(screen_y),
                f(depth),
                b(vector),
                v(screen),
                b(EngineCameraBase::is_sphere_visible(
                    Some(&render_camera),
                    world,
                    1.0
                )),
                b(EngineCameraBase::is_sphere_visible(
                    Some(&render_camera),
                    world,
                    50.0
                ))
            );
        }
        out.push_str("  visibility");
        for (position, radius) in views {
            let _ = write!(
                out,
                " {}",
                camera.object_visibility(position, radius) as i32
            );
        }
        out.push('\n');
    }
    let _ = writeln!(
        out,
        "parameters {} {} {} {} {} {}",
        b(camera.set_parameter(Some("fovx"), Some("70"))),
        b(camera.set_parameter(Some("FOVY"), Some("40.5"))),
        b(camera.set_parameter(Some("znear"), Some("2.5"))),
        b(camera.set_parameter(Some("ZFar"), Some("12345.5"))),
        b(camera.set_parameter(Some("other"), Some("1"))),
        b(camera.set_parameter(None, Some("1")))
    );
    dump_camera(out, &camera);
    camera.set_pane(ViewPane::new(5, 5, 104, 54));
    dump_camera(out, &camera);
}

fn dump_ray_picks(out: &mut String) {
    out.push_str("[ray picks]\n");
    let pick = RayPick::new();
    let rays = [
        (Vector::new(0.0, 0.0, 0.0), Vector::new(0.0, 0.0, -10.0)),
        (Vector::new(1.0, 2.0, 3.0), Vector::new(-4.0, 5.0, 60.0)),
        (
            Vector::new(10.0, -5.0, 100.0),
            Vector::new(10.0, -5.0, 99.0),
        ),
    ];
    let spheres = [
        (Vector::new(0.0, 0.0, -20.0), 2.0f32),
        (Vector::new(3.0, 0.0, -5.0), 1.0),
        (Vector::new(0.0, 0.0, 10.0), 4.0),
        (Vector::new(0.5, 0.0, -1.0), 10.0),
    ];
    for (start, target) in rays {
        pick.set_ray(start, target);
        let _ = writeln!(
            out,
            "ray {} {} hits={} {}",
            v(pick.origin.get()),
            v(pick.direction.get()),
            pick.hits.get(),
            f(pick.nearest_negative_cosine.get())
        );
        for (center, radius) in spheres {
            for transform in [Transform::identity(), turned()] {
                let mut ray_point = Vector::new(9.0, 9.0, 9.0);
                let mut sphere_point = Vector::new(8.0, 8.0, 8.0);
                let cosine = RayPick::closest(
                    pick.origin.get(),
                    pick.direction.get(),
                    center,
                    radius,
                    &mut ray_point,
                    &mut sphere_point,
                    transform,
                );
                let _ = writeln!(
                    out,
                    "  closest {} {} {}",
                    f(cosine),
                    v(ray_point),
                    v(sphere_point)
                );
            }
        }
        let first = pick.pick(None, 100.0);
        let second = pick.pick(None, 0.0);
        let _ = writeln!(
            out,
            "  pick {} {} hits={} {}",
            b(first),
            b(second),
            pick.hits.get(),
            f(pick.nearest_negative_cosine.get())
        );
    }
}

fn dump_frame_timing(out: &mut String) {
    out.push_str("[frame timing]\n");
    let _ = writeln!(
        out,
        "cap {} total {} frames {}",
        f(FrameTiming::frame_rate_cap()),
        d(FrameTiming::total_time()),
        FrameTiming::frame_count()
    );
    FrameTiming::set_clamped_delta(0.025);
    let _ = write!(out, "delta {}", d(FrameTiming::get_delta()));
    for frame in 0..4 {
        FrameTiming::set_frame_count(frame);
        let begun = FrameTiming::begin_render();
        let _ = write!(out, " {} {}", b(begun), d(FrameTiming::get_delta()));
    }
    out.push('\n');
    FrameTiming::pause();
    FrameTiming::pause();
    let _ = write!(
        out,
        "paused {} {}",
        d(FrameTiming::get_delta()),
        FrameTiming::pause_count()
    );
    FrameTiming::unpause();
    FrameTiming::unpause();
    let _ = writeln!(
        out,
        " {} {}",
        d(FrameTiming::get_delta()),
        FrameTiming::pause_count()
    );
    let _ = write!(
        out,
        "suspended {} {}",
        b(FrameTiming::is_suspended()),
        b(FrameTiming::is_game_suspended())
    );
    FrameTiming::suspend(true);
    let _ = write!(
        out,
        " {} {} {}",
        b(FrameTiming::is_suspended()),
        b(FrameTiming::is_game_suspended()),
        FrameTiming::suspend_count()
    );
    FrameTiming::suspend(false);
    let _ = writeln!(
        out,
        " {} {}",
        b(FrameTiming::is_suspended()),
        FrameTiming::suspend_count()
    );
    FrameTiming::set_frame_count(0);
    FrameTiming::set_clamped_delta(0.0);
}

fn dump_source(out: &mut String, name: &str, source: &dyn SoundSource) {
    let base = source.sound_source_base();
    let _ = write!(
        out,
        "  {}: att {} pitch {} min {} max {} paused {} on {} loop {} 3d {}",
        name,
        f(source.attenuation()),
        f(source.pitch_shift()),
        f(source.min_distance()),
        f(source.max_distance()),
        b(source.is_paused()),
        b(source.is_on()),
        b(source.is_looping()),
        b(source.is3_d())
    );
    let _ = writeln!(
        out,
        " volume {} pan {} pitchvalue {} priority {} refs {} type {} faded {} instance {}",
        f(base.volume.get()),
        f(base.pan.get()),
        f(base.pitch.get()),
        f(base.priority.get()),
        base.reference_count.get(),
        base.r#type.get() as i32,
        b(source.is_faded_out()),
        b(source.get_instance().is_none())
    );
}

fn dump_sounds(out: &mut String) {
    out.push_str("[sounds]\n");
    let levels = [-96.0f32, -50.0, -10.0, -3.0, 0.0, 2.0];
    for level in levels {
        for target in levels {
            for (seconds, time_left) in [(0.1f32, 0.5f32), (0.25, 0.2), (0.1, -1.0), (0.016, 3.0)] {
                let mut left = time_left;
                let mut result = 77.0f32;
                let stepped = Sound::fade_step(level, target, seconds, &mut left, &mut result);
                let _ = writeln!(
                    out,
                    "fade {} {} {} {}: {} {} {}",
                    f(level),
                    f(target),
                    f(seconds),
                    f(time_left),
                    b(stepped),
                    f(left),
                    f(result)
                );
            }
        }
    }
    let volumes = [
        -1.0f32, 0.0, 0.001, 0.0012886, 0.0013, 0.1, 0.5, 0.75, 1.0, 1.5,
    ];
    out.push_str("volume");
    for volume in volumes {
        let _ = write!(out, " {}", f(Sound::volume_to_level(volume)));
    }
    out.push('\n');
    out.push_str("clamp");
    for volume in [-200.0f32, -96.0, -95.9, -10.0, 0.0, 0.5] {
        let _ = write!(out, " {}", f(Sound::clamp_volume(volume)));
    }
    out.push('\n');

    for mode in [
        SoundViewMode::None,
        SoundViewMode::CutScene,
        SoundViewMode::Cockpit,
    ] {
        Sound::set_view_mode(mode);
        let (level, fade_time, music_fade_time) = Sound::get_ducking_defaults();
        let _ = writeln!(
            out,
            "ducking {}: {} {} {}",
            mode as i32,
            f(level),
            f(fade_time),
            f(music_fade_time)
        );
    }
    Sound::duck_begin();
    Sound::duck_begin();
    let _ = write!(
        out,
        "duck {} {} {}",
        Sound::duck_count(),
        f(Sound::duck_target()),
        f(Sound::duck_time_left())
    );
    Sound::duck_end();
    let _ = write!(out, " {} {}", Sound::duck_count(), f(Sound::duck_target()));
    Sound::duck_end();
    let _ = writeln!(
        out,
        " {} {} {}",
        Sound::duck_count(),
        f(Sound::duck_target()),
        f(Sound::duck_time_left())
    );
    Sound::set_duck_time_left(-1.0);
    Sound::fade_music(-5.0, 1.0);
    Sound::fade_ambience(-5.0, 1.0);
    let _ = writeln!(out, "playing {}", Sound::count_playing(None));

    let sources_before = Sound::source_count();
    let flat = SoundSourceBase::new_rc(true);
    let positional = SoundSource3DBase::new_rc();
    let streamed = SoundStreamedSource::new();
    let _ = writeln!(out, "sources {} {}", sources_before, Sound::source_count());
    dump_source(out, "flat", &*flat);
    dump_source(out, "positional", &*positional);
    dump_source(out, "streamed", &*streamed);

    for volume in [-200.0f32, 5.0, -12.5] {
        flat.set_volume(volume);
        streamed.set_volume(volume);
        let _ = writeln!(
            out,
            "set volume {}: {} {} {} {}",
            f(volume),
            f(flat.volume.get()),
            f(streamed.base.volume.get()),
            f(streamed.fade_target.get()),
            f(streamed.fade_time_left.get())
        );
    }
    for pan in [150.0f32, -30.0, -1000.0] {
        flat.set_pan(pan);
        streamed.set_pan(pan);
        let _ = writeln!(
            out,
            "set pan {}: {} {}",
            f(pan),
            f(flat.pan.get()),
            f(streamed.base.pan.get())
        );
    }
    for pitch in [-250.0f32, 12.0] {
        flat.set_pitch(pitch);
        let _ = writeln!(out, "set pitch {}: {}", f(pitch), f(flat.pitch.get()));
    }
    flat.set_loop(true);
    let _ = write!(
        out,
        "loop {} finished {}",
        b(flat.is_looping()),
        b(flat.is_finished())
    );
    flat.set_loop(false);
    let _ = writeln!(
        out,
        " {} length {}",
        b(flat.is_finished()),
        flat.get_length()
    );

    Sound::set_music_volume(0.5);
    Sound::set_ambience_volume(0.25);
    Sound::set_effects_volume(0.9);
    Sound::set_interface_volume(0.0);
    Sound::set_voice_volume(1.0);
    Sound::set_duck_level(-4.5);
    let flat_source: Rc<dyn SoundSource> = flat.clone();
    for mode in [
        SoundViewMode::None,
        SoundViewMode::Outside,
        SoundViewMode::Cockpit,
        SoundViewMode::CutScene,
    ] {
        Sound::set_view_mode(mode);
        for inside in [false, true] {
            flat.inside.set(inside);
            let _ = write!(out, "class {} {}:", mode as i32, b(inside));
            for r#type in [
                SoundClass::Effect,
                SoundClass::Interface,
                SoundClass::Voice,
                SoundClass::Music,
                SoundClass::Ambience,
                SoundClass::DuckedVoice,
            ] {
                flat.r#type.set(r#type);
                let _ = write!(out, " {}", f(Sound::class_attenuation(&flat_source)));
            }
            let _ = writeln!(out, " view {}", f(flat.get_view_attenuation(mode)));
        }
    }
    flat.inside.set(false);
    flat.r#type.set(SoundClass::Effect);
    Sound::set_duck_level(0.0);
    Sound::set_view_mode(SoundViewMode::None);
    Sound::set_music_volume(1.0);
    Sound::set_ambience_volume(1.0);
    Sound::set_effects_volume(1.0);
    Sound::set_voice_volume(1.0);
    Sound::set_interface_volume(1.0);

    let ears = [
        Vector::new(0.0, 0.0, 0.0),
        Vector::new(100.0, -20.0, 5.0),
        Vector::new(1.0, 0.5, 0.25),
    ];
    SoundSource::set_position(&*positional, Vector::new(3.0, 4.0, 12.0));
    SoundSource::set_velocity(&*positional, Vector::new(1.0, -2.0, 0.5));
    let _ = write!(out, "cone {}", b(positional.has_cone()));
    positional.set_cone_angles(30.0, 90.0);
    let _ = write!(out, " {}", b(positional.has_cone()));
    positional.set_cone_angles(0.0, 360.0);
    let _ = writeln!(out, " {}", b(positional.has_cone()));
    for ear in ears {
        flat.set_volume(-12.5);
        flat.update_priority(ear);
        let flat_priority = flat.priority.get();
        flat.set_volume(-200.0);
        flat.update_priority(ear);
        let frame = positional.update_frame(ear, 0.5);
        let stream = streamed.update_frame(ear, 0.5);
        let _ = writeln!(
            out,
            "ear {}: flat {} {} positional {} {} {} streamed {} {} {}",
            v(ear),
            f(flat_priority),
            f(flat.priority.get()),
            b(frame),
            f(positional.base.priority.get()),
            v(positional.position.get()),
            b(stream),
            f(streamed.base.priority.get()),
            f(streamed.base.volume.get())
        );
    }
    streamed.fade(-50.0, 2.0);
    streamed.stop_when_faded.set(true);
    let _ = write!(
        out,
        "faded {} {} {}",
        b(streamed.is_faded_out()),
        f(streamed.fade_target.get()),
        f(streamed.fade_time_left.get())
    );
    streamed.set_volume(-60.0);
    let _ = writeln!(
        out,
        " {} {}",
        b(streamed.is_faded_out()),
        b(streamed.is_finished())
    );
    dump_source(out, "flat", &*flat);
    dump_source(out, "positional", &*positional);
    dump_source(out, "streamed", &*streamed);

    positional.add_ref();
    positional.release();
    let _ = write!(out, "refs {}", positional.base.reference_count.get());
    flat.release();
    positional.release();
    streamed.release();
    let _ = writeln!(out, " sources {}", Sound::source_count());
}

fn dump_object_handle(out: &mut String) {
    out.push_str("[object handle]\n");
    let handle = ObjectHandleBase::new_rc();
    let mut center = Vector::new(5.0, 5.0, 5.0);
    let radius = handle.get_bounding_sphere(&mut center);
    let _ = writeln!(
        out,
        "valid {} position {} orientation {} transform {} sphere {} {}",
        b(handle.is_valid()),
        v(handle.get_position()),
        m(handle.get_orientation()),
        t(handle.get_transform()),
        f(radius),
        v(center)
    );
    handle.set_position(Vector::new(1.0, 2.0, 3.0));
    handle.update_instance();
    let _ = writeln!(
        out,
        "after {} {}",
        b(handle.is_valid()),
        v(handle.get_position())
    );
}

fn color(value: D3DColorValue) -> String {
    format!(
        "{} {} {} {}",
        f(value.r),
        f(value.g),
        f(value.b),
        f(value.a)
    )
}

fn dump_d3d_light(out: &mut String, light: D3DLight) {
    let _ = write!(
        out,
        "    d3d type {} diffuse {} specular {}",
        light.r#type.0,
        color(light.diffuse),
        color(light.specular)
    );
    let _ = write!(
        out,
        " ambient {} position {} direction {}",
        color(light.ambient),
        v(light.position),
        v(light.direction)
    );
    let _ = writeln!(
        out,
        " range {} falloff {} attenuation {} {} {} theta {} phi {}",
        f(light.range),
        f(light.falloff),
        f(light.constant_attenuation),
        f(light.linear_attenuation),
        f(light.quadratic_attenuation),
        f(light.theta),
        f(light.phi)
    );
}

fn dump_pipeline_light(out: &mut String, pipeline: &PipelineLight) {
    let light = pipeline.values();
    let vector4 = |value: liberty_graphics::numerics::Vector4| {
        format!(
            "{} {} {} {}",
            f(value.x),
            f(value.y),
            f(value.z),
            f(value.w)
        )
    };
    let vector3 = |value: liberty_graphics::numerics::Vector3| {
        format!("{} {} {}", f(value.x), f(value.y), f(value.z))
    };
    let _ = write!(
        out,
        "    pipeline live {} enabled {} type {} diffuse {}",
        b(pipeline.is_live()),
        b(pipeline.enabled()),
        light.r#type.0,
        vector4(light.diffuse)
    );
    let _ = write!(
        out,
        " specular {} ambient {}",
        vector4(light.specular),
        vector4(light.ambient)
    );
    let _ = write!(
        out,
        " position {} direction {}",
        vector3(light.position),
        vector3(light.direction)
    );
    let _ = writeln!(
        out,
        " range {} falloff {} attenuation {} {} {} theta {} phi {}",
        f(light.range),
        f(light.falloff),
        f(light.constant_attenuation),
        f(light.linear_attenuation),
        f(light.quadratic_attenuation),
        f(light.theta),
        f(light.phi)
    );
}

fn dump_light(out: &mut String, name: &str, light: &Rc<EngineLightBase>) {
    let _ = write!(
        out,
        "  {}: type {} owned {} animated {} added {} enabled {} active {} fixed {}",
        name,
        light.r#type.get().0,
        b(light.effect_owned.get()),
        b(light.animated.get()),
        b(light.added_to_pipeline.get()),
        b(light.enabled.get()),
        b(light.active.get()),
        b(light.has_fixed_values.get())
    );
    let _ = writeln!(
        out,
        " color {} range {} period {} curves {}{}{} transform {} direction {}",
        v(light.color.get()),
        f(light.get_range()),
        f(light.color_period.get()),
        b(light.ambient_curve.borrow().is_some()),
        b(light.attenuation_curve.borrow().is_some()),
        b(light.color_curve.borrow().is_some()),
        t(light.transform.get()),
        v(light.get_direction())
    );
    dump_d3d_light(out, light.light.get());
    dump_pipeline_light(out, &light.pipeline_light);
}

fn dump_lights(setup: &Setup, out: &mut String) {
    out.push_str("[lights]\n");
    let names = [
        Some("AMBIENT"),
        Some("point"),
        Some("Cone"),
        Some("directional"),
        Some("bogus"),
        None,
    ];
    out.push_str("names");
    for name in names {
        let _ = write!(out, " {}", EngineLightBase::type_from_name(name).0);
    }
    out.push('\n');
    let _ = write!(
        out,
        "parse {} {}",
        v(EngineLightBase::parse_vector("1, 2.5, -3")),
        v(EngineLightBase::parse_vector("7"))
    );
    let _ = writeln!(
        out,
        " black {} {}",
        b(EngineLightBase::is_black(Vector::new(0.001, 0.001, 0.001))),
        b(EngineLightBase::is_black(Vector::new(0.002, 0.001, 0.001)))
    );

    let pipeline = if ProfileFile::open_dacom(&FileSystem::join(&setup.exe, "dacom.ini")) {
        RenderPipeline::create(ProfileFile::dacom().section("RenderPipeline"))
    } else {
        None
    };
    let Some(pipeline) = pipeline else {
        out.push_str("pipeline none\n");
        return;
    };
    let textures = TextureLibrary::new(
        ProfileFile::dacom().section("TextureLibrary"),
        ProfileFile::dacom().section("TextureFormatMaps"),
        &pipeline,
    );
    RenderHost::start(&pipeline, &textures);
    let _ = writeln!(
        out,
        "view space {}",
        b(RenderHost::pipeline().borrow().view_space_lights())
    );
    EngineLightBase::set_ambient(Rgb {
        r: 10,
        g: 20,
        b: 30,
    });
    let mut ambient = [0u8; 3];
    EngineLightBase::get_ambient(&mut ambient);
    let states_ambient = RenderHost::pipeline().borrow_mut().states().ambient;
    let _ = writeln!(
        out,
        "ambient {} {} {} {:08x}",
        ambient[0], ambient[1], ambient[2], states_ambient
    );

    let graphs = GraphLibrary::with_graphs(|graphs| graphs.borrow().clone());
    let curve_of = |r#type: GraphElementType| {
        graphs
            .iter()
            .find(|graph| graph.curve.r#type.get() == r#type)
            .map(|graph| graph.get_name())
    };
    let float_curve = curve_of(GraphElementType::Float);
    let color_curve = curve_of(GraphElementType::Color);
    let _ = writeln!(
        out,
        "curves {} {}",
        float_curve.as_deref().unwrap_or(""),
        color_curve.as_deref().unwrap_or("")
    );
    FrameTiming::set_total_time(1.25);

    let camera = EngineCameraBase::new_rc();
    camera.set_viewport(ViewPane::new(0, 0, 799, 599));
    camera.set_transform(turned());
    let camera: Rc<dyn IRenderCamera> = camera;
    let points = [
        Vector::new(0.0, 0.0, 0.0),
        Vector::new(10.0, 20.0, -30.0),
        Vector::new(400.0, 0.0, 0.0),
        Vector::new(15.0, 25.0, -20.0),
    ];
    let types = [
        LightType::Point,
        LightType::Spot,
        LightType::Directional,
        LightType::Ambient,
        LightType(7),
    ];
    let mut lights: Vec<Rc<EngineLightBase>> = Vec::new();
    for r#type in types {
        let _ = writeln!(out, "light {}", r#type.0);
        let light = EngineLightBase::new_rc(r#type);
        lights.push(light.clone());
        dump_light(out, "new", &light);
        light.set_falloff(500.0);
        light.set_position(Vector::new(10.0, 20.0, -30.0));
        light.set_orientation(turned().orientation);
        light.set_cone(40.0);
        light.set_attenuation(1.0, 0.01, 0.0001);
        dump_light(out, "set", &light);
        let enabled = light.enable();
        let _ = writeln!(out, "  enable {}", b(enabled));
        dump_light(out, "enabled", &light);
        let mut direction = Vector::new(1.0, -1.0, 0.5);
        direction.normalize();
        light.set_direction(direction);
        light.set_range(800.0);
        light.update_light();
        light.read_value("pos", "12, 22, -32");
        light.read_value("RANGE", "650");
        light.read_value("attenuation", "0.5, 0.02, 0.0003");
        light.read_value("direction", "0, -2, 1");
        light.read_value("unknown", "1");
        dump_light(out, "moved", &light);
        for point in points {
            let mut distance = -5.0f32;
            let toward = light.get_direction_point_distance(Some(point), &mut distance);
            let mut color = Vector::new(-1.0, -1.0, -1.0);
            let changed = light.get_color(distance, &mut color);
            let mut lit = Vector::new(-1.0, -1.0, -1.0);
            let mut shared = Vector::new(0.1, 0.2, 0.3);
            let mut shade = Vector::new(-1.0, -1.0, -1.0);
            light.illuminate(point, &mut lit, &mut shared, &mut shade);
            let _ = writeln!(
                out,
                "  point {}: reaches {} direction {} {} color {} {} illuminate {} {} {}",
                v(point),
                b(light.reaches(point, 5.0)),
                v(toward),
                f(distance),
                b(changed),
                v(color),
                v(lit),
                v(shared),
                v(shade)
            );
        }
        let mut ambient_share = Vector::new(0.1, 0.1, 0.1);
        light.update_for_view(
            Some(&camera),
            Some(Vector::new(1.0, 2.0, 3.0)),
            &mut ambient_share,
        );
        dump_light(out, "viewed", &light);
        let _ = writeln!(out, "  ambient share {}", v(ambient_share));
    }

    out.push_str("curved\n");
    let point_light = EngineLightBase::new_rc(LightType::Point);
    let spot_light = EngineLightBase::new_rc(LightType::Spot);
    let ambient_light = EngineLightBase::new_rc(LightType::Ambient);
    lights.extend([
        point_light.clone(),
        spot_light.clone(),
        ambient_light.clone(),
    ]);
    point_light.set_falloff(300.0);
    spot_light.set_falloff(200.0);
    ambient_light.set_falloff(1000.0);
    point_light.enable();
    spot_light.enable();
    ambient_light.enable();
    if let Some(float_curve) = &float_curve {
        point_light.set_curve(Some(float_curve));
        ambient_light.read_value("ambient_curve", float_curve);
        spot_light.read_value("atten_curve", &format!("{float_curve}, POINT"));
    }
    if let Some(color_curve) = &color_curve {
        point_light.set_color_curve(Some(color_curve), 2.0);
        spot_light.read_value("color_curve", &format!("{color_curve}, 3.5"));
    }
    for (name, light) in [
        ("point", &point_light),
        ("spot", &spot_light),
        ("ambient", &ambient_light),
    ] {
        dump_light(out, name, light);
        for distance in [0.0f32, 50.0, 150.0, 299.0, 1200.0] {
            let mut color = Vector::default();
            let changed = light.get_color(distance, &mut color);
            let mut share = Vector::new(0.5, 0.5, 0.5);
            light.add_ambient_share(&mut share, Vector::new(1.0, 0.5, 0.25), distance);
            let _ = writeln!(
                out,
                "  distance {}: {} {} share {}",
                f(distance),
                b(changed),
                v(color),
                v(share)
            );
        }
        let mut viewed = Vector::new(0.0, 0.0, 0.0);
        light.update_for_view(Some(&camera), Some(Vector::new(5.0, 5.0, 5.0)), &mut viewed);
        dump_light(out, &format!("{name} viewed"), light);
        let _ = writeln!(out, "  ambient {}", v(viewed));
    }

    out.push_str("fixed\n");
    let fixed_light = EngineLightBase::new_rc(LightType::Point);
    lights.push(fixed_light.clone());
    let mut values = D3DLight {
        r#type: LightType::Spot,
        diffuse: D3DColorValue {
            r: 0.5,
            g: 0.25,
            b: 1.0,
            a: 1.0,
        },
        specular: D3DColorValue {
            r: 0.1,
            g: 0.2,
            b: 0.3,
            a: 0.4,
        },
        range: 300.0,
        phi: 4.0,
        theta: 0.5,
        falloff: 2.0,
        ..D3DLight::default()
    };
    fixed_light.set_light(values);
    dump_light(out, "spot", &fixed_light);
    fixed_light.enable();
    values.r#type = LightType::Directional;
    fixed_light.set_light(values);
    dump_light(out, "directional", &fixed_light);
    let mut fixed_ambient = Vector::default();
    fixed_light.update_for_view(Some(&camera), None, &mut fixed_ambient);
    dump_light(out, "viewed", &fixed_light);

    out.push_str("active\n");
    let index_of = |light: &Rc<dyn EngineLight>| {
        lights
            .iter()
            .position(|item| std::ptr::addr_eq(Rc::as_ptr(item), Rc::as_ptr(light)))
            .map_or(-1, |index| index as i32)
    };
    let walk = |out: &mut String, name: &str| {
        let active = EngineLightBase::active_lights();
        let _ = write!(out, "  {}:", name);
        let mut light = active.first.borrow().clone();
        while let Some(current) = light {
            let _ = write!(out, " {}", index_of(&current));
            light = current.engine_light_base().next_active.borrow().clone();
        }
        let last = active.last.borrow().as_ref().map_or(-1, index_of);
        let _ = writeln!(out, " last {}", last);
    };
    walk(out, "start");
    lights[0].set_active(true);
    lights[1].set_active(true);
    lights[2].set_active(true);
    walk(out, "three");
    lights[1].set_active(false);
    walk(out, "middle off");
    lights[2].disable();
    walk(out, "disabled");
    EngineLightBase::disable_all();
    walk(out, "all off");
    for light in &lights {
        light.delete();
    }
    dump_light(out, "deleted", &lights[0]);
    RenderHost::stop();
}
