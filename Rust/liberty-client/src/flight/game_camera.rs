use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::CameraDistances;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::EngineLightBase;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::Letterbox;
use crate::common::OpenGl;
use crate::common::SoundViewMode;
use crate::common::engine_camera_set_parameter;
use crate::flight::AsteroidField;
use crate::flight::AsteroidFields;
use crate::flight::CameraNebula;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::CurrentSystem;
use crate::flight::DepthSort;
use crate::flight::DepthSortItem;
use crate::flight::DepthSortItemBase;
use crate::flight::EffectSystem;
use crate::flight::EffectType;
use crate::flight::Hud;
use crate::flight::JumpState;
use crate::flight::LargeObjects;
use crate::flight::LodLevel;
use crate::flight::NebulaView;
use crate::flight::NebulaeNebula;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectLod;
use crate::flight::PlanetaryRings;
use crate::flight::PlanetaryRingsPlanetRing;
use crate::flight::Space;
use crate::flight::StarEffects;
use crate::interface::UserCommand;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::BaseWatcher;
use liberty_game::common::GameObject;
use liberty_game::common::GeometrySphere;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::Solar;
use liberty_game::common::SpaceObject;
use liberty_game::common::SpatialPartitionQueryResult;
use liberty_game::common::UniverseZone;
use liberty_game::common::Watcher;
use liberty_graphics::CullMode;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct GameCameraBase {
    pub this: Weak<Self>,
    pub base: EngineCameraBase,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub fov: Cell<f32>,
    pub last_position: Cell<Vector>,
    pub velocity: Cell<Vector>,
    pub clear_color: Cell<bool>,
    pub clear_depth: Cell<bool>,
    pub clear_red: Cell<u8>,
    pub clear_green: Cell<u8>,
    pub clear_blue: Cell<u8>,
}

