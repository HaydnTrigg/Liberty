#[cfg(not(target_arch = "wasm32"))]
mod tool {
    use std::cell::RefCell;
    use std::io::{Read, Write};
    use std::rc::Rc;

    use liberty_engine::cameras::{IFxCamera, IRenderCamera, ViewPane, Visibility};
    use liberty_engine::components::EngineHost;
    use liberty_engine::mathematics::{Matrix3, Transform, Vector};
    use liberty_engine::scene::animation::AnimationOptions;
    use liberty_engine::scene::{ArchetypeLease, IEngineComponent, PartName, SceneEngine};
    use liberty_files::DataFolder;
    use liberty_files::file_systems::FileSystem;
    use liberty_files::profile::ProfileFile;
    use liberty_files::text::AsciiLowerCaseComparer;
    use liberty_graphics::numerics::{Vector3, Vector4};
    use liberty_graphics::textures::{TextureLibrary, TextureSet};
    use liberty_graphics::{
        BuffersInfo, ColorDepth, CullMode, DrawTrace, Light, PipelineLight, RenderPipeline,
        RenderPipelineRef,
    };
    use liberty_platform::{LightType, Log, LogSeverity};
    use liberty_rendering::alchemy::{FxRandom, FxTransformSelector};
    use liberty_rendering::characters::{DeformPartDescription, DeformPartMeshDescription};
    use liberty_rendering::interop::RenderHost;
    use liberty_rendering::materials::appearance::{AppearanceInstance, AppearanceMaterial};
    use liberty_rendering::materials::freelancer::{ColorizeMaterial, wire_material_base};
    use liberty_rendering::materials::{MaterialAnimationData, MaterialSet};
    use liberty_rendering::meshes::{RenderOptions, VMeshSet};

    const SIZE: i32 = 256;

    struct Camera {
        transform: Transform,
        inverse: Transform,
        fov: f32,
        z_near: f32,
        z_far: f32,
    }

    impl Camera {
        fn new(
            position: Vector,
            orientation: Matrix3,
            fov: f32,
            z_near: f32,
            z_far: f32,
        ) -> Camera {
            let transform = Transform::new(orientation, position);
            Camera {
                transform,
                inverse: transform.inverse(),
                fov,
                z_near,
                z_far,
            }
        }

        fn projection_constant(&self) -> f32 {
            (1.0 / (self.fov as f64 * std::f64::consts::PI / 360.0).tan()) as f32
        }
    }

    impl IFxCamera for Camera {
        fn position(&self) -> Vector {
            self.transform.translation
        }

        fn orientation(&self) -> Matrix3 {
            self.transform.orientation
        }

        fn inverse_transform(&self) -> Transform {
            self.inverse
        }

        fn as_render_camera(&self) -> Option<&dyn IRenderCamera> {
            Some(self)
        }
    }

    impl IRenderCamera for Camera {
        fn pane(&self) -> ViewPane {
            ViewPane::new(0, 0, SIZE - 1, SIZE - 1)
        }

        fn fov_x(&self) -> f32 {
            self.fov
        }

        fn fov_y(&self) -> f32 {
            self.fov
        }

        fn z_near(&self) -> f32 {
            self.z_near
        }

        fn z_far(&self) -> f32 {
            self.z_far
        }

        fn aspect(&self) -> f32 {
            1.0
        }

        fn horizontal_projection_constant(&self) -> f32 {
            self.projection_constant()
        }

        fn vertical_projection_constant(&self) -> f32 {
            self.projection_constant()
        }

        fn object_visibility(&self, _view_position: Vector, _radius: f32) -> Visibility {
            Visibility::FullyVisible
        }

        fn point_to_screen(
            &self,
            _screen_x: &mut f32,
            _screen_y: &mut f32,
            _depth: &mut f32,
            _world_vector: Vector,
        ) -> bool {
            false
        }

        fn screen_to_point(
            &self,
            _world_vector: &mut Vector,
            _screen_x: f32,
            _screen_y: f32,
        ) -> f32 {
            0.0
        }
    }

    struct Libraries {
        textures: TextureSet,
        materials: MaterialSet,
        animations: Option<Vec<Rc<MaterialAnimationData>>>,
        meshes: VMeshSet,
    }

    impl Libraries {
        fn release(self) {
            self.meshes.dispose();
            RenderHost::animations().free_library(self.animations.as_deref());
            self.materials.dispose();
            self.textures.dispose();
        }
    }

    #[derive(Clone, Copy, PartialEq)]
    enum Lights {
        Key,
        Scene,
    }

    #[derive(Clone, Copy, PartialEq)]
    enum Variant {
        Plain,
        Appearance(AppearanceMaterial),
        Starsphere,
        Backdrop,
        Shadows,
    }

