use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::CameraDistances;
use crate::common::EngineCameraBase;
use crate::common::GlCapability;
use crate::common::LibraryTexture;
use crate::common::OpenGl;
use crate::common::Shape;
use crate::common::ShapeMap;
use crate::common::ShapeMapBase;
use crate::flight::AsteroidFields;
use crate::flight::ClientSolar;
use crate::flight::CurrentSystem;
use crate::flight::SectionLoadResult;
use crate::flight::Space;
use crate::flight::StarLensFlare;
use crate::flight::StarLensGlow;
use crate::flight::StarPart;
use crate::flight::StarSpineSet;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::SpaceObject;
use liberty_graphics::BlendFactor;
use liberty_graphics::PixelFormat;
use liberty_platform::eq_ignore_case;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static STAR_EFFECTS_STARS: RefCell<Vec<Rc<StarEffectsStar>>> = RefCell::new(Default::default());
    static STAR_EFFECTS_SUN_DETAIL: Cell<f32> = Cell::new(Default::default());
    static STAR_EFFECTS_STAR_SHAPES: Rc<dyn ShapeMap> = StarEffectsStar::initial_shapes();
    static STAR_EFFECTS_STAR_DRAW_PARTS: Cell<bool> = const { Cell::new(true) };
}

pub struct StarEffects;

impl StarEffects {
    pub fn sun_detail() -> f32 {
        STAR_EFFECTS_SUN_DETAIL.with(Cell::get)
    }
    pub fn set_sun_detail(value: f32) {
        STAR_EFFECTS_SUN_DETAIL.with(|cell| cell.set(value));
    }
    pub fn create(solar: &Rc<ClientSolar>) -> Rc<StarEffectsStar> {
        let star = StarEffectsStar::new(solar.clone());
        STAR_EFFECTS_STARS.with(|stars| stars.borrow_mut().push(star.clone()));
        star
    }
    pub fn destroy_all() {
        for star in Self::stars() {
            star.delete();
        }
        Self::set_stars(Vec::new());
    }
    pub fn load_shapes() {
        let path = DataFolder::path("solar\\StarArch.ini");
        if RenderHost::started() {
            StarEffectsStar::shapes().load(&path);
        }
    }
    pub fn unload_shapes() {
        StarEffectsStar::shapes().unload();
    }
    pub fn stars() -> Vec<Rc<StarEffectsStar>> {
        STAR_EFFECTS_STARS.with(|cell| cell.borrow().clone())
    }
    pub fn set_stars(value: Vec<Rc<StarEffectsStar>>) {
        STAR_EFFECTS_STARS.with(|cell| *cell.borrow_mut() = value);
    }
    pub fn has_texture_alpha(shape: Option<&Rc<Shape>>) -> bool {
        shape
            .map_or(PixelFormat::Unknown, |shape| {
                shape.get_pipeline_handle(0).format()
            })
            .has_alpha()
    }
    pub fn read_section(
        file: &str,
        section: Option<&str>,
        nickname: Option<&str>,
        read: &mut dyn FnMut(&mut IniReader),
    ) -> SectionLoadResult {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return SectionLoadResult::CannotOpen;
        }
        while ini.read_header() {
            if !ini.is_header(section.unwrap_or("")) {
                continue;
            }
            while ini.read_value() {
                if !ini.is_value("nickname") {
                    continue;
                }
                if !nickname.is_some_and(|nickname| eq_ignore_case(nickname, &ini.value())) {
                    break;
                }
                while ini.read_value() {
                    read(&mut ini);
                }
                return SectionLoadResult::Found;
            }
        }
        SectionLoadResult::NoSection
    }
    pub fn read_color(ini: &mut IniReader, first: u32) -> Vector {
        Vector::new(
            ini.get_number(first) as f32,
            ini.get_number(first + 1) as f32,
            ini.get_number(first + 2) as f32,
        )
    }
    pub fn set_detail(value: f32) {
        let mut detail = (f64::from(value) * 1.33333) as f32;
        if detail > 1.0 {
            detail = 1.0;
        }
        Self::set_sun_detail(detail);
        for star in Self::stars() {
            star.lens_glow.set_detail(detail);
        }
    }
}

