#[cfg(not(target_arch = "wasm32"))]
mod tool {
    use std::cell::RefCell;
    use std::rc::Rc;

    use liberty_files::DataFolder;
    use liberty_files::file_systems::FileSystem;
    use liberty_files::profile::ProfileSection;
    use liberty_files::utf::{UtfArchive, UtfEntry};
    use liberty_graphics::numerics::{Matrix4x4, Vector3, Vector4};
    use liberty_graphics::testing;
    use liberty_graphics::textures::{TextureLibrary, TextureLibraryRef};
    use liberty_graphics::{
        BlendFactor, BuffersInfo, ColorDepth, CompareFunction, CullMode, DrawTrace, FillMode,
        Light, Material, MaterialColorSource, PipelineTexture, PixelFormat, PixelRectangle,
        RenderPipeline, RenderPipelineRef, TextureAddress, TextureArgument,
        TextureCoordinateGeneration, TextureFilter, TextureOperation, TextureTransformFlags,
    };
    use liberty_platform::{DacomCrc, FogMode, LightType, PrimitiveType, VertexFormat};

    const SIZE: u32 = 256;

    const SCENES: &[&str] = &[
        "directional",
        "point",
        "spot",
        "spot_equal",
        "specular_local",
        "fog_vertex_linear",
        "fog_table_exp",
        "fog_table_exp2",
        "fog_table_linear",
        "textured_dxt1",
        "textured_dxt3",
        "textured_dxt5",
        "textured_tga",
        "modulate",
        "add",
        "alpha_blend",
        "alpha_test",
        "stage_operations",
        "texture_transform",
        "texgen_reflection",
        "vertex_colors",
        "primitives",
        "screen_clear",
        "depth_stencil",
        "lit_textured",
        "vertex_buffers",
        "cube_reflection",
    ];

    struct Geometry {
        format: VertexFormat,
        vertices: Vec<u8>,
        indices: Vec<u16>,
    }

    impl Geometry {
        fn to_bytes(&self) -> Vec<u8> {
            let mut bytes = Vec::new();
            bytes.extend_from_slice(&self.format.0.to_le_bytes());
            bytes.extend_from_slice(
                &((self.vertices.len() / self.format.size() as usize) as u32).to_le_bytes(),
            );
            bytes.extend_from_slice(&(self.indices.len() as u32).to_le_bytes());
            bytes.extend_from_slice(&self.vertices);
            for index in &self.indices {
                bytes.extend_from_slice(&index.to_le_bytes());
            }
            bytes
        }

        fn count(&self) -> u32 {
            (self.vertices.len() / self.format.size() as usize) as u32
        }
    }

    fn floats(values: &[f32], into: &mut Vec<u8>) {
        for value in values {
            into.extend_from_slice(&value.to_le_bytes());
        }
    }

    fn sphere(rings: u32, segments: u32) -> Geometry {
        let mut vertices = Vec::new();
        for ring in 0..=rings {
            let latitude = std::f64::consts::PI * ring as f64 / rings as f64;
            for segment in 0..=segments {
                let longitude = std::f64::consts::TAU * segment as f64 / segments as f64;
                let normal = [
                    (latitude.sin() * longitude.cos()) as f32,
                    latitude.cos() as f32,
                    (latitude.sin() * longitude.sin()) as f32,
                ];
                floats(&normal, &mut vertices);
                floats(&normal, &mut vertices);
                floats(
                    &[
                        segment as f32 / segments as f32 * 2.0,
                        ring as f32 / rings as f32,
                    ],
                    &mut vertices,
                );
            }
        }
        let mut indices = Vec::new();
        for ring in 0..rings {
            for segment in 0..segments {
                let first = (ring * (segments + 1) + segment) as u16;
                let second = first + (segments + 1) as u16;
                indices.extend_from_slice(&[
                    first,
                    first + 1,
                    second,
                    second,
                    first + 1,
                    second + 1,
                ]);
            }
        }
        Geometry {
            format: VertexFormat::Xyz | VertexFormat::Normal | VertexFormat::Texture1,
            vertices,
            indices,
        }
    }

    fn floor_grid(cells: u32) -> Geometry {
        let mut vertices = Vec::new();
        for row in 0..=cells {
            for column in 0..=cells {
                let x = -4.0 + 8.0 * column as f32 / cells as f32;
                let z = 2.0 + 14.0 * row as f32 / cells as f32;
                floats(&[x, -1.5, -z], &mut vertices);
                let checker = (row + column) % 2 == 0;
                vertices.extend_from_slice(
                    &(if checker {
                        0xFFE0C040u32
                    } else {
                        0xFF4080E0u32
                    })
                    .to_le_bytes(),
                );
            }
        }
        let mut indices = Vec::new();
        for row in 0..cells {
            for column in 0..cells {
                let first = (row * (cells + 1) + column) as u16;
                let second = first + (cells + 1) as u16;
                indices.extend_from_slice(&[
                    first,
                    second,
                    first + 1,
                    first + 1,
                    second,
                    second + 1,
                ]);
            }
        }
        Geometry {
            format: VertexFormat::Xyz | VertexFormat::Diffuse,
            vertices,
            indices,
        }
    }

    fn screen_quad(
        left: f32,
        top: f32,
        right: f32,
        bottom: f32,
        colors: [u32; 4],
        repeat: f32,
    ) -> Geometry {
        let mut vertices = Vec::new();
        let corners = [
            (left, top, 0.0, 0.0),
            (right, top, repeat, 0.0),
            (left, bottom, 0.0, repeat),
            (right, bottom, repeat, repeat),
        ];
        for (index, (x, y, u, v)) in corners.iter().enumerate() {
            floats(&[*x, *y, 0.5, 1.0], &mut vertices);
            vertices.extend_from_slice(&colors[index].to_le_bytes());
            floats(&[*u, *v], &mut vertices);
        }
        Geometry {
            format: VertexFormat::XyzRhw | VertexFormat::Diffuse | VertexFormat::Texture1,
            vertices,
            indices: vec![0, 1, 2, 2, 1, 3],
        }
    }