    struct Tool {
        pipeline: RenderPipelineRef,
        engine: Rc<SceneEngine>,
        output: String,
        traces: Vec<String>,
        scene: String,
    }

    fn light(
        r#type: LightType,
        diffuse: Vector4,
        position: Vector3,
        direction: Vector3,
        range: f32,
    ) -> Light {
        Light {
            r#type,
            diffuse,
            specular: Vector4::new(0.0, 0.0, 0.0, 0.0),
            ambient: Vector4::new(0.0, 0.0, 0.0, 0.0),
            position,
            direction,
            range,
            falloff: 1.0,
            constant_attenuation: 1.0,
            linear_attenuation: 0.0,
            quadratic_attenuation: 0.0,
            theta: 0.3,
            phi: 0.6,
        }
    }

    impl Tool {
        fn load_libraries(file: &str) -> Libraries {
            let archive = DataFolder::open_archive(file)
                .unwrap_or_else(|| panic!("the archive {file} opens"));
            let root = archive.root();
            let textures = RenderHost::textures()
                .borrow_mut()
                .load_library(Some(&root));
            let materials = RenderHost::materials().load_library(Some(&root));
            let animations = RenderHost::animations().load_library(Some(&root));
            let meshes = RenderHost::meshes().load_library(Some(&root));
            if materials != MaterialSet::none() {
                RenderHost::materials().verify_library(&materials);
                RenderHost::materials().update_library(&materials, 0.0);
            }
            Libraries {
                textures,
                materials,
                animations,
                meshes,
            }
        }

        fn frame(&mut self, scene: &str, body: impl FnOnce(&mut Tool)) {
            println!("scene {scene}");
            self.scene = scene.to_string();
            let trace = Rc::new(RefCell::new(DrawTrace::new()));
            {
                let requested = BuffersInfo {
                    width: SIZE as u32,
                    height: SIZE as u32,
                    color_depth: ColorDepth::Bits32,
                    depth_bits: 24,
                    stencil_bits: 8,
                    presentation_interval: 0,
                    buffer_count: 2,
                    flip: true,
                    ..Default::default()
                };
                let mut made = BuffersInfo::default();
                let mut pipeline = self.pipeline.borrow_mut();
                assert!(
                    pipeline.create_buffers(0, &requested, &mut made),
                    "the buffers are made"
                );
                pipeline.set_trace(Some(trace.clone()));
                pipeline.set_clear_color(0xFF203050);
                pipeline.begin_scene();
                pipeline.clear(true, true, None);
            }
            body(self);
            let capture = FileSystem::join(&self.output, &format!("{scene}.tga"));
            {
                let mut pipeline = self.pipeline.borrow_mut();
                pipeline.end_scene();
                pipeline.capture_next_frame(Some(&capture));
                pipeline.present();
                pipeline.set_trace(None);
            }
            for line in trace.borrow().lines() {
                self.traces.push(format!("{scene}: {line}"));
            }
            let targa = FileSystem::read_all_bytes(&capture).expect("the capture is written");
            let png = png_of_targa(&targa);
            FileSystem::write_all_bytes(
                &FileSystem::join(&self.output, &format!("{scene}.png")),
                &png,
            )
            .expect("the png is written");
            FileSystem::delete_file(&capture).expect("the capture is deleted");
        }

        fn set_camera(&self, camera: &Camera) {
            let mut pipeline = self.pipeline.borrow_mut();
            pipeline.set_perspective(camera.fov, 1.0, camera.z_near, camera.z_far);
            pipeline.states().cull_mode = CullMode::Clockwise;
            pipeline.states().ambient = 0xFF404040;
        }

        fn create_lights(&self, lights: Lights, radius: f32) -> Vec<PipelineLight> {
            let mut values = vec![light(
                LightType::Directional,
                Vector4::new(1.0, 0.95, 0.9, 1.0),
                Vector3::new(0.0, 0.0, 0.0),
                Vector3::new(-0.57735026, -0.57735026, -0.57735026),
                0.0,
            )];
            if lights == Lights::Scene {
                values.push(light(
                    LightType::Point,
                    Vector4::new(0.2, 0.4, 1.0, 1.0),
                    Vector3::new(radius, 0.0, radius),
                    Vector3::new(0.0, 0.0, 0.0),
                    radius * 4.0,
                ));
                let mut spot = light(
                    LightType::Spot,
                    Vector4::new(1.0, 0.3, 0.2, 1.0),
                    Vector3::new(-radius, radius, radius * 2.0),
                    Vector3::new(0.40824828, -0.40824828, -0.81649655),
                    radius * 8.0,
                );
                spot.linear_attenuation = 0.5 / radius;
                values.push(spot);
            }
            let mut created = Vec::new();
            for value in values {
                let light = self.pipeline.borrow_mut().create_light();
                light.set_values(value);
                light.set_enabled(true);
                created.push(light);
            }
            created
        }