pub struct StarEffectsStar {
    pub this: Weak<Self>,
    pub solar_object: Rc<dyn SpaceObject>,
    pub scale: Cell<f32>,
    pub center_part: RefCell<Option<Rc<StarPart>>>,
    pub glow_part: Rc<StarPart>,
    pub lens_glow: Rc<StarLensGlow>,
    pub lens_flare: Rc<StarLensFlare>,
    pub spine_set: Rc<StarSpineSet>,
    pub intensity_fade_in: Cell<f32>,
    pub intensity_fade_out: Cell<f32>,
    pub occlusion_fade_in: Cell<f32>,
    pub occlusion_fade_out: Cell<f32>,
    pub occlusion_fade: Cell<f32>,
    pub glow_hidden: Cell<f32>,
    pub frame_time: Cell<f32>,
    pub visibility: Cell<f32>,
    pub view_position: Cell<Vector>,
    pub screen_depth: Cell<f32>,
    pub screen_point: Cell<Vector>,
    pub screen_radius: Cell<f32>,
}

impl StarEffectsStar {
    fn initial_shapes() -> Rc<dyn ShapeMap> {
        ShapeMapBase::new_rc()
    }
    pub fn shapes() -> Rc<dyn ShapeMap> {
        STAR_EFFECTS_STAR_SHAPES.with(Clone::clone)
    }
    pub fn static_draw_parts() -> bool {
        STAR_EFFECTS_STAR_DRAW_PARTS.with(Cell::get)
    }
    pub fn set_static_draw_parts(value: bool) {
        STAR_EFFECTS_STAR_DRAW_PARTS.with(|cell| cell.set(value));
    }
    pub const DRAW_SPINES: bool = true;
    pub const DRAW_GLOW: bool = true;
    pub const DRAW_LENS_FLARE: bool = true;
    pub fn new(solar: Rc<ClientSolar>) -> Rc<Self> {
        let star = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            solar_object: solar,
            scale: Cell::new(1000.0),
            center_part: RefCell::new(None),
            glow_part: StarPart::new(),
            lens_glow: StarLensGlow::new(),
            lens_flare: StarLensFlare::new(),
            spine_set: StarSpineSet::new(),
            intensity_fade_in: Cell::new(1.0),
            intensity_fade_out: Cell::new(1.0),
            occlusion_fade_in: Cell::new(2.0),
            occlusion_fade_out: Cell::new(2.0),
            occlusion_fade: Cell::new(0.0),
            glow_hidden: Cell::new(0.0),
            frame_time: Cell::new(0.0),
            visibility: Cell::new(1.0),
            view_position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            screen_depth: Cell::new(0.0),
            screen_point: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            screen_radius: Cell::new(0.0),
        });
        star.lens_glow.set_detail(StarEffects::sun_detail());
        star
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        *self.center_part.borrow_mut() = None;
        self.lens_flare.delete();
    }
    pub fn load(&self, file: &str, name: &str) {
        let mut lens_flare_found = false;
        let mut lens_glow_found = false;
        let mut spines_found = false;
        let mut star_glow_found = false;
        let read_seconds = |ini: &IniReader| {
            let seconds = ini.get_number(0) as f32;
            if seconds == 0.0 { 1e-7 } else { seconds }
        };
        StarEffects::read_section(file, Some("star"), Some(name), &mut |ini| {
            if ini.is_value("radius") {
                self.scale.set(ini.get_number(0) as f32);
            } else if !star_glow_found && ini.is_value("star_glow") {
                star_glow_found =
                    self.glow_part.load(file, Some(&ini.value())) == SectionLoadResult::Found;
            } else if ini.is_value("star_center") {
                let center_part = StarPart::new();
                let found = center_part.load(file, Some(&ini.value())) == SectionLoadResult::Found;
                *self.center_part.borrow_mut() = found.then_some(center_part);
            } else if !lens_flare_found && ini.is_value("lens_flare") {
                lens_flare_found =
                    self.lens_flare.load(file, Some(&ini.value())) == SectionLoadResult::Found;
            } else if !lens_glow_found && ini.is_value("lens_glow") {
                lens_glow_found =
                    self.lens_glow.load(file, Some(&ini.value())) == SectionLoadResult::Found;
            } else if !spines_found && ini.is_value("spines") {
                spines_found =
                    self.spine_set.load(file, Some(&ini.value())) == SectionLoadResult::Found;
            } else if ini.is_value("intensity_fade_in") {
                self.intensity_fade_in.set(read_seconds(ini));
            } else if ini.is_value("intensity_fade_out") {
                self.intensity_fade_out.set(read_seconds(ini));
            } else if ini.is_value("zone_occlusion_fade_in") {
                self.occlusion_fade_in.set(read_seconds(ini));
            } else if ini.is_value("zone_occlusion_fade_out") {
                self.occlusion_fade_out.set(read_seconds(ini));
            }
        });
        self.lens_glow.build();
    }
    pub fn update(&self, seconds: f32) {
        self.frame_time.set(seconds);
        let target = 1.0 - self.glow_hidden.get();
        let mut visibility = self.visibility.get();
        if target > visibility {
            visibility += seconds / self.intensity_fade_in.get();
            if visibility > target {
                visibility = target;
            }
        } else if target < visibility {
            visibility -= seconds / self.intensity_fade_out.get();
            if visibility < target {
                visibility = target;
            }
        }
        self.visibility.set(visibility);

        let center_part = self.center_part.borrow().clone();
        for part in std::iter::once(&self.glow_part).chain(&center_part) {
            if part.shape.borrow().is_none() {
                StarPart::find_shape(part);
            }
        }
    }
    pub fn draw_parts(&self, camera: &Rc<dyn IRenderCamera>, alpha: f32, size: f32) {
        if !Self::static_draw_parts() {
            return;
        }
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::depth_mask(false);
        let near_clip = camera.z_near();
        let far_clip = camera.z_far();
        let engine_camera = EngineCameraBase::from_render_camera(camera);
        engine_camera.set_clip(near_clip, CameraDistances::MAX_Z_FAR);
        OpenGl::set_camera(Some(camera));

        let position = self.solar_object.get_position();
        let mut view = position - camera.position();
        view.normalize();
        let mut right = Vector::cross(view, camera.orientation().get_j());
        right.normalize();
        let up_axis = Vector::cross(right, view);
        let part_size = self.scale.get() * size;
        self.glow_part
            .draw(position, part_size, up_axis, right, alpha);
        let center_part = self.center_part.borrow().clone();
        if let Some(center_part) = center_part {
            center_part.draw(position, part_size, up_axis, right, alpha * alpha);
        }

        engine_camera.set_clip(near_clip, far_clip);
        OpenGl::set_camera(Some(camera));
        OpenGl::depth_mask(true);
        OpenGl::enable(GlCapability::DepthTest);
        OpenGl::enable(GlCapability::CullFace);
    }
    pub fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        self.draw_parts(camera, 1.0, 1.0);
    }
    pub fn get_occlusion(&self, camera: &Rc<dyn IRenderCamera>) -> f32 {
        if let Some(player) = Space::get_player() {
            let mut in_lane = false;
            player.is_using_tradelane(&mut in_lane);
            if in_lane {
                return 1.0;
            }
        }

        let from = camera.position();
        let star_position = self.solar_object.get_position();
        let mut point = Vector::default();
        for nebula in CurrentSystem::get_nebulae() {
            if nebula
                .required_zone()
                .intersect(from, star_position, &mut point)
            {
                return 1.0;
            }
        }
        for asteroid_field in AsteroidFields::all() {
            if asteroid_field
                .required_zone()
                .intersect(from, star_position, &mut point)
            {
                return 1.0;
            }
        }
        0.0
    }
    pub fn draw_first(&self, camera: &Rc<dyn IRenderCamera>) {
        if !ClientConfig::is_option_on(ConfigOption::Effects)
            || !ClientConfig::is_option_on(ConfigOption::Sun)
            || !ClientConfig::is_option_on(ConfigOption::SunEffects)
        {
            return;
        }
        if StarEffects::sun_detail() <= 0.0 {
            return;
        }

        let occlusion = self.get_occlusion(camera);
        let mut occlusion_fade = self.occlusion_fade.get();
        if occlusion > occlusion_fade {
            occlusion_fade += self.frame_time.get() / self.occlusion_fade_out.get();
            if occlusion_fade > occlusion {
                occlusion_fade = occlusion;
            }
        } else if occlusion < occlusion_fade {
            occlusion_fade -= self.frame_time.get() / self.occlusion_fade_in.get();
            if occlusion_fade < occlusion {
                occlusion_fade = occlusion;
            }
        }
        self.occlusion_fade.set(occlusion_fade);
        if occlusion_fade >= 1.0 {
            return;
        }

        let position = self.solar_object.get_position();
        self.view_position
            .set(camera.inverse_transform() * position);
        self.glow_hidden.set(1.0 - self.lens_glow.get_value());
        let mut point = self.screen_point.get();
        let mut screen_depth = self.screen_depth.get();
        let on_screen =
            camera.point_to_screen(&mut point.x, &mut point.y, &mut screen_depth, position);
        self.screen_point.set(point);
        self.screen_depth.set(screen_depth);
        if !on_screen {
            if self.glow_hidden.get() < 1.0 {
                self.lens_glow.fade(self.frame_time.get());
            }
            return;
        }

        point.z = 0.0;
        self.screen_point.set(point);
        if screen_depth < 0.1 {
            screen_depth = 0.1;
            self.screen_depth.set(screen_depth);
        }
        self.screen_radius.set(
            camera.horizontal_projection_constant()
                * camera.z_near()
                * (self.scale.get() / screen_depth),
        );
        let pane = camera.pane();
        let width = pane.right - pane.left + 1;
        let height = pane.bottom - pane.top + 1;
        if self.view_position.get().z >= 0.0 {
            return;
        }
        OpenGl::ortho(
            pane.left as f32,
            pane.right as f32,
            pane.bottom as f32,
            pane.top as f32,
            -1.0,
            0.0,
        );

        let within = |margin: f32| {
            point.x > -margin
                && width as f32 + margin > point.x
                && point.y > -margin
                && height as f32 + margin > point.y
        };

        let mut glow_size = self.lens_glow.radius_scale.get() * self.screen_radius.get() * 2.0;
        if glow_size < 50.0 {
            glow_size = 50.0;
        }
        let glow_visible = within(glow_size);

        let mut spine_size = 0.0f32;
        for spine in self.spine_set.spines.borrow().iter() {
            spine_size = if spine_size < spine.length.get() {
                spine.length.get()
            } else {
                spine_size
            };
        }
        spine_size *= self.screen_radius.get();
        let spines_visible = within(spine_size);

        if !spines_visible && !glow_visible {
            if self.glow_hidden.get() < 1.0 {
                self.lens_glow.fade(5.0);
            }
            return;
        }
        if glow_visible {
            self.lens_glow
                .update_visibility(camera, &self.rc(), self.frame_time.get());
        } else if self.glow_hidden.get() < 1.0 {
            self.lens_glow.fade(self.frame_time.get());
        }

        OpenGl::enable(GlCapability::Blend);
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::disable(GlCapability::DepthTest);
        if spines_visible && Self::DRAW_SPINES {
            self.spine_set
                .draw(&self.rc(), 1.0 - self.occlusion_fade.get());
        }
        if glow_visible && Self::DRAW_GLOW {
            self.lens_glow
                .draw(&self.rc(), 1.0 - self.occlusion_fade.get());
        }
        OpenGl::enable(GlCapability::DepthTest);
        OpenGl::enable(GlCapability::CullFace);
        OpenGl::disable(GlCapability::Blend);
        OpenGl::set_camera(Some(camera));
    }
    pub fn draw_second(&self, camera: &Rc<dyn IRenderCamera>, alpha: f32) {
        if StarEffects::sun_detail() <= 0.0 {
            return;
        }
        let alpha = alpha * (1.0 - self.occlusion_fade.get());
        if alpha * self.visibility.get() > 0.0 && self.view_position.get().z < 0.0 {
            OpenGl::enable(GlCapability::Blend);
            OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::One);
            OpenGl::disable(GlCapability::CullFace);
            OpenGl::disable(GlCapability::DepthTest);
            let pane = camera.pane();
            OpenGl::ortho(
                pane.left as f32,
                pane.right as f32,
                pane.bottom as f32,
                pane.top as f32,
                -1.0,
                0.0,
            );
            if Self::DRAW_LENS_FLARE {
                self.lens_flare.draw(camera, &self.rc(), alpha);
            }
            OpenGl::enable(GlCapability::DepthTest);
            OpenGl::enable(GlCapability::CullFace);
            OpenGl::disable(GlCapability::Blend);
            OpenGl::set_camera(Some(camera));
        }
    }
    pub fn get_center(&self) -> Vector {
        self.solar_object.get_position()
    }
    pub fn get_radius(&self) -> f32 {
        let center_radius = self
            .center_part
            .borrow()
            .as_ref()
            .map_or(0.0, |center_part| center_part.radius.get());
        let glow_radius = self.glow_part.radius.get();
        (if center_radius < glow_radius {
            glow_radius
        } else {
            center_radius
        }) * self.scale.get()
    }
}