impl GameCameraBase {
    pub const OBJECT_RANGE: f32 = 10000.0;
    pub fn new() -> Self {
        let value = Self {
            this: Weak::new(),
            base: EngineCameraBase::new(),
            target: Watcher::new(None),
            fov: Cell::new(35.0),
            last_position: Cell::new(Vector::default()),
            velocity: Cell::new(Vector::default()),
            clear_color: Cell::new(false),
            clear_depth: Cell::new(false),
            clear_red: Cell::new(0),
            clear_green: Cell::new(0),
            clear_blue: Cell::new(0),
        };
        value.base.set_fov_x(35.0);
        value
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn stars_shown() -> bool {
        ClientConfig::is_option_on(ConfigOption::Effects)
            && ClientConfig::is_option_on(ConfigOption::Sun)
            && ClientConfig::is_option_on(ConfigOption::SunEffects)
    }
    pub fn edge_distance_squared(
        zone: &Rc<dyn UniverseZone>,
        from: Vector,
        value_inside: f32,
    ) -> f32 {
        let mut direction = zone.get_position() - from;
        let length = FastMath::length(direction);
        direction /= length;
        let edge = zone.get_edge_distance(direction);
        if length <= edge {
            return value_inside;
        }
        let outside = length - edge;
        outside * outside
    }
}

impl Default for GameCameraBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait GameCamera: EngineCamera {
    fn game_camera_base(&self) -> &GameCameraBase;
    fn game_camera_rc(&self) -> Rc<dyn GameCamera>;
    fn is_finished(&self) -> bool {
        game_camera_is_finished(self)
    }
    fn handle_key_event(&self, event: &[UserCommand]) -> bool {
        game_camera_handle_key_event(self, event)
    }
    fn set_clear_color(&self, red: u8, green: u8, blue: u8) {
        let base = self.game_camera_base();
        base.clear_color.set(true);
        base.clear_red.set(red);
        base.clear_green.set(green);
        base.clear_blue.set(blue);
    }
    fn delete(&self) {
        game_camera_delete(self)
    }
    fn set_target(&self, object: Option<&Rc<dyn SpaceObject>>) {
        game_camera_set_target(self, object)
    }
    fn required_target(&self) -> Rc<dyn SpaceObject> {
        self.game_camera_base()
            .target
            .get()
            .expect("The camera looks at no object.")
    }
    fn activate(&self, pane: ViewPane) -> bool {
        game_camera_activate(self, pane)
    }
    fn deactivate(&self) {
        game_camera_deactivate(self)
    }
    fn set_view_pane(&self, pane: ViewPane) {
        game_camera_set_view_pane(self, pane)
    }
    fn setup(&self) {
        Letterbox::update_camera(Some(&self.engine_camera_rc()));
        let base = self.game_camera_base();
        if base.clear_color.get() || base.clear_depth.get() {
            self.clear();
        }
        let camera: Rc<dyn IRenderCamera> = self.game_camera_rc();
        OpenGl::set_viewport_to_camera(Some(&camera));
        OpenGl::set_camera(Some(&camera));
    }
    fn clear(&self) {
        let base = self.game_camera_base();
        let mut letterbox = false;
        let mut red = 0.0f32;
        let mut green = 0.0f32;
        let mut blue = 0.0f32;
        if base.clear_color.get() {
            red = (f64::from(base.clear_red.get()) * (1.0 / 255.0)) as f32;
            green = (f64::from(base.clear_green.get()) * (1.0 / 255.0)) as f32;
            blue = (f64::from(base.clear_blue.get()) * (1.0 / 255.0)) as f32;
            if Letterbox::is_on() {
                letterbox = base.clear_red.get() != 0
                    || base.clear_green.get() != 0
                    || base.clear_blue.get() != 0;
            }
            if letterbox {
                OpenGl::clear_color(0.0, 0.0, 0.0, 1.0);
            } else {
                OpenGl::clear_color(red, green, blue, 1.0);
            }
        }
        if base.clear_color.get() || base.clear_depth.get() {
            OpenGl::set_viewport_to_camera(None);
            OpenGl::clear(base.clear_color.get(), base.clear_depth.get());
            if base.clear_color.get() && letterbox {
                let camera: Rc<dyn IRenderCamera> = self.game_camera_rc();
                OpenGl::set_viewport_to_camera(Some(&camera));
                OpenGl::clear_color(red, green, blue, 1.0);
                OpenGl::clear(true, false);
            }
        }
    }
    fn update(&self, delta: f32) {
        game_camera_update(self, delta)
    }
    fn find_nebulae(&self) {
        let mut fade_distance_squared =
            CameraDistances::fade_distance() * CameraDistances::fade_distance();
        let set_current = |nebula: Option<&Rc<NebulaeNebula>>| {
            CameraNebula::with_current(|current| *current.borrow_mut() = nebula.cloned())
        };
        let get_current = || CameraNebula::with_current(|current| current.borrow().clone());
        let add_far = |nebula: Rc<NebulaeNebula>, distance: f32| {
            let item: Rc<dyn DepthSortItem> = GameCameraNebulaItem::new(nebula, distance);
            DepthSort::lists().add_far(&item);
        };
        set_current(None);
        CameraNebula::set_state(NebulaView::None);
        CameraNebula::set_fade_distance_squared(0.0);
        if !ClientConfig::is_option_on(ConfigOption::Effects)
            || !ClientConfig::is_option_on(ConfigOption::Nebula)
        {
            return;
        }

        for nebula in CurrentSystem::get_nebulae() {
            let distance = GameCameraBase::edge_distance_squared(
                &nebula.required_zone(),
                self.position(),
                0.0,
            );

            if CameraNebula::state() == NebulaView::None {
                let immersion = nebula.get_immersion(self.position());
                if immersion >= 1.0 {
                    CameraNebula::set_state(NebulaView::Inside);
                    set_current(Some(&nebula));
                    let fade = nebula.fade_distance.get();
                    CameraNebula::set_fade_distance_squared(fade * fade);
                    DepthSort::lists().clear();
                    return;
                }
                if immersion > 0.0 {
                    if let Some(current) = get_current() {
                        add_far(current, fade_distance_squared);
                    }
                    CameraNebula::set_state(NebulaView::Near);
                    set_current(Some(&nebula));
                    let fade = nebula.fade_distance.get();
                    CameraNebula::set_fade_distance_squared(fade * fade);
                    continue;
                }
            }
            if CameraNebula::state() == NebulaView::None && distance < fade_distance_squared {
                if let Some(current) = get_current() {
                    add_far(current, fade_distance_squared);
                }
                fade_distance_squared = distance;
                set_current(Some(&nebula));
                continue;
            }
            add_far(nebula, distance);
        }
    }
    fn find_asteroid_fields(&self) {
        let fade_distance = CameraDistances::fade_distance();
        let fade_distance_squared = fade_distance * fade_distance;
        let near_distance_squared =
            ((f64::from(fade_distance) * 0.25) * (f64::from(fade_distance) * 0.25)) as f32;
        if !ClientConfig::is_option_on(ConfigOption::Effects)
            || !ClientConfig::is_option_on(ConfigOption::AsteroidExt)
        {
            return;
        }

        for asteroid_field in AsteroidFields::all() {
            let cube_item = |distance: f32, cube_index: i32| -> Rc<dyn DepthSortItem> {
                GameCameraAsteroidCubeItem::new(asteroid_field.clone(), distance, cube_index)
            };
            let cube_count = asteroid_field.get_piece_count();
            if cube_count == 1 {
                let mut distance = GameCameraBase::edge_distance_squared(
                    &asteroid_field.required_zone(),
                    self.position(),
                    near_distance_squared,
                );
                if distance < near_distance_squared {
                    distance = near_distance_squared;
                }
                if distance < fade_distance_squared {
                    DepthSort::lists().add_near(&cube_item(distance, 0));
                } else {
                    DepthSort::lists().add_far(&cube_item(distance, 0));
                }
                continue;
            }

            let camera_position = self.position();
            let inverse = self.inverse_transform();
            for cube_index in 0..cube_count {
                let position = asteroid_field.get_piece_position(cube_index);
                if self.object_visibility(
                    inverse.rotate_translate(position),
                    asteroid_field.get_piece_radius(cube_index),
                ) < Visibility::PartiallyVisible
                {
                    continue;
                }
                let mut distance = f64::from((position - camera_position).magnitude_squared());
                if f64::from(fade_distance_squared) < distance {
                    DepthSort::lists().add_far(&cube_item(distance as f32, cube_index));
                } else {
                    if f64::from(near_distance_squared) > distance {
                        distance = (f64::from(near_distance_squared) - distance)
                            * f64::from(0.05f32)
                            + f64::from(near_distance_squared);
                    }
                    DepthSort::lists().add_near(&cube_item(distance as f32, cube_index));
                }
            }
        }
    }
    fn find_planet_rings(&self) {
        let fade_distance_squared = (CameraDistances::fade_distance() - 5000.0)
            * (CameraDistances::fade_distance() - 5000.0);
        if !ClientConfig::is_option_on(ConfigOption::Effects) {
            return;
        }

        for ring in PlanetaryRings::rings() {
            let piece_item = |distance: f32, piece_index: i32| -> Rc<dyn DepthSortItem> {
                GameCameraRingPieceItem::new(ring.clone(), distance, piece_index)
            };
            let piece_count = ring.piece_count.get();
            if piece_count == 1 {
                let mut distance = GameCameraBase::edge_distance_squared(
                    &ring.required_zone(),
                    self.position(),
                    1.0,
                );
                if distance < 1.0 {
                    distance = 1.0;
                }
                if distance < fade_distance_squared {
                    DepthSort::lists().add_near(&piece_item(distance, 0));
                } else {
                    DepthSort::lists().add_far(&piece_item(distance, 0));
                }
                continue;
            }

            let camera_position = self.position();
            let inverse = self.inverse_transform();
            for piece_index in 0..piece_count {
                let radius = ring.get_piece_radius(piece_index);
                let Some(position) = ring.get_piece_position(piece_index) else {
                    Log::error("ring piece returned null position pointer");
                    continue;
                };
                if self.object_visibility(inverse.rotate_translate(position), radius)
                    < Visibility::PartiallyVisible
                {
                    continue;
                }
                let mut distance = f64::from((position - camera_position).magnitude_squared());
                if distance > f64::from(fade_distance_squared) {
                    DepthSort::lists().add_far(&piece_item(distance as f32, piece_index));
                } else {
                    let radius_squared = f64::from(radius * radius);
                    if distance < radius_squared {
                        distance = 0.0;
                    } else {
                        distance -= radius_squared;
                    }
                    DepthSort::lists().add_near(&piece_item(distance as f32, piece_index));
                }
            }
        }
    }
    fn render(&self) {
        game_camera_render(self)
    }
    fn render_own(&self) {
        let engine_camera = self.engine_camera_rc();
        let camera: Rc<dyn IRenderCamera> = self.game_camera_rc();
        let set_current = |nebula: Option<&Rc<NebulaeNebula>>| {
            CameraNebula::with_current(|current| *current.borrow_mut() = nebula.cloned())
        };
        let player = Space::get_player().map(|player| player.require_client::<ClientShip>());
        if let Some(player) = player.filter(|player| {
            player.jump_state.get() == JumpState::OutTunnel
                || player.jump_state.get() == JumpState::InTunnel
        }) {
            set_current(None);
            self.set_clip(self.z_near(), CameraDistances::static_far_distance());
            let fov = self.game_camera_base().fov.get();
            if self.fov_x() != fov {
                self.set_fov_x(fov);
            }
            let jump = player.required_jump_effect();
            jump.draw(Some(&camera));
            player.draw(
                &camera,
                &ObjectLod::new_visibility_level(Visibility::Undetermined, LodLevel::NotDrawn),
                None,
            );
            if ClientConfig::is_option_on(ConfigOption::Effects) {
                EffectSystem::draw_list(
                    &camera,
                    FrameTiming::get_delta() as f32,
                    Some(EffectType::JumpEffects),
                );
                EffectSystem::draw_list(
                    &camera,
                    FrameTiming::get_delta() as f32,
                    Some(EffectType::EngineFire),
                );
            }
            if let Some(color) = jump.background_color.get() {
                self.set_clear_color(color.r, color.g, color.b);
            }
            self.engine_camera_base().cut.set(false);
            return;
        }

        let lists = DepthSort::lists();
        lists.clear();
        self.find_nebulae();
        if CameraNebula::state() != NebulaView::Inside {
            self.set_clip(self.z_near(), CameraDistances::MAX_Z_FAR);
            self.find_asteroid_fields();
            self.find_planet_rings();
            self.set_clip(self.z_near(), CameraDistances::static_far_distance());
        }

        let mut far_clip;
        if CameraNebula::state() != NebulaView::Inside {
            far_clip = CameraDistances::static_far_distance();
        } else {
            far_clip = CameraNebula::required_current().get_far_clip();
            if far_clip > CameraDistances::static_far_distance() {
                far_clip = CameraDistances::static_far_distance();
            }
        }
        self.set_clip(self.z_near(), far_clip);
        lists.far_distance.set(far_clip);

        if ClientConfig::is_option_on(ConfigOption::Objects)
            && ClientConfig::is_option_on(ConfigOption::Solar)
        {
            if let Some(spatial) = ObjectDatabase::instance().get_spatial(ObjectTypeSet::solars()) {
                let result = SpatialPartitionQueryResult::new();
                if spatial.query(
                    GeometrySphere::new_sphere_center_sphere_radius(
                        self.position(),
                        GameCameraBase::OBJECT_RANGE,
                    ),
                    &result,
                ) > 0
                {
                    for solar_index in 0..result.count.get() {
                        let object = result
                            .get(solar_index)
                            .and_then(|object| object.as_client_game_object());
                        if let Some(object) = object
                            && !ObjectDatabase::is_large_object(Some(&object))
                        {
                            lists.add_object(&object, &engine_camera);
                        }
                    }
                }
            }
            let hud_object_count = Hud::get_object_count();
            for hud_object_index in 0..hud_object_count {
                lists.add_object(&Hud::get_object(hud_object_index), &engine_camera);
            }
        }
        if ClientConfig::is_option_on(ConfigOption::Solar)
            && ClientConfig::is_option_on(ConfigOption::Objects)
        {
            let objects = LargeObjects::new();
            let mut next = objects.first();
            while let Some(object) = next {
                if ClientConfig::is_option_on(ConfigOption::Planets)
                    || !<dyn GameObject>::downcast::<Solar>(&object.required_common_object())
                        .expect("Specified cast is not valid.")
                        .is_planetary()
                {
                    lists.add_object(&object, &engine_camera);
                }
                next = objects.next();
            }
        }
        if ClientConfig::is_option_on(ConfigOption::Objects) {
            if ClientConfig::is_option_on(ConfigOption::Ships) {
                lists.add_objects(ObjectKind::Ship, &engine_camera);
            }
            if ClientConfig::is_option_on(ConfigOption::Projectiles) {
                lists.add_objects(ObjectKind::Guided, &engine_camera);
                lists.add_objects(ObjectKind::Mine, &engine_camera);
                lists.add_objects(ObjectKind::Countermeasure, &engine_camera);
            }
            if ClientConfig::is_option_on(ConfigOption::Debris) {
                lists.add_objects(ObjectKind::Loot, &engine_camera);
            }
            if ClientConfig::is_option_on(ConfigOption::Debris) {
                lists.add_objects(ObjectKind::Object, &engine_camera);
            }
        }
        lists.sort();

        RenderHost::pipeline().borrow_mut().states().cull_mode = CullMode::Clockwise;
        if CameraNebula::state() != NebulaView::Inside
            && ClientConfig::is_option_on(ConfigOption::Background)
        {
            CurrentSystem::draw_background(Some(&camera));
        }
        lists.draw_far(&engine_camera);
        lists.draw(&engine_camera);

        EngineLightBase::disable_all();
        RenderHost::pipeline().borrow_mut().states().lighting = false;
        if ClientConfig::is_option_on(ConfigOption::Effects) {
            if CameraNebula::state() != NebulaView::None {
                let black = [0.0f32, 0.0, 0.0];
                let fog_end = CameraNebula::required_current().get_fog_end(self.position());
                let fog_start = CameraNebula::required_current().fog_start.get();
                OpenGl::set_fog(&black, fog_start, fog_end);
            } else {
                OpenGl::disable(GlCapability::Fog);
            }
            self.set_clip(self.z_near(), far_clip);
            EffectSystem::draw_list(&camera, FrameTiming::get_delta() as f32, None);
            OpenGl::disable(GlCapability::Fog);
        }
        self.draw_stars();
        RenderHost::pipeline().borrow_mut().states().ambient = 0xFFFFFFFF;

        let mut background_color = CurrentSystem::get_background_color();
        let current = CameraNebula::with_current(|current| current.borrow().clone());
        if let Some(current) = current.filter(|current| current.fog_amount.get() >= 1.0) {
            let fog_color = current.get_flashing_fog_color();
            background_color.r = FloatConversion::float_to_int(fog_color.x * 255.0) as u8;
            background_color.g = FloatConversion::float_to_int(fog_color.y * 255.0) as u8;
            background_color.b = FloatConversion::float_to_int(fog_color.z * 255.0) as u8;
        }
        self.set_clear_color(background_color.r, background_color.g, background_color.b);
        self.engine_camera_base().cut.set(false);
    }
    fn draw_stars(&self) {
        game_camera_draw_stars(self)
    }
    fn draw_stars_first(&self) {
        if !GameCameraBase::stars_shown() {
            return;
        }
        let camera: Rc<dyn IRenderCamera> = self.game_camera_rc();
        for star in StarEffects::stars() {
            if CameraNebula::state() != NebulaView::Inside {
                star.draw_first(&camera);
            } else {
                star.occlusion_fade.set(1.0);
            }
        }
    }
    fn draw_stars_second(&self) {
        if !GameCameraBase::stars_shown() {
            return;
        }
        let camera: Rc<dyn IRenderCamera> = self.game_camera_rc();
        for star in StarEffects::stars() {
            star.draw_second(&camera, 1.0);
        }
    }
    fn get_sound_view_mode(&self) -> SoundViewMode {
        game_camera_get_sound_view_mode(self)
    }
}

pub fn game_camera_is_finished<This: GameCamera + ?Sized>(_this: &This) -> bool {
    false
}

pub fn game_camera_handle_key_event<This: GameCamera + ?Sized>(
    _this: &This,
    _event: &[UserCommand],
) -> bool {
    false
}

pub fn game_camera_delete<This: GameCamera + ?Sized>(this: &This) {
    this.game_camera_base().target.delete();
}

pub fn game_camera_set_target<This: GameCamera + ?Sized>(
    this: &This,
    object: Option<&Rc<dyn SpaceObject>>,
) {
    this.game_camera_base().target.copy_from(object);
}

pub fn game_camera_set_parameter<This: GameCamera + ?Sized>(
    this: &This,
    name: Option<&str>,
    value: Option<&str>,
) -> bool {
    if !engine_camera_set_parameter(this, name, value) {
        return false;
    }
    if name.is_some_and(|name| eq_ignore_case(name, "fovx") || eq_ignore_case(name, "fovy")) {
        this.game_camera_base().fov.set(this.fov_x());
    }
    true
}

pub fn game_camera_activate<This: GameCamera + ?Sized>(this: &This, pane: ViewPane) -> bool {
    let result = this.set_viewport(pane);
    if result {
        this.set_view_pane(pane);
    }
    result
}

pub fn game_camera_deactivate<This: GameCamera + ?Sized>(_this: &This) {}

pub fn game_camera_set_view_pane<This: GameCamera + ?Sized>(this: &This, pane: ViewPane) {
    this.set_pane(pane);
    Letterbox::refresh();
}

pub fn game_camera_update<This: GameCamera + ?Sized>(this: &This, delta: f32) {
    let base = this.game_camera_base();
    let position = this.position();
    if delta != 0.0 {
        base.velocity
            .set((position - base.last_position.get()) / delta);
    }
    base.last_position.set(position);
}

pub fn game_camera_get_velocity<This: GameCamera + ?Sized>(this: &This) -> Vector {
    this.game_camera_base().velocity.get()
}

pub fn game_camera_render<This: GameCamera + ?Sized>(this: &This) {
    this.render_own();
}

pub fn game_camera_draw_stars<This: GameCamera + ?Sized>(this: &This) {
    this.draw_stars_first();
    this.draw_stars_second();
}

pub fn game_camera_get_sound_view_mode<This: GameCamera + ?Sized>(_this: &This) -> SoundViewMode {
    SoundViewMode::Outside
}

impl EngineCamera for GameCameraBase {
    fn engine_camera_base(&self) -> &EngineCameraBase {
        &self.base
    }
    fn engine_camera_rc(&self) -> Rc<dyn EngineCamera> {
        self.rc()
    }
    fn get_velocity(&self) -> Vector {
        game_camera_get_velocity(self)
    }
    fn set_parameter(&self, name: Option<&str>, value: Option<&str>) -> bool {
        game_camera_set_parameter(self, name, value)
    }
}

impl GameCamera for GameCameraBase {
    fn game_camera_base(&self) -> &GameCameraBase {
        self
    }
    fn game_camera_rc(&self) -> Rc<dyn GameCamera> {
        self.rc()
    }
}

impl IRenderCamera for GameCameraBase {
    fn pane(&self) -> ViewPane {
        crate::common::engine_camera_pane(self)
    }
    fn fov_x(&self) -> f32 {
        crate::common::engine_camera_fov_x(self)
    }
    fn fov_y(&self) -> f32 {
        crate::common::engine_camera_fov_y(self)
    }
    fn z_near(&self) -> f32 {
        crate::common::engine_camera_z_near(self)
    }
    fn z_far(&self) -> f32 {
        crate::common::engine_camera_z_far(self)
    }
    fn aspect(&self) -> f32 {
        crate::common::engine_camera_aspect(self)
    }
    fn horizontal_projection_constant(&self) -> f32 {
        crate::common::engine_camera_horizontal_projection_constant(self)
    }
    fn vertical_projection_constant(&self) -> f32 {
        crate::common::engine_camera_vertical_projection_constant(self)
    }
    fn object_visibility(&self, view_position: Vector, radius: f32) -> Visibility {
        crate::common::engine_camera_object_visibility(self, view_position, radius)
    }
    fn point_to_screen(
        &self,
        screen_x: &mut f32,
        screen_y: &mut f32,
        depth: &mut f32,
        world_vector: Vector,
    ) -> bool {
        crate::common::engine_camera_point_to_screen(self, screen_x, screen_y, depth, world_vector)
    }
    fn screen_to_point(&self, world_vector: &mut Vector, screen_x: f32, screen_y: f32) -> f32 {
        crate::common::engine_camera_screen_to_point(self, world_vector, screen_x, screen_y)
    }
}

impl IFxCamera for GameCameraBase {
    fn position(&self) -> Vector {
        crate::common::engine_camera_position(self)
    }
    fn orientation(&self) -> Matrix3 {
        crate::common::engine_camera_orientation(self)
    }
    fn inverse_transform(&self) -> Transform {
        crate::common::engine_camera_inverse_transform(self)
    }
    fn as_render_camera(&self) -> Option<&dyn IRenderCamera> {
        Some(self)
    }
}

pub struct GameCameraNebulaItem {
    pub this: Weak<Self>,
    pub base: DepthSortItemBase,
    pub nebula: Rc<NebulaeNebula>,
}

impl GameCameraNebulaItem {
    pub fn new(nebula: Rc<NebulaeNebula>, distance: f32) -> Rc<Self> {
        let item = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: DepthSortItemBase::new(),
            nebula,
        });
        item.base.distance_squared.set(distance);
        item
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl DepthSortItem for GameCameraNebulaItem {
    fn depth_sort_item_base(&self) -> &DepthSortItemBase {
        &self.base
    }
    fn depth_sort_item_rc(&self) -> Rc<dyn DepthSortItem> {
        self.rc()
    }
    fn render(&self, camera: &Rc<dyn IRenderCamera>) {
        self.nebula.draw_exterior(camera);
        self.nebula.draw_interior(camera);
    }
}

pub struct GameCameraAsteroidCubeItem {
    pub this: Weak<Self>,
    pub base: DepthSortItemBase,
    pub asteroid_field: Rc<AsteroidField>,
    pub cube_index: i32,
}

impl GameCameraAsteroidCubeItem {
    pub fn new(asteroid_field: Rc<AsteroidField>, distance: f32, cube_index: i32) -> Rc<Self> {
        let item = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: DepthSortItemBase::new(),
            asteroid_field,
            cube_index,
        });
        item.base.distance_squared.set(distance);
        item
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl DepthSortItem for GameCameraAsteroidCubeItem {
    fn depth_sort_item_base(&self) -> &DepthSortItemBase {
        &self.base
    }
    fn depth_sort_item_rc(&self) -> Rc<dyn DepthSortItem> {
        self.rc()
    }
    fn render(&self, camera: &Rc<dyn IRenderCamera>) {
        self.asteroid_field.draw_piece(camera, self.cube_index);
    }
}

pub struct GameCameraRingPieceItem {
    pub this: Weak<Self>,
    pub base: DepthSortItemBase,
    pub ring: Rc<PlanetaryRingsPlanetRing>,
    pub piece_index: i32,
}

impl GameCameraRingPieceItem {
    pub fn new(ring: Rc<PlanetaryRingsPlanetRing>, distance: f32, piece_index: i32) -> Rc<Self> {
        let item = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: DepthSortItemBase::new(),
            ring,
            piece_index,
        });
        item.base.distance_squared.set(distance);
        item
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl DepthSortItem for GameCameraRingPieceItem {
    fn depth_sort_item_base(&self) -> &DepthSortItemBase {
        &self.base
    }
    fn depth_sort_item_rc(&self) -> Rc<dyn DepthSortItem> {
        self.rc()
    }
    fn render(&self, camera: &Rc<dyn IRenderCamera>) {
        self.ring.draw_piece(camera, self.piece_index);
    }
}