        fn release_lights(lights: Vec<PipelineLight>) {
            for light in lights {
                light.set_enabled(false);
                light.dispose();
            }
        }

        #[allow(clippy::too_many_arguments)]
        fn model(
            &mut self,
            scene: &str,
            libraries: &[&str],
            model: &str,
            angles: (f32, f32, f32),
            lights: Lights,
            variant: Variant,
        ) {
            let mut loaded: Vec<Libraries> = libraries
                .iter()
                .map(|file| Self::load_libraries(file))
                .collect();
            loaded.push(Self::load_libraries(model));
            let archive = DataFolder::open_archive(model).expect("the model opens");
            let mut lease: ArchetypeLease = self
                .engine
                .create_archetype(&PartName::from_name(model), Some(&archive.root()))
                .unwrap_or_else(|| panic!("the archetype {model} is made"));
            let instance = self
                .engine
                .create_instance(Some(lease.archetype()), None)
                .expect("the instance is made");
            let mut orientation = Matrix3::identity();
            orientation.set_orientation(angles.0, angles.1, angles.2);
            instance.set_transform(Transform::new(orientation, Vector::new(0.0, 0.0, 0.0)));
            let (radius, _) = instance.get_bounding_sphere(true);
            let camera = Camera::new(
                Vector::new(0.0, radius * 0.3, radius * 2.4),
                Matrix3::identity(),
                50.0,
                radius * 0.05,
                radius * 10.0,
            );
            println!("model {model}: radius {radius}");
            self.frame(scene, |tool| {
                tool.set_camera(&camera);
                let created = tool.create_lights(lights, radius);
                match variant {
                    Variant::Plain => {
                        RenderHost::renderer().render_instance(
                            &camera,
                            Some(&instance),
                            1.0,
                            RenderOptions::default(),
                            None,
                            None,
                        );
                    }
                    Variant::Appearance(kind) => {
                        let material = RenderHost::appearance()
                            .get_material(kind)
                            .expect("the appearance material exists");
                        let color = Vector4::new(0.2, 0.8, 0.4, 0.7);
                        if let Some(colorize) = material.downcast_ref::<ColorizeMaterial>() {
                            colorize.set_color(color);
                        } else if let Some(wire) = wire_material_base(&*material) {
                            wire.set_color(color);
                        }
                        RenderHost::renderer().render_instance(
                            &camera,
                            Some(&instance),
                            1.0,
                            RenderOptions::default(),
                            None,
                            Some(&material),
                        );
                    }
                    Variant::Starsphere => {
                        RenderHost::appearance().render_starsphere(&camera, Some(&instance))
                    }
                    Variant::Backdrop => {
                        RenderHost::appearance().render_backdrop(&camera, Some(&instance))
                    }
                    Variant::Shadows => {
                        RenderHost::renderer().render_instance(
                            &camera,
                            Some(&instance),
                            1.0,
                            RenderOptions::default(),
                            None,
                            None,
                        );
                        RenderHost::appearance().render_object_shadows(
                            &camera,
                            &[AppearanceInstance::new(
                                Some(instance.clone()),
                                -radius * 0.5,
                            )],
                        );
                    }
                }
                RenderHost::batcher().flush(true);
                Self::release_lights(created);
            });
            instance.destroy();
            lease.dispose();
            while let Some(libraries) = loaded.pop() {
                libraries.release();
            }
        }

