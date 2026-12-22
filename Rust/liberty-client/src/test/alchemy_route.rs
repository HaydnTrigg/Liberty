use crate::ClientConfig;
use crate::flight::EffectMeshes;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_graphics::DrawTrace;
use liberty_rendering::alchemy::FxRandom;
use liberty_rendering::alchemy::FxTransformSelector;
use liberty_rendering::interop::RenderHost;
use std::cell::RefCell;
use std::rc::Rc;

pub struct AlchemyRoute;

impl AlchemyRoute {
    pub const ROUTE: TestRoute = TestRoute::new("alchemy", || Box::pin(Self::run()));
    pub const STEPS: i32 = 60;
    pub const STEP_SECONDS: f32 = 1.0 / 30.0;
    pub fn find_files(root: &str, folder: &str, extension: &str, files: &mut Vec<String>) {
        let Ok(entries) =
            FileSystem::enumerate_file_system_entries(&format!("{root}\\{folder}"), "*")
        else {
            return;
        };
        for entry in entries {
            let name = entry.rsplit(['\\', '/']).next().unwrap_or_default();
            if FileSystem::directory_exists(&entry) {
                Self::find_files(root, &format!("{folder}{name}\\"), extension, files);
            } else if name.len() > extension.len() && name.to_ascii_lowercase().ends_with(extension)
            {
                files.push(format!("{folder}{name}"));
            }
        }
    }
    fn play(id: u32, batched: bool, placement: &Transform, camera: &Rc<dyn IFxCamera>) -> bool {
        let alchemy = RenderHost::alchemy();
        let node = alchemy.create_node();
        let Some(effect) = alchemy.runtime().effect_library().create(Some(&node), id) else {
            node.release();
            return false;
        };
        alchemy.add_node(Some(alchemy.root()), &node);

        effect.set_transform(FxTransformSelector::Local, placement);
        for _ in 0..Self::STEPS {
            effect.update_transforms();
            effect.update(Self::STEP_SECONDS);
        }

        alchemy.set_batching(batched);
        let pipeline = RenderHost::pipeline();
        pipeline.borrow_mut().begin_scene();
        if alchemy.begin() {
            effect.draw(camera);
            alchemy.end();
        }
        pipeline.borrow_mut().end_scene();

        effect.remove_emitters();
        effect.update(Self::STEP_SECONDS);
        effect.remove_nodes();
        effect.dispose();
        alchemy.remove_node(&node);
        node.release();
        true
    }
    async fn run() {
        let begin = TestDriver::milliseconds();
        let root = ClientConfig::current().data_path.borrow().clone();
        let mut files = Vec::new();
        Self::find_files(&root, "", ".ale", &mut files);
        files.sort_by(|first, second| AsciiLowerCaseComparer::compare(first, second).cmp(&0));

        let alchemy = RenderHost::alchemy();
        alchemy.nodes().clear_nodes();
        let effects = alchemy.runtime().effect_library().clone();
        effects.shutdown();
        let mut unread = 0;
        for file in &files {
            let Some(archive) = DataFolder::open_archive(file) else {
                unread += 1;
                continue;
            };
            alchemy.nodes().read(Some(&archive.root()));
            effects.read(Some(&archive.root()));
        }
        let ids: Vec<u32> = effects.archetypes().keys().copied().collect();

        let mut meshes = None;
        EffectMeshes::create_factory(&mut meshes);
        alchemy.runtime().set_mesh_factory(meshes);
        let mut camera_place = Transform::identity();
        camera_place.translation = Vector::new(100.0, -50.0, 160.0);
        let camera: Rc<dyn IFxCamera> = Rc::new(FixedCamera {
            transform: camera_place,
            inverse: camera_place.inverse(),
        });
        let mut placement = Transform::identity();
        placement.orientation.set_orientation(10.0, 20.0, 30.0);
        placement.translation = Vector::new(100.0, -50.0, 25.0);
        FxRandom::reset();
        let trace = Rc::new(RefCell::new(DrawTrace::new()));
        RenderHost::pipeline()
            .borrow_mut()
            .set_trace(Some(trace.clone()));
        let played = ids
            .iter()
            .enumerate()
            .filter(|&(index, &id)| Self::play(id, index & 1 != 0, &placement, &camera))
            .count();
        RenderHost::pipeline().borrow_mut().set_trace(None);
        let draws = trace.borrow().lines().len();

        TestDriver::report(&format!(
            "{} files ({unread} unread), {} effects, {played} played, {draws} draws, {} ms",
            files.len(),
            ids.len(),
            TestDriver::milliseconds() - begin
        ));
        if unread != 0 || ids.is_empty() || played != ids.len() {
            TestDriver::finish(
                false,
                Some(if unread != 0 {
                    "an .ale file was not read"
                } else {
                    "an effect could not be made"
                }),
            );
            return;
        }
        TestDriver::finish(true, None);
    }
}

struct FixedCamera {
    transform: Transform,
    inverse: Transform,
}

impl IRenderCamera for FixedCamera {
    fn pane(&self) -> ViewPane {
        ViewPane::default()
    }
    fn fov_x(&self) -> f32 {
        70.0
    }
    fn fov_y(&self) -> f32 {
        55.0
    }
    fn z_near(&self) -> f32 {
        1.0
    }
    fn z_far(&self) -> f32 {
        100000.0
    }
    fn aspect(&self) -> f32 {
        1.0
    }
    fn horizontal_projection_constant(&self) -> f32 {
        1.0
    }
    fn vertical_projection_constant(&self) -> f32 {
        1.0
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
    fn screen_to_point(&self, _world_vector: &mut Vector, _screen_x: f32, _screen_y: f32) -> f32 {
        0.0
    }
}

impl IFxCamera for FixedCamera {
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