    fn world_quad() -> Geometry {
        let mut vertices = Vec::new();
        let corners = [
            (-1.5f32, 1.5f32, 0.0f32, 0.0f32),
            (1.5, 1.5, 1.0, 0.0),
            (-1.5, -1.5, 0.0, 1.0),
            (1.5, -1.5, 1.0, 1.0),
        ];
        for (x, y, u, v) in corners {
            floats(&[x, y, 0.0], &mut vertices);
            floats(&[0.0, 0.0, 1.0], &mut vertices);
            floats(&[u, v], &mut vertices);
        }
        Geometry {
            format: VertexFormat::Xyz | VertexFormat::Normal | VertexFormat::Texture1,
            vertices,
            indices: vec![0, 1, 2, 2, 1, 3],
        }
    }

    fn colored_triangles() -> Geometry {
        let mut vertices = Vec::new();
        let points = [
            (20.0f32, 20.0f32, 0xFFFF0000u32),
            (120.0, 30.0, 0xFF00FF00),
            (40.0, 120.0, 0xFF0000FF),
            (140.0, 60.0, 0x80FFFF00),
            (236.0, 100.0, 0x80FF00FF),
            (150.0, 230.0, 0x8000FFFF),
        ];
        for (x, y, color) in points {
            floats(&[x, y, 0.25, 1.0], &mut vertices);
            vertices.extend_from_slice(&color.to_le_bytes());
        }
        Geometry {
            format: VertexFormat::XyzRhw | VertexFormat::Diffuse,
            vertices,
            indices: Vec::new(),
        }
    }

    fn fan_and_strip() -> Geometry {
        let mut vertices = Vec::new();
        let points = [
            (0.0f32, 0.0f32, 0xFFFFFFFFu32),
            (1.0, 0.0, 0xFFFF0000),
            (0.7, 0.7, 0xFF00FF00),
            (0.0, 1.0, 0xFF0000FF),
            (-0.7, 0.7, 0xFFFFFF00),
            (-1.0, 0.0, 0xFFFF00FF),
        ];
        for (x, y, color) in points {
            floats(&[x, y, 0.0], &mut vertices);
            vertices.extend_from_slice(&color.to_le_bytes());
        }
        Geometry {
            format: VertexFormat::Xyz | VertexFormat::Diffuse,
            vertices,
            indices: vec![0, 1, 2, 3, 4, 5],
        }
    }

    fn geometries() -> Vec<(&'static str, Geometry)> {
        vec![
            ("sphere", sphere(16, 24)),
            ("floor", floor_grid(8)),
            (
                "quad",
                screen_quad(
                    32.0,
                    32.0,
                    224.0,
                    224.0,
                    [0xFFFFFFFF, 0xFFFF8080, 0xFF80FF80, 0xFF8080FF],
                    1.0,
                ),
            ),
            (
                "quad_back",
                screen_quad(
                    16.0,
                    64.0,
                    240.0,
                    192.0,
                    [0xFF4060A0, 0xFF60A040, 0xFFA04060, 0xFFFFFFFF],
                    2.0,
                ),
            ),
            ("world_quad", world_quad()),
            ("triangles", colored_triangles()),
            ("fan", fan_and_strip()),
        ]
    }

    fn read_geometry(bytes: &[u8]) -> Geometry {
        let word = |offset: usize| {
            u32::from_le_bytes([
                bytes[offset],
                bytes[offset + 1],
                bytes[offset + 2],
                bytes[offset + 3],
            ])
        };
        let format = VertexFormat(word(0));
        let vertex_count = word(4) as usize;
        let index_count = word(8) as usize;
        let vertex_bytes = vertex_count * format.size() as usize;
        let vertices = bytes[12..12 + vertex_bytes].to_vec();
        let indices = (0..index_count)
            .map(|index| {
                u16::from_le_bytes([
                    bytes[12 + vertex_bytes + index * 2],
                    bytes[13 + vertex_bytes + index * 2],
                ])
            })
            .collect();
        Geometry {
            format,
            vertices,
            indices,
        }
    }

    struct Scenes {
        pipeline: RenderPipelineRef,
        library: TextureLibraryRef,
        geometry: Vec<(String, Geometry)>,
        textures: Vec<(String, PipelineTexture)>,
        traces: Vec<String>,
    }

    impl Scenes {
        fn geometry(&self, name: &str) -> &Geometry {
            &self
                .geometry
                .iter()
                .find(|(entry, _)| entry == name)
                .expect("the geometry exists")
                .1
        }

        fn texture(&self, name: &str) -> PipelineTexture {
            self.textures
                .iter()
                .find(|(entry, _)| entry == name)
                .map_or_else(PipelineTexture::none, |(_, texture)| texture.clone())
        }

        fn draw(&self, name: &str, r#type: PrimitiveType) {
            let geometry = self.geometry(name);
            let mut pipeline = self.pipeline.borrow_mut();
            if geometry.indices.is_empty() {
                pipeline.draw(
                    r#type,
                    geometry.format,
                    &geometry.vertices,
                    geometry.count(),
                );
            } else {
                pipeline.draw_indexed(
                    r#type,
                    geometry.format,
                    &geometry.vertices,
                    geometry.count(),
                    &geometry.indices,
                    geometry.indices.len() as u32,
                );
            }
        }

        fn camera(&self) {
            let mut pipeline = self.pipeline.borrow_mut();
            pipeline.set_perspective(30.0, 1.0, 1.0, 100.0);
            pipeline.set_view(Matrix4x4::IDENTITY);
        }

        fn world(&self, x: f32, y: f32, z: f32) {
            let mut world = Matrix4x4::IDENTITY;
            world.m41 = x;
            world.m42 = y;
            world.m43 = z;
            self.pipeline.borrow_mut().set_world(world);
        }

        fn material(&self) {
            let material = Material {
                diffuse: Vector4::new(0.8, 0.35, 0.3, 1.0),
                ambient: Vector4::new(1.0, 1.0, 1.0, 1.0),
                specular: Vector4::new(1.0, 1.0, 1.0, 1.0),
                emissive: Vector4::new(0.02, 0.02, 0.05, 1.0),
                power: 24.0,
            };
            self.pipeline.borrow_mut().set_material(&material);
        }