        fn character(&mut self, scene: &str) {
            let meshes = [
                r"characters\bodies\benchmarkmalebody.dfm",
                r"characters\heads\benchmarkmalehead.dfm",
                r"characters\hands\benchmarkmalehandleft.dfm",
                r"characters\hands\benchmarkmalehandright.dfm",
            ];
            let mut loaded: Vec<Libraries> = meshes
                .iter()
                .map(|file| Self::load_libraries(file))
                .collect();
            let mut parts: Vec<DeformPartDescription> = meshes
                .iter()
                .map(|mesh| DeformPartDescription {
                    mesh_count: 1,
                    meshes: vec![Rc::new(RefCell::new(DeformPartMeshDescription {
                        mesh_name: Some(mesh.to_string()),
                        lod_fraction: 0.0,
                    }))],
                    file_name: None,
                    skip_first_lod: false,
                    skip_high_lods: true,
                    dynamic_lod_count: u32::MAX,
                })
                .collect();
            let deformables = RenderHost::deformables();
            let character = deformables
                .create(&mut parts)
                .expect("the character is made");
            character.set_floor_height(-1.0);
            character.set_position(Vector::new(0.0, 0.0, -5.0));
            let mut orientation = Matrix3::identity();
            orientation.set_orientation(0.0, 0.0, 180.0);
            character.set_orientation(orientation);
            let animations = DataFolder::open_archive(r"characters\animations\bodygenericmale.anm")
                .expect("the animations open");
            let scripts = self
                .engine
                .animation()
                .load_script_set(Some(&animations.root()))
                .expect("the scripts load");
            let names = scripts.names();
            let name = names.first().cloned().expect("a script");
            println!("character script {name}");
            let root = character.root().expect("the character has a root");
            character.start_motion(
                Some(&scripts),
                &name,
                0.0,
                0.0,
                1.0,
                1.0,
                AnimationOptions::default(),
                -1.0,
            );
            for _ in 0..5 {
                self.engine.animation().update_instance(Some(&root), 0.1);
                root.update_joints();
            }
            let camera = Camera::new(
                Vector::new(0.0, 1.0, -2.0),
                Matrix3::identity(),
                50.0,
                0.1,
                100.0,
            );
            self.frame(scene, |tool| {
                tool.set_camera(&camera);
                let created = tool.create_lights(Lights::Key, 2.0);
                character.deform(&[0, 0, 0, 0], 0.0);
                character.render(&camera, None);
                RenderHost::batcher().flush(true);
                let trace = tool.pipeline.borrow().trace().expect("the frame is traced");
                for (index, part) in character.parts().iter().enumerate() {
                    let vertices = part.vertices();
                    let indices = part.indices();
                    trace.borrow_mut().record(&format!(
                        "check part {index} vertices {} {:016X} indices {} {:016X}",
                        vertices.len(),
                        fnv(bytemuck::cast_slice(vertices.as_slice())),
                        indices.len(),
                        fnv(bytemuck::cast_slice(indices.as_slice()))
                    ));
                }
                Self::release_lights(created);
            });
            character.stop_motion();
            deformables.destroy(Some(&character));
            while let Some(libraries) = loaded.pop() {
                libraries.release();
            }
        }

        #[allow(clippy::too_many_arguments)]
        fn effect(
            &mut self,
            scene: &str,
            ale: &str,
            textures: &[&str],
            effect_crc: i32,
            frames: i32,
            draw_every: i32,
            motion: Vector,
            flight: Vector,
            batched: bool,
        ) {
            let texture_sets: Vec<TextureSet> = textures
                .iter()
                .map(|file| {
                    let archive = DataFolder::open_archive(file)
                        .unwrap_or_else(|| panic!("the textures {file} open"));
                    RenderHost::textures()
                        .borrow_mut()
                        .load_library(Some(&archive.root()))
                })
                .collect();
            let alchemy = RenderHost::alchemy();
            let archive =
                DataFolder::open_archive(ale).unwrap_or_else(|| panic!("the effect {ale} opens"));
            alchemy.nodes().read(Some(&archive.root()));
            alchemy
                .runtime()
                .effect_library()
                .read(Some(&archive.root()));
            FxRandom::reset();
            let node = alchemy.create_node();
            let effect = alchemy
                .runtime()
                .effect_library()
                .create(Some(&node), effect_crc as u32)
                .expect("the effect is made");
            alchemy.add_node(Some(alchemy.root()), &node);
            let mut placement = Transform::identity();
            placement.orientation.set_orientation(10.0, 20.0, 30.0);
            placement.translation = Vector::new(0.0, 0.0, -30.0);
            effect.set_parameter(1.0);
            self.frame(scene, |tool| {
                for step in 0..frames {
                    let moved = Transform::new(
                        placement.orientation,
                        placement.translation + motion * step as f32,
                    );
                    effect.set_transform(FxTransformSelector::World, &moved);
                    effect.update_transforms();
                    effect.update(1.0 / 30.0);
                    if step % draw_every == draw_every - 1 {
                        let camera: Rc<Camera> = Rc::new(Camera::new(
                            flight * step as f32,
                            Matrix3::identity(),
                            60.0,
                            1.0,
                            1000.0,
                        ));
                        let fx_camera: Rc<dyn IFxCamera> = camera.clone();
                        tool.set_camera(&camera);
                        alchemy.set_batching(batched);
                        if alchemy.begin() {
                            effect.draw(&fx_camera);
                            alchemy.end();
                        }
                    }
                }
            });
            effect.remove_emitters();
            effect.update(1.0 / 30.0);
            effect.remove_nodes();
            effect.dispose();
            alchemy.remove_node(&node);
            node.release();
            for set in texture_sets.into_iter().rev() {
                set.dispose();
            }
        }

