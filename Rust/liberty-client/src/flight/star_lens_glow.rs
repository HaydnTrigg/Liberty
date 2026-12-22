use crate::common::GlCapability;
use crate::common::LibraryTexture;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Shape;
use crate::flight::CurrentSystem;
use crate::flight::SectionLoadResult;
use crate::flight::Space;
use crate::flight::StarEffects;
use crate::flight::StarEffectsStar;
use crate::flight::StarLensGlowEntry;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use liberty_game::common::GameObject;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemRayHit;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::Solar;
use liberty_graphics::BlendFactor;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static STAR_LENS_GLOW_FIRST_SEGMENT: Cell<i32> = Cell::new(Default::default());
    static STAR_LENS_GLOW_DRAW_WITHOUT_BLENDING: Cell<bool> = Cell::new(Default::default());
    static STAR_LENS_GLOW_RAY_HITS: RefCell<Vec<Rc<PhysicsSystemRayHit>>> = RefCell::new((0..6).map(|_| PhysicsSystemRayHit::new()).collect());
}

#[derive(Default)]
pub struct StarLensGlow {
    pub this: Weak<Self>,
    pub ring: Vec<Rc<StarLensGlowEntry>>,
    pub inner_ring: Vec<Rc<StarLensGlowEntry>>,
    pub diagonals: RefCell<Vec<i32>>,
    pub inner_color: Cell<Vector>,
    pub mixed_color: Cell<Vector>,
    pub outer_color: Cell<Vector>,
    pub radius_scale: Cell<f32>,
    pub detail: Cell<i32>,
    pub max_detail: Cell<i32>,
    pub dropped_detail_levels: Cell<i32>,
    pub shape_name: RefCell<String>,
    pub shape: RefCell<Option<Rc<Shape>>>,
    pub texture_alpha: Cell<bool>,
    pub fade_in_seconds: Cell<f32>,
    pub fade_out_seconds: Cell<f32>,
    pub interior_tween: Cell<f32>,
    pub interior_ray_tween: Cell<f32>,
    pub detail_flare_sizes: Vec<i32>,
}