        fn lit(&self) {
            let mut pipeline = self.pipeline.borrow_mut();
            let states = pipeline.states();
            states.lighting = true;
            states.specular_enable = true;
            states.normalize_normals = true;
            states.ambient = 0xFF181818;
            states.diffuse_material_source = MaterialColorSource::Material;
            states.ambient_material_source = MaterialColorSource::Material;
            states.specular_material_source = MaterialColorSource::Material;
            states.emissive_material_source = MaterialColorSource::Material;
            states.cull_mode = CullMode::CounterClockwise;
            let stage = pipeline.stage(0);
            stage.color_operation = TextureOperation::SelectArgument1;
            stage.color_argument1 = TextureArgument::Diffuse;
            stage.alpha_operation = TextureOperation::SelectArgument1;
            stage.alpha_argument1 = TextureArgument::Diffuse;
        }

        fn light(&self, light: Light) {
            let created = self.pipeline.borrow_mut().create_light();
            created.set_values(light);
            created.set_enabled(true);
        }

        fn unlit_textured(&self, texture: &str) {
            let texture = self.texture(texture);
            let mut pipeline = self.pipeline.borrow_mut();
            pipeline.states().lighting = false;
            pipeline.states().z_enable = false;
            pipeline.set_texture(0, &texture);
            let stage = pipeline.stage(0);
            stage.color_operation = TextureOperation::SelectArgument1;
            stage.color_argument1 = TextureArgument::Texture;
            stage.alpha_operation = TextureOperation::SelectArgument1;
            stage.alpha_argument1 = TextureArgument::Texture;
            stage.magnification_filter = TextureFilter::Point;
            stage.minification_filter = TextureFilter::Point;
        }

        fn base_light() -> Light {
            Light {
                diffuse: Vector4::new(1.0, 0.95, 0.85, 1.0),
                specular: Vector4::new(1.0, 1.0, 1.0, 1.0),
                ambient: Vector4::new(0.1, 0.1, 0.12, 1.0),
                range: 50.0,
                ..Light::default()
            }
        }