        fn every_effect(&mut self, scene: &str) {
            let data = DataFolder::root();
            let fx = FileSystem::join(&data, "FX");
            let mut files: Vec<String> = FileSystem::enumerate_files(&fx, "*.ale", true)
                .expect("the effects are listed")
                .into_iter()
                .map(|path| path[data.len() + 1..].replace('/', "\\"))
                .collect();
            files.sort_by(|left, right| AsciiLowerCaseComparer::compare(left, right).cmp(&0));
            let alchemy = RenderHost::alchemy();
            alchemy.nodes().clear_nodes();
            let effects = alchemy.runtime().effect_library().clone();
            effects.shutdown();
            for file in files.iter() {
                let Some(archive) = DataFolder::open_archive(file) else {
                    continue;
                };
                alchemy.nodes().read(Some(&archive.root()));
                effects.read(Some(&archive.root()));
            }
            let ids: Vec<u32> = effects.archetypes().keys().copied().collect();
            println!("every effect: {} files, {} effects", files.len(), ids.len());
            let camera: Rc<Camera> = Rc::new(Camera::new(
                Vector::new(100.0, -50.0, 160.0),
                Matrix3::identity(),
                60.0,
                1.0,
                100000.0,
            ));
            let fx_camera: Rc<dyn IFxCamera> = camera.clone();
            let mut placement = Transform::identity();
            placement.orientation.set_orientation(10.0, 20.0, 30.0);
            placement.translation = Vector::new(100.0, -50.0, 25.0);
            FxRandom::reset();
            self.frame(scene, |tool| {
                tool.set_camera(&camera);
                for (index, id) in ids.iter().enumerate() {
                    let node = alchemy.create_node();
                    let Some(effect) = effects.create(Some(&node), *id) else {
                        node.release();
                        continue;
                    };
                    alchemy.add_node(Some(alchemy.root()), &node);
                    effect.set_transform(FxTransformSelector::Local, &placement);
                    for _ in 0..60 {
                        effect.update_transforms();
                        effect.update(1.0 / 30.0);
                    }
                    alchemy.set_batching((index & 1) != 0);
                    if alchemy.begin() {
                        effect.draw(&fx_camera);
                        alchemy.end();
                    }
                    effect.remove_emitters();
                    effect.update(1.0 / 30.0);
                    effect.remove_nodes();
                    effect.dispose();
                    alchemy.remove_node(&node);
                    node.release();
                }
            });
        }
    }

    fn fnv(bytes: &[u8]) -> u64 {
        let mut hash = 0xCBF29CE484222325u64;
        for &byte in bytes {
            hash ^= byte as u64;
            hash = hash.wrapping_mul(0x100000001B3);
        }
        hash
    }

    fn crc32(bytes: &[u8]) -> u32 {
        let mut crc = 0xFFFFFFFFu32;
        for &byte in bytes {
            crc ^= byte as u32;
            for _ in 0..8 {
                crc = if (crc & 1) != 0 {
                    (crc >> 1) ^ 0xEDB88320
                } else {
                    crc >> 1
                };
            }
        }
        !crc
    }

    fn png_of_targa(targa: &[u8]) -> Vec<u8> {
        let width = u16::from_le_bytes([targa[12], targa[13]]) as usize;
        let height = u16::from_le_bytes([targa[14], targa[15]]) as usize;
        let pixels = &targa[18..];
        let mut raw = Vec::with_capacity(height * (width * 4 + 1));
        for row in 0..height {
            raw.push(0);
            let source = &pixels[(height - 1 - row) * width * 4..(height - row) * width * 4];
            for pixel in source.as_chunks::<4>().0 {
                raw.extend_from_slice(&[pixel[2], pixel[1], pixel[0], pixel[3]]);
            }
        }
        let mut encoder =
            flate2::write::ZlibEncoder::new(Vec::new(), flate2::Compression::default());
        encoder.write_all(&raw).expect("the pixels compress");
        let compressed = encoder.finish().expect("the pixels compress");
        let mut png = vec![0x89, b'P', b'N', b'G', 0x0D, 0x0A, 0x1A, 0x0A];
        let mut header = Vec::new();
        header.extend_from_slice(&(width as u32).to_be_bytes());
        header.extend_from_slice(&(height as u32).to_be_bytes());
        header.extend_from_slice(&[8, 6, 0, 0, 0]);
        for (kind, data) in [
            (b"IHDR", header),
            (b"IDAT", compressed),
            (b"IEND", Vec::new()),
        ] {
            png.extend_from_slice(&(data.len() as u32).to_be_bytes());
            let mut chunk = kind.to_vec();
            chunk.extend_from_slice(&data);
            png.extend_from_slice(&chunk);
            png.extend_from_slice(&crc32(&chunk).to_be_bytes());
        }
        png
    }