impl StarLensGlow {
    pub const RING_ENTRIES: i32 = 13;
    pub fn first_segment() -> i32 {
        STAR_LENS_GLOW_FIRST_SEGMENT.with(Cell::get)
    }
    pub fn set_first_segment(value: i32) {
        STAR_LENS_GLOW_FIRST_SEGMENT.with(|cell| cell.set(value));
    }
    pub const SEGMENTS: i32 = 12;
    pub const DRAW_CORE: bool = true;
    pub const CORE_ENTRIES: i32 = 12;
    pub fn draw_without_blending() -> bool {
        STAR_LENS_GLOW_DRAW_WITHOUT_BLENDING.with(Cell::get)
    }
    pub fn set_draw_without_blending(value: bool) {
        STAR_LENS_GLOW_DRAW_WITHOUT_BLENDING.with(|cell| cell.set(value));
    }
    pub fn with_ray_hits<R>(f: impl FnOnce(&RefCell<Vec<Rc<PhysicsSystemRayHit>>>) -> R) -> R {
        STAR_LENS_GLOW_RAY_HITS.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ring: (0..13).map(|_| StarLensGlowEntry::new()).collect(),
            inner_ring: (0..12).map(|_| StarLensGlowEntry::new()).collect(),
            diagonals: RefCell::new(vec![1; 12]),
            inner_color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            mixed_color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            outer_color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            radius_scale: Cell::new(2.0),
            detail: Cell::new(0),
            max_detail: Cell::new(5),
            dropped_detail_levels: Cell::new(0),
            shape_name: RefCell::new(String::new()),
            shape: RefCell::new(None),
            texture_alpha: Cell::new(false),
            fade_in_seconds: Cell::new(0.25),
            fade_out_seconds: Cell::new(0.25),
            interior_tween: Cell::new(0.5),
            interior_ray_tween: Cell::new(1.0),
            detail_flare_sizes: vec![8, 15, 25, 40, 60],
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_detail(&self, detail: f32) {
        self.dropped_detail_levels
            .set(FloatConversion::float_to_int(
                self.max_detail.get() as f32 * (1.0 - detail) + 0.5,
            ));
    }
    pub fn is_blocked(
        star: &Rc<StarEffectsStar>,
        start: Vector,
        end: Vector,
        camera: &Rc<dyn IRenderCamera>,
    ) -> bool {
        let solar = star
            .solar_object
            .get_common_object()
            .filter(|object| Solar::cast_game_object_2(Some(object)).is_some());
        let player = if Space::is_inside() {
            Space::get_player().and_then(|player| ReadOnlySpaceObject::get_common_object(&*player))
        } else {
            None
        };
        let same = |object: &Rc<dyn GameObject>, other: &Option<Rc<dyn GameObject>>| {
            other
                .as_ref()
                .is_some_and(|other| std::ptr::addr_eq(Rc::as_ptr(object), Rc::as_ptr(other)))
        };

        let ray_hits = Self::with_ray_hits(|ray_hits| ray_hits.borrow().clone());
        let count =
            PhysicsSystem::find_ray_collisions(CurrentSystem::get_id(), start, end, &ray_hits);
        let limit = star.screen_radius.get() * 0.65;
        for hit in ray_hits.iter().take(count as usize) {
            let object = hit.required_object();
            if object.is_shield_part(hit.part.get()) {
                continue;
            }
            if same(&object, &solar) || same(&object, &player) {
                continue;
            }
            let mut view = camera
                .inverse_transform()
                .rotate_translate(object.get_transform().translation);
            if view.z > -0.1 {
                view.z = -0.1;
            }
            let size = camera.horizontal_projection_constant()
                * camera.z_near()
                * (-1.0 / view.z)
                * object.get_radius();
            if size > limit {
                return true;
            }
        }
        false
    }
    pub fn hidden_at(
        star: &Rc<StarEffectsStar>,
        camera: &Rc<dyn IRenderCamera>,
        from: Vector,
        distance: f32,
        point: Vector,
    ) -> f32 {
        let mut direction = Vector::default();
        camera.screen_to_point(&mut direction, point.x, point.y);
        direction.normalize();
        let end = from + direction * distance;
        if Self::is_blocked(star, from, end, camera) {
            1.0
        } else {
            0.0
        }
    }
    pub fn diagonal_state(value: f32) -> i32 {
        if value > 0.999 {
            return 1;
        }
        if value < 0.001 {
            return -1;
        }
        0
    }
    pub fn choose_diagonal(
        diagonal: &mut i32,
        outer_first: f32,
        outer_second: f32,
        inner_first: f32,
        inner_second: f32,
    ) {
        let mut first = Self::diagonal_state(inner_first);
        let mut second = Self::diagonal_state(inner_second);
        if first == second {
            first = Self::diagonal_state(outer_first);
            second = Self::diagonal_state(outer_second);
            if first == second {
                return;
            }
        }
        *diagonal = if first == 1 {
            0
        } else if first == -1 || second == 1 {
            1
        } else {
            0
        };
    }
    pub fn load(&self, file: &str, nickname: Option<&str>) -> SectionLoadResult {
        let result = StarEffects::read_section(file, Some("lens_glow"), nickname, &mut |ini| {
            if ini.is_value("shape") {
                *self.shape_name.borrow_mut() = ini.value();
            } else if ini.is_value("radius_scale") {
                self.radius_scale.set(ini.get_number(0) as f32);
            } else if ini.is_value("inner_color") {
                self.inner_color.set(StarEffects::read_color(ini, 0));
            } else if ini.is_value("outer_color") {
                self.outer_color.set(StarEffects::read_color(ini, 0));
            } else if ini.is_value("glow_fade_in_seconds") {
                self.fade_in_seconds.set(ini.get_number(0) as f32);
            } else if ini.is_value("glow_fade_out_seconds") {
                self.fade_out_seconds.set(ini.get_number(0) as f32);
            } else if ini.is_value("interior_tween") {
                self.interior_tween.set(ini.get_number(0) as f32);
            } else if ini.is_value("interior_ray_tween") {
                self.interior_ray_tween.set(ini.get_number(0) as f32);
            } else if ini.is_value("max_LOD") {
                self.max_detail
                    .set(FloatConversion::double_to_int(ini.get_number(0)));
            }
        });
        let interior_tween = self.interior_tween.get();
        self.mixed_color.set(
            self.inner_color.get() * (1.0 - f64::from(interior_tween)) as f32
                + self.outer_color.get() * interior_tween,
        );
        result
    }
    pub fn build(&self) {
        let middle = &self.ring[0];
        middle.u.set(0.5);
        middle.v.set(0.5);
        middle.x.set(0.0);
        middle.y.set(0.0);
        for (point_index, entry) in self.ring.iter().skip(1).enumerate() {
            let angle = point_index as f64 * (f64::from(MathConstants::PI) / 6.0);
            let cosine = angle.cos() as f32;
            let sine = angle.sin() as f32;
            entry.x.set(cosine);
            entry.y.set(-sine);
            entry.u.set(((f64::from(cosine) + 1.0) * 0.5) as f32);
            entry.v.set((0.5 - f64::from(sine) * 0.5) as f32);
        }

        let center_weight = 1.0 - self.interior_tween.get();
        let ring_weight = self.interior_tween.get();
        for (inner, outer) in self.inner_ring.iter().zip(&self.ring[1..]) {
            inner
                .x
                .set(ring_weight * outer.x.get() + center_weight * middle.x.get());
            inner
                .y
                .set(ring_weight * outer.y.get() + center_weight * middle.y.get());
            inner
                .u
                .set(ring_weight * outer.u.get() + center_weight * middle.u.get());
            inner
                .v
                .set(ring_weight * outer.v.get() + center_weight * middle.v.get());
        }
    }
    pub fn update_visibility(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        star: &Rc<StarEffectsStar>,
        seconds: f32,
    ) {
        let rise = seconds / self.fade_in_seconds.get();
        let fall = seconds / self.fade_out_seconds.get();
        let pane = camera.pane();
        let width = pane.right - pane.left + 1;
        let height = pane.bottom - pane.top + 1;
        let point = star.screen_point.get();
        let flare_size = star.screen_radius.get();
        let ring = &self.ring;
        let inner_ring = &self.inner_ring;

        let mut detail = self
            .detail_flare_sizes
            .iter()
            .position(|size| *size as f32 > flare_size)
            .unwrap_or(5) as i32;
        let dropped_detail_levels = self.dropped_detail_levels.get();
        detail = if detail < dropped_detail_levels {
            0
        } else {
            detail - dropped_detail_levels
        };
        if detail > self.max_detail.get() {
            detail = self.max_detail.get();
        }
        self.detail.set(detail);

        let mut glow_size = flare_size * self.radius_scale.get();
        if glow_size < 50.0 {
            glow_size = 50.0;
        }
        let from = camera.position();
        let distance = (star.solar_object.get_position() - from).magnitude();

        let update_key = |key: &StarLensGlowEntry, key_point: Vector, scale: f32| {
            let hidden = if key_point.x > -glow_size
                && width as f32 + glow_size > key_point.x
                && key_point.y > -glow_size
                && height as f32 + glow_size > key_point.y
            {
                Self::hidden_at(star, camera, from, distance, key_point)
            } else {
                1.0
            };
            key.update(hidden, rise, fall, scale);
        };

        let mut key_position = point;
        key_position.x += flare_size * ring[0].x.get();
        key_position.y += flare_size * ring[0].y.get();
        update_key(&ring[0], key_position, 1.0);

        let (mut ring_step, mut inner_step) = match detail {
            1 => (4, 14),
            2 => (2, 14),
            3 => (2, 2),
            4 => (1, 2),
            5 => (1, 1),
            _ => (14, 14),
        };

        let half_shown = |visibility: f32| ((f64::from(visibility) + 1.0) * 0.5) as f32;
        if detail > 2 {
            let scale = half_shown(ring[0].visibility.get());
            for key in inner_ring.iter().step_by(inner_step) {
                key_position = point;
                key_position.x += flare_size * key.x.get() * self.interior_ray_tween.get();
                key_position.y += flare_size * key.y.get() * self.interior_ray_tween.get();
                update_key(key, key_position, scale);
            }
        }
        if detail > 0 {
            let mut scale = half_shown(ring[0].visibility.get());
            for key_index in (1..13).step_by(ring_step) {
                let key = &ring[key_index];
                key_position = point;
                key_position.x += flare_size * key.x.get();
                key_position.y += flare_size * key.y.get();
                if detail > 2 {
                    scale = half_shown(inner_ring[key_index - 1].visibility.get());
                }
                update_key(key, key_position, scale);
            }
        }

        let between = |first: &StarLensGlowEntry, second: &StarLensGlowEntry| {
            let (first, second) = (
                f64::from(first.visibility.get()),
                f64::from(second.visibility.get()),
            );
            (if first > second {
                second * 0.7 + first * 0.3
            } else {
                second * 0.3 + first * 0.7
            }) as f32
        };

        match detail {
            0 => {
                for key in &ring[1..] {
                    key.visibility.set(ring[0].visibility.get());
                }
            }
            1..=4 => {
                while ring_step > 1 {
                    let half = ring_step / 2;
                    for key_index in (1..13).step_by(ring_step) {
                        let mut next = key_index + ring_step;
                        if next > 12 {
                            next -= 12;
                        }
                        ring[key_index + half]
                            .visibility
                            .set(between(&ring[key_index], &ring[next]));
                    }
                    ring_step = half;
                }
                if detail == 2 {
                    for key_index in (0..12).step_by(2) {
                        inner_ring[key_index].visibility.set(
                            (f64::from(
                                ring[key_index + 1].visibility.get() + ring[0].visibility.get(),
                            ) * 0.5) as f32,
                        );
                    }
                }
                if detail > 2 {
                    while inner_step > 1 {
                        let half = inner_step / 2;
                        for key_index in (0..12).step_by(inner_step) {
                            let mut next = key_index + inner_step;
                            if next > 11 {
                                next -= 12;
                            }
                            inner_ring[key_index + half]
                                .visibility
                                .set(between(&inner_ring[key_index], &inner_ring[next]));
                        }
                        inner_step = half;
                    }
                }
            }
            _ => {}
        }
    }
    pub fn fade(&self, seconds: f32) {
        let rise = seconds / self.fade_in_seconds.get();
        let fall = seconds / self.fade_out_seconds.get();
        for key in self.ring.iter().chain(&self.inner_ring) {
            key.update(1.0, rise, fall, 1.0);
        }
    }
    pub fn draw(&self, star: &Rc<StarEffectsStar>, alpha: f32) {
        if self.shape.borrow().is_none() {
            let shape = StarEffectsStar::shapes().find_shape(Some(&self.shape_name.borrow()));
            self.texture_alpha
                .set(StarEffects::has_texture_alpha(shape.as_ref()));
            *self.shape.borrow_mut() = shape;
        }
        let Some(shape) = self.shape.borrow().clone() else {
            return;
        };

        if self.texture_alpha.get() {
            OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::One);
        } else {
            OpenGl::blend_function(BlendFactor::One, BlendFactor::One);
        }
        if Self::draw_without_blending() {
            OpenGl::disable(GlCapability::Blend);
        }

        let point = star.screen_point.get();
        let size = self.radius_scale.get() * star.screen_radius.get();
        let ring = &self.ring;
        let inner_ring = &self.inner_ring;
        let inner =
            |entry: &StarLensGlowEntry| entry.draw(point, size, self.inner_color.get(), alpha);
        let mixed =
            |entry: &StarLensGlowEntry| entry.draw(point, size, self.mixed_color.get(), alpha);
        let outer =
            |entry: &StarLensGlowEntry| entry.draw(point, size, self.outer_color.get(), alpha);
        OpenGl::bind_texture(shape.get_pipeline_handle(0));
        if self.detail.get() < 3 {
            OpenGl::begin(PrimitiveMode::TriangleFan);
            inner(&ring[0]);
            for key_index in 1..Self::RING_ENTRIES {
                outer(&ring[key_index as usize]);
            }
            outer(&ring[1]);
            OpenGl::end();
        } else {
            OpenGl::begin(PrimitiveMode::Triangles);
            for segment_index in Self::first_segment() as usize..Self::SEGMENTS as usize {
                let next = if segment_index + 1 > 11 {
                    segment_index + 1 - 12
                } else {
                    segment_index + 1
                };
                let first = segment_index + 1;
                let second = if segment_index + 2 > 12 {
                    segment_index + 2 - 12
                } else {
                    segment_index + 2
                };
                let diagonal = {
                    let mut diagonals = self.diagonals.borrow_mut();
                    Self::choose_diagonal(
                        &mut diagonals[segment_index],
                        ring[first].visibility.get(),
                        ring[second].visibility.get(),
                        inner_ring[segment_index].visibility.get(),
                        inner_ring[next].visibility.get(),
                    );
                    diagonals[segment_index]
                };
                mixed(&inner_ring[next]);
                mixed(&inner_ring[segment_index]);
                if diagonal == 0 {
                    outer(&ring[first]);
                    mixed(&inner_ring[next]);
                } else {
                    outer(&ring[second]);
                    mixed(&inner_ring[segment_index]);
                }
                outer(&ring[first]);
                outer(&ring[second]);
            }
            OpenGl::end();
            if Self::DRAW_CORE {
                OpenGl::bind_texture(shape.get_pipeline_handle(0));
                OpenGl::begin(PrimitiveMode::TriangleFan);
                inner(&ring[0]);
                for key_index in 0..Self::CORE_ENTRIES {
                    mixed(&inner_ring[key_index as usize]);
                }
                mixed(&inner_ring[0]);
                OpenGl::end();
            }
        }
        if Self::draw_without_blending() {
            OpenGl::enable(GlCapability::Blend);
        }
    }
    pub fn get_value(&self) -> f32 {
        let center = self.ring[0].visibility.get();
        if self.detail.get() == 0 {
            return center;
        }
        let mut sum = 0.0f32;
        for key in &self.ring[1..] {
            sum += key.visibility.get();
        }
        if self.detail.get() < 3 {
            return ((f64::from(sum) / 12.0) * 0.8 + f64::from(center) * 0.2) as f32;
        }
        for key in &self.inner_ring {
            sum += key.visibility.get();
        }
        ((f64::from(sum) / 24.0) * 0.9 + f64::from(center) * 0.1) as f32
    }
}