        fn run(&self, scene: &str) {
            match scene {
                "directional" => {
                    self.camera();
                    self.world(0.0, 0.0, -6.0);
                    self.lit();
                    self.material();
                    self.light(Light {
                        r#type: LightType::Directional,
                        direction: Vector3::new(-0.6, -0.5, -0.6),
                        ..Self::base_light()
                    });
                    self.draw("sphere", PrimitiveType::TriangleList);
                }
                "point" => {
                    self.camera();
                    self.world(0.0, 0.0, -6.0);
                    self.lit();
                    self.material();
                    self.light(Light {
                        r#type: LightType::Point,
                        position: Vector3::new(1.5, 1.2, -3.0),
                        constant_attenuation: 0.2,
                        linear_attenuation: 0.25,
                        quadratic_attenuation: 0.05,
                        ..Self::base_light()
                    });
                    self.draw("sphere", PrimitiveType::TriangleList);
                }
                "spot" => {
                    self.camera();
                    self.world(0.0, 0.0, -6.0);
                    self.lit();
                    self.material();
                    self.light(Light {
                        r#type: LightType::Spot,
                        position: Vector3::new(0.0, 2.5, -3.0),
                        direction: Vector3::new(0.1, -1.0, -1.1),
                        constant_attenuation: 1.0,
                        theta: 0.35,
                        phi: 0.8,
                        falloff: 1.5,
                        ..Self::base_light()
                    });
                    self.draw("sphere", PrimitiveType::TriangleList);
                }
                "spot_equal" => {
                    self.camera();
                    self.world(0.0, 0.0, -6.0);
                    self.lit();
                    self.material();
                    self.light(Light {
                        r#type: LightType::Spot,
                        position: Vector3::new(0.0, 2.5, -3.0),
                        direction: Vector3::new(0.1, -1.0, -1.1),
                        constant_attenuation: 1.0,
                        theta: 0.6,
                        phi: 0.6,
                        falloff: 2.0,
                        ..Self::base_light()
                    });
                    self.draw("sphere", PrimitiveType::TriangleList);
                }
                "specular_local" => {
                    self.camera();
                    self.world(0.0, 0.0, -6.0);
                    self.lit();
                    self.material();
                    self.pipeline.borrow_mut().states().local_viewer = true;
                    self.light(Light {
                        r#type: LightType::Directional,
                        direction: Vector3::new(0.4, -0.3, -1.0),
                        ..Self::base_light()
                    });
                    self.light(Light {
                        r#type: LightType::Point,
                        position: Vector3::new(-2.0, -1.0, -3.0),
                        diffuse: Vector4::new(0.2, 0.3, 1.0, 1.0),
                        constant_attenuation: 1.0,
                        ..Self::base_light()
                    });
                    self.draw("sphere", PrimitiveType::TriangleList);
                }
                "fog_vertex_linear" | "fog_table_exp" | "fog_table_exp2" | "fog_table_linear" => {
                    self.camera();
                    self.world(0.0, 0.0, 0.0);
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        let states = pipeline.states();
                        states.lighting = false;
                        states.fog_enable = true;
                        states.fog_color = 0xFF9090A0;
                        match scene {
                            "fog_vertex_linear" => {
                                states.fog_table_mode = FogMode::None;
                                states.fog_vertex_mode = FogMode::Linear;
                                states.fog_start = 4.0;
                                states.fog_end = 14.0;
                            }
                            "fog_table_exp" => {
                                states.fog_table_mode = FogMode::Exponential;
                                states.fog_density = 0.15;
                            }
                            "fog_table_exp2" => {
                                states.fog_table_mode = FogMode::ExponentialSquared;
                                states.fog_density = 0.12;
                            }
                            _ => {
                                states.fog_table_mode = FogMode::Linear;
                                states.fog_start = 3.0;
                                states.fog_end = 12.0;
                            }
                        }
                        let stage = pipeline.stage(0);
                        stage.color_operation = TextureOperation::SelectArgument1;
                        stage.color_argument1 = TextureArgument::Diffuse;
                    }
                    self.draw("floor", PrimitiveType::TriangleList);
                }
                "textured_dxt1" => {
                    self.unlit_textured("dxt1");
                    self.draw("quad", PrimitiveType::TriangleList);
                }
                "textured_dxt3" => {
                    self.unlit_textured("dxt3");
                    self.draw("quad", PrimitiveType::TriangleList);
                }
                "textured_dxt5" => {
                    self.unlit_textured("dxt5");
                    self.draw("quad", PrimitiveType::TriangleList);
                }
                "textured_tga" => {
                    self.unlit_textured("tga");
                    self.draw("quad", PrimitiveType::TriangleList);
                }
                "modulate" => {
                    self.unlit_textured("dxt1");
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        let stage = pipeline.stage(0);
                        stage.color_operation = TextureOperation::Modulate;
                        stage.color_argument2 = TextureArgument::Diffuse;
                        stage.magnification_filter = TextureFilter::Linear;
                        stage.minification_filter = TextureFilter::Linear;
                    }
                    self.draw("quad", PrimitiveType::TriangleList);
                }
                "add" => {
                    self.unlit_textured("dxt1");
                    let second = self.texture("tga");
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        pipeline.set_texture(1, &second);
                        let stage = pipeline.stage(1);
                        stage.color_operation = TextureOperation::Add;
                        stage.color_argument1 = TextureArgument::Texture;
                        stage.color_argument2 = TextureArgument::Current;
                        stage.alpha_operation = TextureOperation::SelectArgument1;
                        stage.alpha_argument1 = TextureArgument::Current;
                        stage.texture_coordinate_index = 0;
                        stage.magnification_filter = TextureFilter::Point;
                        stage.minification_filter = TextureFilter::Point;
                    }
                    self.draw("quad", PrimitiveType::TriangleList);
                }
                "alpha_blend" => {
                    self.unlit_textured("tga");
                    self.draw("quad_back", PrimitiveType::TriangleList);
                    self.unlit_textured("dxt5");
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        let states = pipeline.states();
                        states.alpha_blend_enable = true;
                        states.source_blend = BlendFactor::SourceAlpha;
                        states.destination_blend = BlendFactor::InverseSourceAlpha;
                        let stage = pipeline.stage(0);
                        stage.color_operation = TextureOperation::Modulate;
                        stage.color_argument2 = TextureArgument::Diffuse;
                    }
                    self.draw("quad", PrimitiveType::TriangleList);
                }
                "alpha_test" => {
                    self.unlit_textured("tga");
                    self.draw("quad_back", PrimitiveType::TriangleList);
                    self.unlit_textured("dxt5");
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        let states = pipeline.states();
                        states.alpha_test_enable = true;
                        states.alpha_function = CompareFunction::Greater;
                        states.alpha_reference = 0x80;
                    }
                    self.draw("quad", PrimitiveType::TriangleList);
                }
                "stage_operations" => {
                    self.unlit_textured("dxt1");
                    let second = self.texture("dxt5");
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        pipeline.states().texture_factor = 0x80FF8040;
                        pipeline.set_texture(1, &second);
                        pipeline.set_texture(2, &second);
                        let stage = pipeline.stage(0);
                        stage.color_operation = TextureOperation(5);
                        stage.color_argument1 = TextureArgument::Texture;
                        stage.color_argument2 = TextureArgument::Diffuse;
                        let stage = pipeline.stage(1);
                        stage.color_operation = TextureOperation(13);
                        stage.color_argument1 = TextureArgument::Texture;
                        stage.color_argument2 = TextureArgument::Current;
                        stage.alpha_operation = TextureOperation(4);
                        stage.alpha_argument1 = TextureArgument::Texture;
                        stage.alpha_argument2 = TextureArgument::TextureFactor;
                        stage.result_argument = TextureArgument::Temporary;
                        let stage = pipeline.stage(2);
                        stage.color_operation = TextureOperation(26);
                        stage.color_argument0 = TextureArgument::TextureFactor;
                        stage.color_argument1 = TextureArgument::Temporary;
                        stage.color_argument2 = TextureArgument(TextureArgument::Current.0 | 0x10);
                        stage.alpha_operation = TextureOperation(3);
                        stage.alpha_argument2 = TextureArgument(TextureArgument::Texture.0 | 0x20);
                        let stage = pipeline.stage(3);
                        stage.color_operation = TextureOperation(24);
                        stage.color_argument1 = TextureArgument::Current;
                        stage.color_argument2 = TextureArgument::TextureFactor;
                        stage.alpha_operation = TextureOperation::Disable;
                        let stage = pipeline.stage(4);
                        stage.color_operation = TextureOperation(19);
                        stage.color_argument1 = TextureArgument::Current;
                        stage.color_argument2 = TextureArgument::Diffuse;
                    }
                    self.draw("quad", PrimitiveType::TriangleList);
                }
                "texture_transform" => {
                    self.camera();
                    self.world(0.0, 0.0, -6.0);
                    self.unlit_textured("dxt1");
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        pipeline.states().z_enable = true;
                        let stage = pipeline.stage(0);
                        stage.texture_transform_flags = TextureTransformFlags::Count2;
                        stage.address_u = TextureAddress::Mirror;
                        stage.address_v = TextureAddress::Clamp;
                        stage.magnification_filter = TextureFilter::Linear;
                        stage.minification_filter = TextureFilter::Linear;
                        let mut transform = Matrix4x4::IDENTITY;
                        transform.m11 = 1.7;
                        transform.m12 = 0.4;
                        transform.m21 = -0.3;
                        transform.m22 = 1.4;
                        transform.m31 = -0.2;
                        transform.m32 = -0.15;
                        pipeline.set_texture_transform(0, transform);
                    }
                    self.draw("world_quad", PrimitiveType::TriangleList);
                }
                "texgen_reflection" => {
                    self.camera();
                    self.world(0.0, 0.0, -6.0);
                    self.lit();
                    self.material();
                    self.light(Light {
                        r#type: LightType::Directional,
                        direction: Vector3::new(-0.6, -0.5, -0.6),
                        ..Self::base_light()
                    });
                    let texture = self.texture("dxt1");
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        pipeline.set_texture(0, &texture);
                        let stage = pipeline.stage(0);
                        stage.color_operation = TextureOperation::Modulate;
                        stage.color_argument1 = TextureArgument::Texture;
                        stage.color_argument2 = TextureArgument::Diffuse;
                        stage.texture_coordinate_index =
                            TextureCoordinateGeneration::CameraSpaceReflectionVector.0;
                        stage.texture_transform_flags = TextureTransformFlags::Count2;
                        let mut transform = Matrix4x4::IDENTITY;
                        transform.m11 = 0.5;
                        transform.m22 = -0.5;
                        transform.m41 = 0.5;
                        transform.m42 = 0.5;
                        pipeline.set_texture_transform(0, transform);
                    }
                    self.draw("sphere", PrimitiveType::TriangleList);
                }
                "vertex_colors" => {
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        pipeline.states().lighting = false;
                        let stage = pipeline.stage(0);
                        stage.color_operation = TextureOperation::SelectArgument1;
                        stage.color_argument1 = TextureArgument::Diffuse;
                        stage.alpha_operation = TextureOperation::SelectArgument1;
                        stage.alpha_argument1 = TextureArgument::Diffuse;
                        pipeline.states().alpha_blend_enable = true;
                        pipeline.states().source_blend = BlendFactor::SourceAlpha;
                        pipeline.states().destination_blend = BlendFactor::InverseSourceAlpha;
                    }
                    self.draw("triangles", PrimitiveType::TriangleList);
                    self.camera();
                    self.world(0.6, -0.6, -7.0);
                    self.pipeline.borrow_mut().states().alpha_blend_enable = false;
                    self.draw("fan", PrimitiveType::TriangleFan);
                }
                "primitives" => {
                    self.camera();
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        pipeline.states().lighting = false;
                        let stage = pipeline.stage(0);
                        stage.color_operation = TextureOperation::SelectArgument1;
                        stage.color_argument1 = TextureArgument::Diffuse;
                    }
                    self.world(-1.2, 1.0, -7.0);
                    self.draw("fan", PrimitiveType::TriangleStrip);
                    self.world(1.0, 1.0, -7.0);
                    self.draw("fan", PrimitiveType::LineStrip);
                    self.world(-1.2, -1.0, -7.0);
                    self.draw("fan", PrimitiveType::LineList);
                    self.world(1.0, -1.0, -7.0);
                    self.draw("fan", PrimitiveType::PointList);
                    self.world(0.0, 0.0, -9.0);
                    self.pipeline.borrow_mut().states().fill_mode = FillMode::Wireframe;
                    self.draw("sphere", PrimitiveType::TriangleList);
                }
                "screen_clear" => {
                    self.unlit_textured("tga");
                    self.draw("quad", PrimitiveType::TriangleList);
                    let mut pipeline = self.pipeline.borrow_mut();
                    pipeline.set_viewport(40, 60, 120, 90);
                    pipeline.set_clear_color(0xFFC03010);
                    pipeline.clear(true, false, None);
                    pipeline.set_viewport(0, 0, SIZE as i32, SIZE as i32);
                    pipeline.set_clear_color(0xFF10C030);
                    pipeline.clear(
                        true,
                        true,
                        Some(PixelRectangle {
                            left: 150,
                            top: 20,
                            right: 230,
                            bottom: 250,
                        }),
                    );
                }
                "depth_stencil" => {
                    self.camera();
                    self.world(0.0, 0.0, -6.0);
                    self.lit();
                    self.material();
                    self.light(Light {
                        r#type: LightType::Directional,
                        direction: Vector3::new(-0.6, -0.5, -0.6),
                        ..Self::base_light()
                    });
                    self.draw("sphere", PrimitiveType::TriangleList);
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        let states = pipeline.states();
                        states.lighting = false;
                        states.z_function = CompareFunction::Greater;
                        states.z_write_enable = false;
                        states.z_bias = 2;
                    }
                    self.world(0.0, 0.0, -5.5);
                    self.draw("world_quad", PrimitiveType::TriangleList);
                }
                "lit_textured" => {
                    self.camera();
                    self.world(0.0, 0.0, -6.0);
                    self.lit();
                    self.material();
                    self.light(Light {
                        r#type: LightType::Directional,
                        direction: Vector3::new(-0.6, -0.5, -0.6),
                        ..Self::base_light()
                    });
                    let texture = self.texture("dxt5");
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        pipeline.set_texture(0, &texture);
                        let stage = pipeline.stage(0);
                        stage.color_operation = TextureOperation::Modulate;
                        stage.color_argument1 = TextureArgument::Texture;
                        stage.color_argument2 = TextureArgument::Diffuse;
                        stage.mip_filter = TextureFilter::Linear;
                    }
                    self.draw("sphere", PrimitiveType::TriangleList);
                }
                "vertex_buffers" => {
                    self.camera();
                    self.lit();
                    self.material();
                    self.light(Light {
                        r#type: LightType::Directional,
                        direction: Vector3::new(0.6, -0.5, -0.6),
                        ..Self::base_light()
                    });
                    let sphere = self.geometry("sphere");
                    let fan = self.geometry("fan");
                    let (vertices, indices, fan_vertices, fan_indices) = {
                        let mut pipeline = self.pipeline.borrow_mut();
                        (
                            pipeline.create_vertex_buffer(sphere.format, &sphere.vertices),
                            pipeline.create_index_buffer(&sphere.indices),
                            pipeline.create_vertex_buffer(fan.format, &fan.vertices),
                            pipeline.create_index_buffer(&fan.indices),
                        )
                    };
                    self.world(-0.9, 0.0, -7.0);
                    let half = sphere.indices.len() as u32 / 2 / 3 * 3;
                    self.pipeline.borrow_mut().draw_buffers(
                        PrimitiveType::TriangleList,
                        &vertices,
                        &indices,
                        0,
                        0,
                        half,
                    );
                    self.world(0.9, 0.0, -7.0);
                    self.pipeline.borrow_mut().draw_indexed_vertex_buffer(
                        PrimitiveType::TriangleList,
                        &vertices,
                        0,
                        sphere.count(),
                        &sphere.indices[half as usize..],
                        sphere.indices.len() as u32 - half,
                    );
                    self.pipeline.borrow_mut().states().lighting = false;
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        let stage = pipeline.stage(0);
                        stage.color_argument1 = TextureArgument::Diffuse;
                    }
                    self.world(0.0, -1.2, -7.0);
                    self.pipeline.borrow_mut().draw_buffers(
                        PrimitiveType::TriangleFan,
                        &fan_vertices,
                        &fan_indices,
                        0,
                        0,
                        6,
                    );
                    vertices.dispose();
                    indices.dispose();
                    fan_vertices.dispose();
                    fan_indices.dispose();
                }
                "cube_reflection" => {
                    self.camera();
                    self.world(0.0, 0.0, -6.0);
                    self.lit();
                    self.material();
                    self.light(Light {
                        r#type: LightType::Directional,
                        direction: Vector3::new(-0.6, -0.5, -0.6),
                        ..Self::base_light()
                    });
                    let texture = self.texture("cube");
                    {
                        let mut pipeline = self.pipeline.borrow_mut();
                        pipeline.set_texture(0, &texture);
                        let stage = pipeline.stage(0);
                        stage.color_operation = TextureOperation::Modulate;
                        stage.color_argument1 = TextureArgument::Texture;
                        stage.color_argument2 = TextureArgument::Diffuse;
                        stage.texture_coordinate_index =
                            TextureCoordinateGeneration::CameraSpaceReflectionVector.0;
                    }
                    self.draw("sphere", PrimitiveType::TriangleList);
                }
                _ => panic!("no scene {scene}"),
            }
        }
    }

    fn scenes(data: &str, output: &str, textures: &str) {
        DataFolder::open(data);
        let _ = FileSystem::create_directory(&FileSystem::join(output, "geometry"));
        for (name, geometry) in geometries() {
            FileSystem::write_all_bytes(
                &FileSystem::join(output, &format!("geometry/{name}.bin")),
                &geometry.to_bytes(),
            )
            .expect("the geometry is written");
        }
        let geometry: Vec<(String, Geometry)> = geometries()
            .into_iter()
            .map(|(name, _)| {
                let bytes = FileSystem::read_all_bytes(&FileSystem::join(
                    output,
                    &format!("geometry/{name}.bin"),
                ))
                .expect("the geometry is read");
                (name.to_string(), read_geometry(&bytes))
            })
            .collect();

        let pipeline = RenderPipeline::create(ProfileSection::none()).expect("a graphics device");
        let library =
            TextureLibrary::new(ProfileSection::none(), ProfileSection::none(), &pipeline);
        let mut scenes = Scenes {
            pipeline: pipeline.clone(),
            library: library.clone(),
            geometry,
            textures: Vec::new(),
            traces: Vec::new(),
        };
        let picks = textures_file(textures);
        for key in ["dxt1", "dxt3", "dxt5", "tga", "cube"] {
            let Some((file, name)) = picks
                .iter()
                .find(|(pick, _, _)| pick == key)
                .map(|(_, file, name)| (file.clone(), name.clone()))
            else {
                continue;
            };
            let archive =
                UtfArchive::open(&DataFolder::path(&file)).expect("the texture file opens");
            let root = archive.root();
            library
                .borrow_mut()
                .load_texture(root.directory("Texture library").as_ref(), Some(&name));
            let lease = library
                .borrow_mut()
                .acquire_crc(DacomCrc::compute_str(&name));
            let texture = lease.texture().frame(0).texture();
            println!(
                "texture {key}: {file} {name} {} {}x{}",
                texture.format(),
                texture.width(),
                texture.height()
            );
            scenes.textures.push((key.to_string(), texture));
        }

        for scene in SCENES {
            let trace = Rc::new(RefCell::new(DrawTrace::new()));
            {
                let mut made = BuffersInfo::default();
                let requested = BuffersInfo {
                    width: SIZE,
                    height: SIZE,
                    color_depth: ColorDepth::Bits32,
                    depth_bits: 24,
                    stencil_bits: 8,
                    presentation_interval: 0,
                    buffer_count: 2,
                    flip: true,
                    ..Default::default()
                };
                let mut pipeline = pipeline.borrow_mut();
                assert!(
                    pipeline.create_buffers(0, &requested, &mut made),
                    "the buffers are made"
                );
                pipeline.set_trace(Some(trace.clone()));
                pipeline.set_clear_color(0xFF203050);
                pipeline.begin_scene();
                pipeline.clear(true, true, None);
            }
            scenes.run(scene);
            let mut pipeline = pipeline.borrow_mut();
            pipeline.end_scene();
            pipeline.capture_next_frame(Some(&FileSystem::join(output, &format!("{scene}.bmp"))));
            pipeline.present();
            pipeline.set_trace(None);
            for line in trace.borrow().lines() {
                scenes.traces.push(format!("{scene}: {line}"));
            }
        }
        let mut trace_text = scenes.traces.join("\n");
        trace_text.push('\n');
        FileSystem::write_all_bytes(
            &FileSystem::join(output, "trace.txt"),
            trace_text.as_bytes(),
        )
        .expect("the trace is written");
        present_check(&pipeline);
        drop(scenes.library);
        pipeline.borrow_mut().dispose();
    }

    fn present_check(pipeline: &RenderPipelineRef) {
        let mut pipeline = pipeline.borrow_mut();
        let Some(frame) = pipeline.read_frame() else {
            println!("present: no frame");
            return;
        };
        pipeline.set_gamma_function(1.0, 0.0, 1.0, 0.0);
        let identity = pipeline.gamma_ramp();
        pipeline.set_gamma_function(1.8, 0.02, 0.9, 0.05);
        let gamma = pipeline.gamma_ramp();
        for (name, ramp) in [("identity", identity), ("gamma 1.8", gamma)] {
            let Some(presented) = pipeline.present_offscreen(Some(&ramp)) else {
                println!("present {name}: no capture");
                continue;
            };
            let mut differing = 0;
            let mut maximum = 0;
            for pixel in 0..frame.len() / 4 {
                for channel in 0..3 {
                    let entry = frame[pixel * 4 + channel] as usize;
                    let ramp_channel = 2 - channel;
                    let expected = (ramp[ramp_channel * 256 + entry] as f32 / 65535.0 * 255.0)
                        .round_ties_even() as i32;
                    let delta = (presented[pixel * 4 + channel] as i32 - expected).abs();
                    if delta != 0 {
                        differing += 1;
                    }
                    maximum = maximum.max(delta);
                }
            }
            println!(
                "present {name}: {} channel values, {differing} differ from the CPU ramp lookup, max {maximum}",
                frame.len() / 4 * 3
            );
        }
    }

    fn textures_file(path: &str) -> Vec<(String, String, String)> {
        let text = FileSystem::read_all_bytes(path)
            .map(|bytes| String::from_utf8_lossy(&bytes).into_owned())
            .unwrap_or_default();
        text.lines()
            .filter_map(|line| {
                let mut parts = line.split('|');
                Some((
                    parts.next()?.to_string(),
                    parts.next()?.to_string(),
                    parts.next()?.to_string(),
                ))
            })
            .collect()
    }

    fn fnv(bytes: &[u8]) -> u64 {
        let mut hash = 0xcbf29ce484222325u64;
        for byte in bytes {
            hash ^= *byte as u64;
            hash = hash.wrapping_mul(0x100000001b3);
        }
        hash
    }

    fn decode_dds(file: &str, texture: &str, entry: &str, bytes: &[u8], lines: &mut Vec<String>) {
        let Some(header) = testing::dds_header(bytes) else {
            lines.push(format!("{file}|{texture}|{entry}|noheader"));
            return;
        };
        let format = header.format;
        if format == PixelFormat::Unknown {
            lines.push(format!("{file}|{texture}|{entry}|unknown"));
            return;
        }
        let width = header.width as i32;
        let height = if header.cube {
            width
        } else {
            header.height as i32
        };
        let faces = if header.cube { 6 } else { 1 };
        let chosen = testing::choose_format(format);
        let mut offset = testing::DDS_HEADER_SIZE as usize;
        for face in 0..faces {
            for level in 0..header.file_levels as i32 {
                let level_width = 1.max(width >> level);
                let level_height = 1.max(height >> level);
                let size = testing::level_size(format, level_width, level_height) as usize;
                if level_width <= 0 || offset + size > bytes.len() {
                    lines.push(format!("{file}|{texture}|{entry}|{face}|{level}|short"));
                    return;
                }
                let source = &bytes[offset..offset + size];
                offset += size;
                let decoded = if format.is_compressed() {
                    testing::decode_blocks(format, source, level_width, level_height)
                } else {
                    testing::convert(
                        PixelFormat::A8R8G8B8,
                        level_width,
                        level_height,
                        source,
                        testing::row_bytes(format, level_width),
                        format,
                        &[],
                    )
                };
                let chosen_pixels = if chosen.is_compressed() || chosen == PixelFormat::Unknown {
                    decoded.clone()
                } else {
                    let stored = testing::convert(
                        chosen,
                        level_width,
                        level_height,
                        source,
                        testing::row_bytes(format, level_width),
                        format,
                        &[],
                    );
                    testing::convert(
                        PixelFormat::A8R8G8B8,
                        level_width,
                        level_height,
                        &stored,
                        testing::row_bytes(chosen, level_width),
                        chosen,
                        &[],
                    )
                };
                lines.push(format!(
                    "{file}|{texture}|{entry}|{face}|{level}|{level_width}x{level_height}|{format}|{:016X}|{chosen}|{:016X}",
                    fnv(&decoded),
                    fnv(&chosen_pixels)
                ));
            }
        }
    }

    fn decode_targa(file: &str, texture: &str, entry: &str, bytes: &[u8], lines: &mut Vec<String>) {
        let header = testing::targa_header(bytes);
        if !header.valid || header.width <= 0 || header.height <= 0 {
            lines.push(format!("{file}|{texture}|{entry}|tga|invalid"));
            return;
        }
        let image = testing::decode_targa(bytes, header.width, header.height);
        let decoded = testing::convert(
            PixelFormat::A8R8G8B8,
            header.width,
            header.height,
            &image.pixels,
            image.stride,
            image.format,
            &image.palette,
        );
        let chosen = testing::choose_format(image.format);
        let stored = testing::convert(
            chosen,
            header.width,
            header.height,
            &image.pixels,
            image.stride,
            image.format,
            &image.palette,
        );
        let chosen_pixels = testing::convert(
            PixelFormat::A8R8G8B8,
            header.width,
            header.height,
            &stored,
            testing::row_bytes(chosen, header.width),
            chosen,
            &[],
        );
        lines.push(format!(
            "{file}|{texture}|{entry}|tga|{}x{}|{}|{}|{:016X}|{:016X}|{chosen}|{:016X}",
            header.width,
            header.height,
            image.format,
            image.stride,
            fnv(&image.pixels),
            fnv(&decoded),
            fnv(&chosen_pixels)
        ));
    }

    fn decode(data: &str, output: &str) {
        let mut files: Vec<String> = FileSystem::enumerate_files(data, "*", true)
            .expect("the data folder lists")
            .into_iter()
            .filter(|path| {
                let lower = path.to_ascii_lowercase();
                lower.ends_with(".txm") || lower.ends_with(".mat")
            })
            .map(|path| {
                path[data.len()..]
                    .trim_start_matches(['/', '\\'])
                    .replace('\\', "/")
            })
            .collect();
        files.sort_by_key(|path| path.to_ascii_lowercase());
        let mut lines = Vec::new();
        for file in &files {
            let Some(archive) = UtfArchive::open(&FileSystem::join(data, file)) else {
                lines.push(format!("{file}|noarchive"));
                continue;
            };
            let Some(library) = archive.root().directory("Texture library") else {
                continue;
            };
            for texture in library.children() {
                let name = texture.name();
                if !texture.is_directory() {
                    continue;
                }
                for entry in texture.children() {
                    let entry_name = entry.name();
                    let upper = entry_name.to_ascii_uppercase();
                    if entry.is_directory()
                        || !(upper == "MIPS" || upper == "CUBE" || upper.starts_with("MIP"))
                    {
                        continue;
                    }
                    let bytes = read_entry(&entry);
                    if upper == "MIPS" || upper == "CUBE" {
                        decode_dds(file, &name, &entry_name, &bytes, &mut lines);
                    } else {
                        decode_targa(file, &name, &entry_name, &bytes, &mut lines);
                    }
                }
            }
        }
        let mut text = lines.join("\n");
        text.push('\n');
        FileSystem::write_all_bytes(output, text.as_bytes()).expect("the decode list is written");
        println!("decode: {} files, {} lines", files.len(), lines.len());
    }

    fn stored(data: &str, file: &str, name: &str, output: &str) {
        let archive = UtfArchive::open(&FileSystem::join(data, file)).expect("the archive opens");
        let texture = archive
            .root()
            .directory("Texture library")
            .and_then(|library| library.child(name))
            .expect("the texture exists");
        if let Some(mips) = texture.file("MIPS") {
            let bytes = read_entry(&mips);
            let header = testing::dds_header(&bytes).expect("the header reads");
            let size = testing::level_size(header.format, header.width as i32, header.height as i32)
                as usize;
            let start = testing::DDS_HEADER_SIZE as usize;
            let pixels = testing::decode_blocks(
                header.format,
                &bytes[start..start + size],
                header.width as i32,
                header.height as i32,
            );
            FileSystem::write_all_bytes(output, &pixels).expect("the level is written");
            println!(
                "stored {} {}x{}",
                header.format, header.width, header.height
            );
            return;
        }
        let entry = texture.file("MIP0").expect("the level exists");
        let bytes = read_entry(&entry);
        let header = testing::targa_header(&bytes);
        let image = testing::decode_targa(&bytes, header.width, header.height);
        let chosen = testing::choose_format(image.format);
        let stored = testing::convert(
            chosen,
            header.width,
            header.height,
            &image.pixels,
            image.stride,
            image.format,
            &image.palette,
        );
        FileSystem::write_all_bytes(output, &stored).expect("the level is written");
        println!("stored {chosen} {}x{}", header.width, header.height);
    }

    fn read_entry(entry: &UtfEntry) -> Vec<u8> {
        let mut bytes = vec![0u8; entry.size() as usize];
        let read = entry.read(&mut bytes, 0).max(0) as usize;
        bytes.truncate(read);
        bytes
    }

    fn read_bitmap(path: &str) -> Option<(i32, i32, Vec<u8>)> {
        let bytes = FileSystem::read_all_bytes(path).ok()?;
        let word = |offset: usize| {
            i32::from_le_bytes([
                bytes[offset],
                bytes[offset + 1],
                bytes[offset + 2],
                bytes[offset + 3],
            ])
        };
        let start = word(10) as usize;
        let width = word(18);
        let height = word(22);
        let row = ((width * 3 + 3) & !3) as usize;
        let mut pixels = vec![0u8; (width * height * 3) as usize];
        for y in 0..height as usize {
            let from = start + (height as usize - 1 - y) * row;
            pixels[y * width as usize * 3..(y + 1) * width as usize * 3]
                .copy_from_slice(&bytes[from..from + width as usize * 3]);
        }
        Some((width, height, pixels))
    }

    fn compare(left: &str, right: &str, tolerance: i32, difference: &str) {
        let _ = FileSystem::create_directory(difference);
        for scene in SCENES {
            let file = format!("{scene}.bmp");
            let (Some((width, height, a)), Some((other_width, other_height, b))) = (
                read_bitmap(&FileSystem::join(left, &file)),
                read_bitmap(&FileSystem::join(right, &file)),
            ) else {
                println!("{scene:<20} missing");
                continue;
            };
            if width != other_width || height != other_height {
                println!("{scene:<20} size {width}x{height} vs {other_width}x{other_height}");
                continue;
            }
            let mut exact = 0;
            let mut within = 0;
            let mut maximum = 0;
            let mut total = 0i64;
            let mut map = vec![0u8; a.len()];
            for pixel in 0..(width * height) as usize {
                let delta = (0..3)
                    .map(|channel| {
                        (a[pixel * 3 + channel] as i32 - b[pixel * 3 + channel] as i32).abs()
                    })
                    .max()
                    .unwrap_or(0);
                total += delta as i64;
                maximum = maximum.max(delta);
                if delta == 0 {
                    exact += 1;
                }
                if delta <= tolerance {
                    within += 1;
                }
                let shade = if delta == 0 {
                    0
                } else if delta <= tolerance {
                    80
                } else {
                    255
                };
                map[pixel * 3] = if delta > tolerance { 0 } else { shade };
                map[pixel * 3 + 1] = if delta > tolerance { 0 } else { shade };
                map[pixel * 3 + 2] = shade;
            }
            let count = (width * height) as f64;
            println!(
                "{scene:<20} exact {:6.2}%  within {tolerance} {:6.2}%  max {maximum:3}  mean {:.4}",
                exact as f64 * 100.0 / count,
                within as f64 * 100.0 / count,
                total as f64 / count
            );
            let mut flipped = vec![0u8; map.len() / 3 * 4];
            for pixel in 0..(width * height) as usize {
                flipped[pixel * 4..pixel * 4 + 3].copy_from_slice(&map[pixel * 3..pixel * 3 + 3]);
            }
            let mut rows = vec![0u8; flipped.len()];
            let pitch = width as usize * 4;
            for y in 0..height as usize {
                rows[y * pitch..(y + 1) * pitch].copy_from_slice(
                    &flipped[(height as usize - 1 - y) * pitch..(height as usize - y) * pitch],
                );
            }
            liberty_graphics::Bitmaps::write(
                &FileSystem::join(difference, &file),
                &rows,
                width,
                height,
                width * 4,
            );
        }
    }

    pub fn main() {
        let arguments: Vec<String> = std::env::args().collect();
        match arguments.get(1).map(String::as_str) {
            Some("scenes") if arguments.len() >= 5 => {
                scenes(&arguments[2], &arguments[3], &arguments[4])
            }
            Some("decode") if arguments.len() >= 4 => decode(&arguments[2], &arguments[3]),
            Some("stored") if arguments.len() >= 6 => {
                stored(&arguments[2], &arguments[3], &arguments[4], &arguments[5])
            }
            Some("compare") if arguments.len() >= 5 => compare(
                &arguments[2],
                &arguments[3],
                arguments
                    .get(5)
                    .and_then(|value| value.parse().ok())
                    .unwrap_or(2),
                &arguments[4],
            ),
            _ => {
                println!(
                    "liberty-graphics-scenes scenes <data> <output> <textures.txt> | decode <data> <output.txt> | compare <left> <right> <difference> [tolerance]"
                );
            }
        }
    }
}

fn main() {
    #[cfg(not(target_arch = "wasm32"))]
    tool::main();
}