    fn pixels_of_png(png: &[u8]) -> (usize, usize, Vec<u8>) {
        let mut at = 8;
        let mut width = 0;
        let mut height = 0;
        let mut compressed = Vec::new();
        while at + 8 <= png.len() {
            let length =
                u32::from_be_bytes(png[at..at + 4].try_into().expect("four bytes")) as usize;
            let kind = &png[at + 4..at + 8];
            let data = &png[at + 8..at + 8 + length];
            if kind == b"IHDR" {
                width = u32::from_be_bytes(data[0..4].try_into().expect("four bytes")) as usize;
                height = u32::from_be_bytes(data[4..8].try_into().expect("four bytes")) as usize;
            } else if kind == b"IDAT" {
                compressed.extend_from_slice(data);
            }
            at += 12 + length;
        }
        let mut raw = Vec::new();
        flate2::read::ZlibDecoder::new(&compressed[..])
            .read_to_end(&mut raw)
            .expect("the pixels decompress");
        let mut pixels = Vec::with_capacity(width * height * 4);
        for row in 0..height {
            let start = row * (width * 4 + 1);
            assert_eq!(raw[start], 0, "only unfiltered rows are written");
            pixels.extend_from_slice(&raw[start + 1..start + 1 + width * 4]);
        }
        (width, height, pixels)
    }

    fn scenes(data: &str, dacom: &str, output: &str) {
        Log::set_max_severity(LogSeverity::Error);
        DataFolder::open(data);
        assert!(ProfileFile::open_dacom(dacom), "dacom.ini opens");
        FileSystem::create_directory(output).expect("the output folder is made");
        liberty_graphics::testing::set_detailed_trace(true);
        let dacom_file = ProfileFile::dacom();
        let pipeline = RenderPipeline::create(dacom_file.section("RenderPipeline"))
            .expect("a graphics device");
        let textures = TextureLibrary::new(
            dacom_file.section("TextureLibrary"),
            dacom_file.section("TextureFormatMaps"),
            &pipeline,
        );
        RenderHost::start(&pipeline, &textures);
        let engine = SceneEngine::new();
        EngineHost::set_engine(engine.clone());
        engine.add_component(RenderHost::create_deformables(&engine) as Rc<dyn IEngineComponent>);
        engine.add_component(RenderHost::renderer() as Rc<dyn IEngineComponent>);
        engine.add_component(RenderHost::wires() as Rc<dyn IEngineComponent>);
        let mut tool = Tool {
            pipeline: pipeline.clone(),
            engine,
            output: output.to_string(),
            traces: Vec::new(),
            scene: String::new(),
        };

        tool.model(
            "ship_li_elite",
            &[r"ships\liberty\li_playerships.mat", r"fx\envmapbasic.mat"],
            r"ships\liberty\li_elite\li_elite.cmp",
            (15.0, 0.0, 35.0),
            Lights::Key,
            Variant::Plain,
        );
        tool.model(
            "ship_no_fighter",
            &[r"ships\nomad\nomad_fx.txm"],
            r"ships\nomad\no_fighter\no_fighter.3db",
            (15.0, 0.0, 35.0),
            Lights::Key,
            Variant::Plain,
        );
        tool.model(
            "station_large",
            &[r"solar\Solar_mat_dockable02.mat", r"fx\envmapbasic.mat"],
            r"solar\dockable\station_large_b_lod.cmp",
            (20.0, 0.0, 30.0),
            Lights::Key,
            Variant::Plain,
        );
        tool.model(
            "planet_earth",
            &[
                r"solar\planets\planet_earth.txm",
                r"solar\planets\detailmaps\detailmap_rock01.txm",
                r"solar\planets\detailmaps\detailmap_ocean.txm",
                r"solar\planets\atmosphere.txm",
                r"solar\planets\planet_earth\planet_earth.mat",
            ],
            r"solar\planets\planet_earth\planet_earth_3000.sph",
            (0.0, 0.0, 30.0),
            Lights::Key,
            Variant::Plain,
        );
        tool.model(
            "asteroid_ice",
            &[r"solar\ast_ice.mat"],
            r"solar\asteroids\models\ast_ice_30.3db",
            (25.0, 10.0, 40.0),
            Lights::Key,
            Variant::Plain,
        );
        tool.model(
            "nebula_tlr_tube",
            &[],
            r"fx\misc\tlrtube.3db",
            (60.0, 0.0, 20.0),
            Lights::Key,
            Variant::Plain,
        );
        tool.model(
            "exclusion_zone",
            &[],
            r"solar\nebula\exclu_generic_sphere.3db",
            (10.0, 0.0, 10.0),
            Lights::Key,
            Variant::Plain,
        );
        tool.model(
            "lit_li_elite",
            &[r"ships\liberty\li_playerships.mat", r"fx\envmapbasic.mat"],
            r"ships\liberty\li_elite\li_elite.cmp",
            (-10.0, 20.0, 150.0),
            Lights::Scene,
            Variant::Plain,
        );
        let elite: [&str; 2] = [r"ships\liberty\li_playerships.mat", r"fx\envmapbasic.mat"];
        for (name, kind) in [
            ("appearance_colorize", AppearanceMaterial::Colorize),
            ("appearance_wire", AppearanceMaterial::Wire),
            ("appearance_thick_wire", AppearanceMaterial::ThickWire),
            ("appearance_cloak", AppearanceMaterial::Cloak),
            (
                "appearance_environment_map",
                AppearanceMaterial::EnvironmentMap,
            ),
            ("appearance_shadow", AppearanceMaterial::Shadow),
            (
                "appearance_visible_counter",
                AppearanceMaterial::VisibleCounter,
            ),
        ] {
            tool.model(
                name,
                &elite,
                r"ships\liberty\li_elite\li_elite.cmp",
                (15.0, 0.0, 35.0),
                Lights::Key,
                Variant::Appearance(kind),
            );
        }
        tool.model(
            "starsphere",
            &[],
            r"solar\starsphere\starsphere_br01.cmp",
            (0.0, 0.0, 0.0),
            Lights::Key,
            Variant::Starsphere,
        );
        tool.model(
            "backdrop",
            &[],
            r"bases\backdrops\bd_li01_04_debrisfield.3db",
            (0.0, 0.0, 0.0),
            Lights::Key,
            Variant::Backdrop,
        );
        tool.model(
            "object_shadow",
            &[r"fx\efx.txm", elite[0], elite[1]],
            r"ships\liberty\li_elite\li_elite.cmp",
            (15.0, 0.0, 35.0),
            Lights::Key,
            Variant::Shadows,
        );
        tool.character("character_benchmark_male");
        let still = Vector::new(0.0, 0.0, 0.0);
        let engine_textures = [r"fx\beam.txm", r"fx\kioncannon.txm", r"fx\planetflare.txm"];
        tool.effect(
            "effect_engine_fire",
            r"fx\engines\gf_li_smallengine01.ale",
            &engine_textures,
            -445000304,
            30,
            10,
            still,
            still,
            false,
        );
        tool.effect(
            "effect_engine_trail",
            r"fx\engines\gf_li_smallengine01_trail.ale",
            &[r"fx\sarma.txm", r"fx\planetflare.txm", r"fx\beam.txm"],
            378442497,
            45,
            15,
            Vector::new(0.4, 0.1, -0.3),
            still,
            true,
        );
        tool.effect(
            "effect_explosion",
            r"fx\explosions\gf_explosion_smallship01.ale",
            &[
                r"fx\planetflare.txm",
                r"fx\smoke.txm",
                r"fx\lightbeam.txm",
                r"fx\sarma.txm",
            ],
            -309040747,
            20,
            5,
            still,
            still,
            false,
        );
        tool.effect(
            "effect_laser_flash",
            r"fx\weapons\li_laser_01.ale",
            &[r"fx\sarma.txm"],
            118275714,
            3,
            1,
            still,
            still,
            false,
        );
        tool.effect(
            "effect_laser_impact",
            r"fx\weapons\li_laser_01.ale",
            &[r"fx\sarma.txm"],
            363383705,
            8,
            4,
            still,
            still,
            true,
        );
        tool.effect(
            "effect_ice_dust",
            r"fx\space\icedust.ale",
            &[r"fx\sarma.txm", r"fx\ice.txm"],
            -229130586,
            90,
            30,
            Vector::new(0.0, 0.0, -1.5),
            Vector::new(0.0, 0.0, -1.5),
            false,
        );
        tool.every_effect("effect_every");

        let mut trace_text = tool.traces.join("\n");
        trace_text.push('\n');
        FileSystem::write_all_bytes(
            &FileSystem::join(output, "trace.txt"),
            trace_text.as_bytes(),
        )
        .expect("the trace is written");
        drop(tool);
        pipeline.borrow_mut().dispose();
    }

    fn compare(first: &str, second: &str, report: &str) {
        let mut lines = Vec::new();
        let first_trace = String::from_utf8(
            FileSystem::read_all_bytes(&FileSystem::join(first, "trace.txt"))
                .expect("the first trace"),
        )
        .expect("text");
        let second_trace = String::from_utf8(
            FileSystem::read_all_bytes(&FileSystem::join(second, "trace.txt"))
                .expect("the second trace"),
        )
        .expect("text");
        let split = |text: &str| -> Vec<(String, Vec<String>)> {
            let mut scenes: Vec<(String, Vec<String>)> = Vec::new();
            for line in text.lines() {
                let Some((scene, rest)) = line.split_once(": ") else {
                    continue;
                };
                if scenes.last().is_none_or(|(name, _)| name != scene) {
                    scenes.push((scene.to_string(), Vec::new()));
                }
                scenes.last_mut().expect("a scene").1.push(rest.to_string());
            }
            scenes
        };
        let first_scenes = split(&first_trace);
        let second_scenes = split(&second_trace);
        let mut names: Vec<String> = first_scenes.iter().map(|(name, _)| name.clone()).collect();
        for (name, _) in second_scenes.iter() {
            if !names.contains(name) {
                names.push(name.clone());
            }
        }
        for entry in
            FileSystem::enumerate_files(first, "*.png", false).expect("the images are listed")
        {
            let name = entry
                .rsplit(['\\', '/'])
                .next()
                .expect("a name")
                .trim_end_matches(".png")
                .to_string();
            if !names.contains(&name) {
                names.push(name);
            }
        }
        for name in names {
            let empty = Vec::new();
            let a = first_scenes
                .iter()
                .find(|(scene, _)| *scene == name)
                .map(|(_, lines)| lines)
                .unwrap_or(&empty);
            let b = second_scenes
                .iter()
                .find(|(scene, _)| *scene == name)
                .map(|(_, lines)| lines)
                .unwrap_or(&empty);
            let draws = a
                .iter()
                .filter(|line| !line.starts_with("detail ") && !line.starts_with("check "))
                .count();
            let mismatch = a.iter().zip(b.iter()).position(|(x, y)| x != y);
            let trace_result = if a.len() == b.len() && mismatch.is_none() {
                format!("trace identical ({} lines, {} draws)", a.len(), draws)
            } else {
                let at = mismatch.unwrap_or(a.len().min(b.len()));
                let differing = a.iter().zip(b.iter()).filter(|(x, y)| x != y).count();
                format!(
                    "trace differs ({} vs {} lines, {} differing; first at {}: '{}' vs '{}')",
                    a.len(),
                    b.len(),
                    differing,
                    at,
                    a.get(at)
                        .map(|line| &line[..line.len().min(300)])
                        .unwrap_or(""),
                    b.get(at)
                        .map(|line| &line[..line.len().min(300)])
                        .unwrap_or("")
                )
            };
            let first_png =
                FileSystem::read_all_bytes(&FileSystem::join(first, &format!("{name}.png")));
            let second_png =
                FileSystem::read_all_bytes(&FileSystem::join(second, &format!("{name}.png")));
            let image_result = match (first_png, second_png) {
                (Ok(first_png), Ok(second_png)) => {
                    let (width, height, x) = pixels_of_png(&first_png);
                    let (other_width, other_height, y) = pixels_of_png(&second_png);
                    if width != other_width || height != other_height {
                        "image sizes differ".to_string()
                    } else {
                        let mut exact = 0;
                        let mut maximum = 0;
                        for pixel in 0..width * height {
                            let delta = (0..4)
                                .map(|channel| {
                                    (x[pixel * 4 + channel] as i32 - y[pixel * 4 + channel] as i32)
                                        .abs()
                                })
                                .max()
                                .unwrap_or(0);
                            if delta == 0 {
                                exact += 1;
                            }
                            maximum = maximum.max(delta);
                        }
                        format!(
                            "pixels {:.2}% exact ({} of {}), max delta {}",
                            exact as f64 * 100.0 / (width * height) as f64,
                            exact,
                            width * height,
                            maximum
                        )
                    }
                }
                _ => "image missing".to_string(),
            };
            let line = format!("{name}: {trace_result}; {image_result}");
            println!("{line}");
            lines.push(line);
        }
        let mut text = lines.join("\n");
        text.push('\n');
        FileSystem::write_all_bytes(report, text.as_bytes()).expect("the report is written");
    }

    pub fn main() {
        let arguments: Vec<String> = std::env::args().collect();
        match arguments.get(1).map(String::as_str) {
            Some("scenes") if arguments.len() == 5 => {
                scenes(&arguments[2], &arguments[3], &arguments[4])
            }
            Some("compare") if arguments.len() == 5 => {
                compare(&arguments[2], &arguments[3], &arguments[4])
            }
            _ => {
                println!("liberty-rendering-scenes scenes <data> <dacom.ini> <output>");
                println!("liberty-rendering-scenes compare <first> <second> <report>");
            }
        }
    }
}

#[cfg(not(target_arch = "wasm32"))]
fn main() {
    tool::main();
}

#[cfg(target_arch = "wasm32")]
fn main() {}
