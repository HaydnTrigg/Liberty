use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::BeamArchetype;
use crate::common::BeamHeadTexture;
use crate::common::BeamTrailTexture;
use crate::common::BeamType;
use crate::common::EffectArchetype;
use crate::common::FrameTiming;
use crate::common::LibraryTexture;
use crate::common::PipelineVertex;
use crate::common::PrimitiveBuilder;
use crate::common::PrimitiveBuilderBase;
use crate::common::Required;
use crate::common::Shape;
use crate::common::ShapeMapBase;
use crate::flight::Effect;
use crate::flight::EffectBase;
use crate::flight::EffectSystem;
use crate::flight::EffectType;
use crate::flight::EffectTypes;
use crate::flight::Space;
use crate::flight::effect_delete;
use crate::flight::effect_in_view;
use crate::flight::effect_stop;
use glam::{Affine3, Vec3};
use liberty_engine::cameras::IRenderCamera;
use liberty_graphics::BlendFactor;
use liberty_graphics::CullMode;
use liberty_platform::Log;
use liberty_rendering::PipelineExtensions;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static BEAM_EFFECT_BUILDER: Rc<dyn PrimitiveBuilder<PipelineVertex>> = BeamEffect::initial_builder();
    static BEAM_EFFECT_TEXTURE: RefCell<Option<Rc<Shape>>> = RefCell::new(Default::default());
    static BEAM_EFFECT_ALIVE_COUNT: Cell<i32> = Cell::new(Default::default());
}

pub struct BeamEffect {
    pub this: Weak<Self>,
    pub base: EffectBase,
    pub beam_look: RefCell<Option<Rc<BeamArchetype>>>,
    pub shown: Cell<bool>,
    pub hit: Cell<bool>,
    pub player_shot: Cell<bool>,
    pub radius: f32,
    pub elapsed: Cell<f32>,
    pub fade_time_left: Cell<f32>,
    pub pass_time: Cell<f32>,
}

impl BeamEffect {
    fn initial_builder() -> Rc<dyn PrimitiveBuilder<PipelineVertex>> {
        PrimitiveBuilderBase::<PipelineVertex>::new_rc(None, 128)
    }
    pub fn builder() -> Rc<dyn PrimitiveBuilder<PipelineVertex>> {
        BEAM_EFFECT_BUILDER.with(Clone::clone)
    }
    pub const FADE_TIME: f32 = 0.3;
    pub fn with_texture<R>(f: impl FnOnce(&RefCell<Option<Rc<Shape>>>) -> R) -> R {
        BEAM_EFFECT_TEXTURE.with(f)
    }
    pub fn alive_count() -> i32 {
        BEAM_EFFECT_ALIVE_COUNT.with(Cell::get)
    }
    pub fn set_alive_count(value: i32) {
        BEAM_EFFECT_ALIVE_COUNT.with(|cell| cell.set(value));
    }
    pub fn new(kind: EffectType) -> Rc<Self> {
        Self::set_alive_count(Self::alive_count() + 1);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EffectBase::new(kind),
            beam_look: RefCell::new(None),
            shown: Cell::new(false),
            hit: Cell::new(false),
            player_shot: Cell::new(false),
            radius: 50.0,
            elapsed: Cell::new(-1.0),
            fade_time_left: Cell::new(-1.0),
            pass_time: Cell::new(0.1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn draw_batch(camera: &Rc<dyn IRenderCamera>) {
        let pipeline = RenderHost::pipeline();
        pipeline.borrow_mut().stage(0).texture_coordinate_index = 0;
        MaterialStates::modulate(pipeline.borrow_mut().stage(0));
        MaterialStates::disable(pipeline.borrow_mut().stage(1));
        MaterialStates::vertex_color(pipeline.borrow_mut().states());
        let texture = Self::with_texture(|texture| Required::require(texture.borrow().as_ref()))
            .get_pipeline_handle(0);
        pipeline.borrow_mut().set_texture(0, &texture);
        let lighting;
        {
            let mut pipeline = pipeline.borrow_mut();
            let states = pipeline.states();
            states.clipping = true;
            states.cull_mode = CullMode::None;
            states.z_enable = true;
            states.z_write_enable = false;
            states.alpha_blend_enable = true;
            states.source_blend = BlendFactor::One;
            states.destination_blend = BlendFactor::One;
            lighting = states.lighting;
            states.lighting = false;
        }
        pipeline
            .borrow_mut()
            .set_model_view_transform(&camera.inverse_transform());

        let builder = Self::builder();
        builder.set_pipeline(Some(pipeline.clone()));
        builder.end_indexed();
        builder.set_pipeline(None);

        let mut pipeline = pipeline.borrow_mut();
        let states = pipeline.states();
        states.lighting = lighting;
        states.alpha_blend_enable = false;
        states.z_write_enable = true;
        states.cull_mode = CullMode::Clockwise;
        states.color_vertex = false;
    }
    pub fn draw_spear(&self, world: Affine3, traveled: f32, fade: f32) {
        let look = self.required_look();
        let builder = Self::builder();
        let mut width = look.core_width.get();
        if traveled == 0.0 && self.player_shot.get() && !Space::is_inside() {
            width = look.flash_size.get();
        }
        let mut head = look.head_width.get();
        if head < width {
            head = width;
        }
        let tip = look.tip_length.get() - width;
        let tail = look.tail_length.get() - width;

        let core_x = Vec3::new(width, 0.0, 0.0);
        let core_y = Vec3::new(0.0, width, 0.0);
        let head_x = Vec3::new(head, 0.0, 0.0);
        let head_y = Vec3::new(0.0, head, 0.0);
        let front = Vec3::new(0.0, 0.0, -(tip * traveled + width));
        let back = Vec3::new(0.0, 0.0, tail * traveled + width);
        let center = world.translation;
        let core_right = world.transform_point3(core_x);
        let core_left = world.transform_point3(-core_x);
        let core_up = world.transform_point3(core_y);
        let core_down = world.transform_point3(-core_y);
        let head_right = world.transform_point3(head_x);
        let head_left = world.transform_point3(-head_x);
        let head_up = world.transform_point3(head_y);
        let head_down = world.transform_point3(-head_y);
        let tip_point = world.transform_point3(front);
        let tail_point = world.transform_point3(back);

        let mut head_start = 0.0f32;
        let mut head_end = 0.0f32;
        Self::texture_range(
            look.head_texture.get() == BeamHeadTexture::Ball,
            0.0,
            0.5,
            0.5,
            1.0,
            &mut head_start,
            &mut head_end,
        );
        let middle = (head_start + head_end) * 0.5;
        let mut trail_start = 0.0f32;
        let mut trail_end = 0.0f32;
        Self::texture_range(
            look.trail_texture.get() == BeamTrailTexture::Thin,
            0.0,
            0.45,
            0.55,
            1.0,
            &mut trail_start,
            &mut trail_end,
        );
        let head_brightness = fade * look.head_brightness.get();
        let trail_brightness = fade * look.trail_brightness.get();

        builder.color3f(
            head_brightness * look.core_color.get().x,
            head_brightness * look.core_color.get().y,
            head_brightness * look.core_color.get().z,
        );
        builder.tex_coord2f(0.75, middle);
        let head_center_vertex = u32::from(builder.vertex3f(center.x, center.y, center.z));
        builder.color3f(
            head_brightness * look.outer_color.get().x,
            head_brightness * look.outer_color.get().y,
            head_brightness * look.outer_color.get().z,
        );
        builder.tex_coord2f(0.5, head_start);
        let head_right_vertex =
            u32::from(builder.vertex3f(head_right.x, head_right.y, head_right.z));
        builder.tex_coord2f(0.5, head_end);
        let head_up_vertex = u32::from(builder.vertex3f(head_up.x, head_up.y, head_up.z));
        builder.tex_coord2f(1.0, head_end);
        let head_left_vertex = u32::from(builder.vertex3f(head_left.x, head_left.y, head_left.z));
        builder.tex_coord2f(1.0, head_start);
        let head_down_vertex = u32::from(builder.vertex3f(head_down.x, head_down.y, head_down.z));

        builder.color3f(
            trail_brightness * look.core_color.get().x,
            trail_brightness * look.core_color.get().y,
            trail_brightness * look.core_color.get().z,
        );
        builder.tex_coord2f(0.0, trail_start);
        let trail_center_vertex = u32::from(builder.vertex3f(center.x, center.y, center.z));
        builder.color3f(
            trail_brightness * look.tip_color.get().x,
            trail_brightness * look.tip_color.get().y,
            trail_brightness * look.tip_color.get().z,
        );
        builder.tex_coord2f(0.25, trail_end);
        let tip_vertex = u32::from(builder.vertex3f(tip_point.x, tip_point.y, tip_point.z));
        builder.color3f(
            trail_brightness * look.tail_color.get().x,
            trail_brightness * look.tail_color.get().y,
            trail_brightness * look.tail_color.get().z,
        );
        builder.tex_coord2f(0.25, trail_end);
        let tail_vertex = u32::from(builder.vertex3f(tail_point.x, tail_point.y, tail_point.z));
        builder.color3f(
            trail_brightness * look.outer_color.get().x,
            trail_brightness * look.outer_color.get().y,
            trail_brightness * look.outer_color.get().z,
        );
        builder.tex_coord2f(0.25, trail_start);
        let core_right_vertex =
            u32::from(builder.vertex3f(core_right.x, core_right.y, core_right.z));
        let core_left_vertex = u32::from(builder.vertex3f(core_left.x, core_left.y, core_left.z));
        let core_up_vertex = u32::from(builder.vertex3f(core_up.x, core_up.y, core_up.z));
        let core_down_vertex = u32::from(builder.vertex3f(core_down.x, core_down.y, core_down.z));

        builder.index_triangle(head_center_vertex, head_right_vertex, head_up_vertex);
        builder.index_triangle(head_center_vertex, head_left_vertex, head_up_vertex);
        builder.index_triangle(head_center_vertex, head_left_vertex, head_down_vertex);
        builder.index_triangle(head_center_vertex, head_right_vertex, head_down_vertex);
        builder.index_triangle(trail_center_vertex, tip_vertex, core_right_vertex);
        builder.index_triangle(trail_center_vertex, tip_vertex, core_left_vertex);
        builder.index_triangle(trail_center_vertex, tip_vertex, core_up_vertex);
        builder.index_triangle(trail_center_vertex, tip_vertex, core_down_vertex);
        builder.index_triangle(trail_center_vertex, tail_vertex, core_right_vertex);
        builder.index_triangle(trail_center_vertex, tail_vertex, core_left_vertex);
        builder.index_triangle(trail_center_vertex, tail_vertex, core_up_vertex);
        builder.index_triangle(trail_center_vertex, tail_vertex, core_down_vertex);
    }
    pub fn draw_bolt(&self, world: Affine3, traveled: f32, fade: f32) {
        let look = self.required_look();
        let builder = Self::builder();
        let mut width = look.core_width.get();
        if traveled == 0.0 {
            width = look.flash_size.get();
        }
        let mut head = look.head_width.get();
        if head < width {
            head = width;
        }
        let mut tip = look.tip_length.get() - width;
        let mut tail = look.tail_length.get() - width;
        let mut core = look.core_length.get();
        if tip < 0.0 {
            tip = 0.0;
        }
        if tail < 0.0 {
            tail = 0.0;
        }
        if core < 0.0 {
            core = 0.0;
        }

        let core_x = Vec3::new(width, 0.0, 0.0);
        let core_y = Vec3::new(0.0, width, 0.0);
        let head_x = Vec3::new(head, 0.0, 0.0);
        let head_y = Vec3::new(0.0, head, 0.0);
        let offset = Vec3::new(0.0, 0.0, core * traveled);
        let front = Vec3::new(0.0, 0.0, -(tip * traveled + width));
        let back = Vec3::new(0.0, 0.0, tail * traveled + width);
        let center = world.translation;
        let core_right = world.transform_point3(core_x);
        let core_left = world.transform_point3(-core_x);
        let core_up = world.transform_point3(core_y);
        let core_down = world.transform_point3(-core_y);
        let head_right = world.transform_point3(head_x);
        let head_left = world.transform_point3(-head_x);
        let head_up = world.transform_point3(head_y);
        let head_down = world.transform_point3(-head_y);
        let tip_point = world.transform_point3(front);
        let tail_point = world.transform_point3(back + offset);
        let core_end = world.transform_point3(offset);
        let core_end_right = world.transform_point3(core_x + offset);
        let core_end_left = world.transform_point3(-core_x + offset);
        let core_end_up = world.transform_point3(core_y + offset);
        let core_end_down = world.transform_point3(-core_y + offset);

        let mut head_start = 0.0f32;
        let mut head_end = 0.0f32;
        Self::texture_range(
            look.head_texture.get() == BeamHeadTexture::Ball,
            0.0,
            0.5,
            0.5,
            1.0,
            &mut head_start,
            &mut head_end,
        );
        let middle = (head_start + head_end) * 0.5;
        let mut trail_start = 0.0f32;
        let mut trail_end = 0.0f32;
        Self::texture_range(
            look.trail_texture.get() == BeamTrailTexture::Thin,
            0.0,
            0.45,
            0.55,
            1.0,
            &mut trail_start,
            &mut trail_end,
        );
        let head_brightness = fade * look.head_brightness.get();
        let trail_brightness = fade * look.trail_brightness.get();

        builder.color3f(
            head_brightness * look.core_color.get().x,
            head_brightness * look.core_color.get().y,
            head_brightness * look.core_color.get().z,
        );
        builder.tex_coord2f(0.75, middle);
        let head_center_vertex = u32::from(builder.vertex3f(center.x, center.y, center.z));
        builder.color3f(
            head_brightness * look.outer_color.get().x,
            head_brightness * look.outer_color.get().y,
            head_brightness * look.outer_color.get().z,
        );
        builder.tex_coord2f(0.5, head_start);
        let head_right_vertex =
            u32::from(builder.vertex3f(head_right.x, head_right.y, head_right.z));
        builder.tex_coord2f(1.0, head_start);
        let head_up_vertex = u32::from(builder.vertex3f(head_up.x, head_up.y, head_up.z));
        builder.tex_coord2f(1.0, head_end);
        let head_left_vertex = u32::from(builder.vertex3f(head_left.x, head_left.y, head_left.z));
        builder.tex_coord2f(0.5, head_end);
        let head_down_vertex = u32::from(builder.vertex3f(head_down.x, head_down.y, head_down.z));

        builder.color3f(
            trail_brightness * look.core_color.get().x,
            trail_brightness * look.core_color.get().y,
            trail_brightness * look.core_color.get().z,
        );
        builder.tex_coord2f(0.0, trail_end);
        let trail_center_vertex = u32::from(builder.vertex3f(center.x, center.y, center.z));
        builder.color3f(
            trail_brightness * look.tip_color.get().x,
            trail_brightness * look.tip_color.get().y,
            trail_brightness * look.tip_color.get().z,
        );
        builder.tex_coord2f(0.25, trail_start);
        let tip_vertex = u32::from(builder.vertex3f(tip_point.x, tip_point.y, tip_point.z));
        builder.color3f(
            trail_brightness * look.outer_color.get().x,
            trail_brightness * look.outer_color.get().y,
            trail_brightness * look.outer_color.get().z,
        );
        builder.tex_coord2f(0.25, trail_end);
        let core_right_vertex =
            u32::from(builder.vertex3f(core_right.x, core_right.y, core_right.z));
        let core_left_vertex = u32::from(builder.vertex3f(core_left.x, core_left.y, core_left.z));
        let core_up_vertex = u32::from(builder.vertex3f(core_up.x, core_up.y, core_up.z));
        let core_down_vertex = u32::from(builder.vertex3f(core_down.x, core_down.y, core_down.z));
        builder.color3f(
            trail_brightness * look.secondary_core_color.get().x,
            trail_brightness * look.secondary_core_color.get().y,
            trail_brightness * look.secondary_core_color.get().z,
        );
        builder.tex_coord2f(0.0, trail_start);
        let core_end_vertex = u32::from(builder.vertex3f(core_end.x, core_end.y, core_end.z));
        builder.color3f(
            trail_brightness * look.tail_color.get().x,
            trail_brightness * look.tail_color.get().y,
            trail_brightness * look.tail_color.get().z,
        );
        builder.tex_coord2f(0.25, trail_end);
        let tail_vertex = u32::from(builder.vertex3f(tail_point.x, tail_point.y, tail_point.z));
        builder.color3f(
            trail_brightness * look.secondary_outer_color.get().x,
            trail_brightness * look.secondary_outer_color.get().y,
            trail_brightness * look.secondary_outer_color.get().z,
        );
        builder.tex_coord2f(0.25, trail_start);
        let core_end_right_vertex =
            u32::from(builder.vertex3f(core_end_right.x, core_end_right.y, core_end_right.z));
        let core_end_left_vertex =
            u32::from(builder.vertex3f(core_end_left.x, core_end_left.y, core_end_left.z));
        let core_end_up_vertex =
            u32::from(builder.vertex3f(core_end_up.x, core_end_up.y, core_end_up.z));
        let core_end_down_vertex =
            u32::from(builder.vertex3f(core_end_down.x, core_end_down.y, core_end_down.z));

        builder.index_triangle(head_center_vertex, head_right_vertex, head_up_vertex);
        builder.index_triangle(head_center_vertex, head_left_vertex, head_up_vertex);
        builder.index_triangle(head_center_vertex, head_left_vertex, head_down_vertex);
        builder.index_triangle(head_center_vertex, head_right_vertex, head_down_vertex);
        builder.index_triangle(trail_center_vertex, tip_vertex, core_right_vertex);
        builder.index_triangle(trail_center_vertex, tip_vertex, core_left_vertex);
        builder.index_triangle(trail_center_vertex, tip_vertex, core_up_vertex);
        builder.index_triangle(trail_center_vertex, tip_vertex, core_down_vertex);
        builder.index_quad(
            trail_center_vertex,
            core_end_vertex,
            core_end_right_vertex,
            core_right_vertex,
        );
        builder.index_quad(
            trail_center_vertex,
            core_end_vertex,
            core_end_left_vertex,
            core_left_vertex,
        );
        builder.index_quad(
            trail_center_vertex,
            core_end_vertex,
            core_end_up_vertex,
            core_up_vertex,
        );
        builder.index_quad(
            trail_center_vertex,
            core_end_vertex,
            core_end_down_vertex,
            core_down_vertex,
        );
        builder.index_triangle(core_end_vertex, tail_vertex, core_end_right_vertex);
        builder.index_triangle(core_end_vertex, tail_vertex, core_end_left_vertex);
        builder.index_triangle(core_end_vertex, tail_vertex, core_end_up_vertex);
        builder.index_triangle(core_end_vertex, tail_vertex, core_end_down_vertex);
    }
    pub fn set_speed(&self, speed: f32) {
        let beam_look = self.beam_look.borrow().clone();
        if let Some(beam_look) = beam_look {
            self.pass_time
                .set((beam_look.core_length.get() + beam_look.tail_length.get() + 7.5) / speed);
        } else {
            self.pass_time.set(50.0 / speed);
        }
    }
    fn required_look(&self) -> Rc<BeamArchetype> {
        self.beam_look
            .borrow()
            .clone()
            .expect("The beam effect has no look.")
    }
    pub fn texture_range(
        first: bool,
        first_start: f32,
        first_end: f32,
        second_start: f32,
        second_end: f32,
        start: &mut f32,
        end: &mut f32,
    ) {
        if first {
            *start = first_start;
            *end = first_end;
        } else {
            *start = second_start;
            *end = second_end;
        }
    }
}

impl Effect for BeamEffect {
    fn effect_base(&self) -> &EffectBase {
        &self.base
    }
    fn effect_rc(&self) -> Rc<dyn Effect> {
        self.rc()
    }
    fn get_sphere(&self, center: &mut Vec3) -> f32 {
        let world = self.get_world_transform();
        *center = world.translation;
        self.radius
    }
    fn is_active(&self) -> bool {
        true
    }
    fn update_visibility(&self, _seconds: f32, camera: &Rc<dyn IRenderCamera>) -> bool {
        if Self::with_texture(|texture| texture.borrow().is_some()) {
            if self.base.priority.get() >= EffectSystem::minimum_priority() {
                let mut center = Vec3::default();
                let radius = self.get_sphere(&mut center);
                let view = camera.inverse_transform().transform_point3(center);
                let depth = -view.z;
                if depth + radius > camera.z_near() {
                    let distance = EffectTypes::require(self.base.kind.get()).draw_distance();
                    if depth - radius < distance {
                        self.shown.set(effect_in_view(camera, view, radius));
                    }
                }
            } else {
                effect_stop(self);
            }
        }
        self.shown.get()
    }
    fn update(&self, seconds: f32, _camera: &Rc<dyn IRenderCamera>) -> bool {
        if !ClientConfig::is_option_on(ConfigOption::Particles) {
            return false;
        }
        if !FrameTiming::is_game_suspended() {
            if self.elapsed.get() >= 0.0 {
                self.elapsed.set(self.elapsed.get() + seconds);
            } else {
                self.elapsed.set(0.0);
            }
            if self.fade_time_left.get() > 0.0 {
                self.fade_time_left.set(self.fade_time_left.get() - seconds);
                if self.fade_time_left.get() <= 0.0 {
                    effect_stop(self);
                    return false;
                }
            }
        }
        true
    }
    fn draw(&self, _camera: &Rc<dyn IRenderCamera>) {
        self.shown.set(false);
        if !ClientConfig::is_option_on(ConfigOption::Particles) {
            return;
        }

        let world = self.get_world_transform();
        let mut traveled = 1.0f32;
        if self.elapsed.get() < self.pass_time.get() {
            traveled = self.elapsed.get() / self.pass_time.get();
        }
        let mut fade = 1.0f32;
        if self.fade_time_left.get() > 0.0 {
            fade = self.fade_time_left.get() / Self::FADE_TIME;
            if fade <= 0.0 {
                return;
            }
        }

        if !self.hit.get() && traveled != 0.0 {
            match self.required_look().r#type.get() {
                BeamType::Spear => self.draw_spear(world, traveled, fade),
                BeamType::Bolt => self.draw_bolt(world, traveled, fade),
            }
            return;
        }
        self.draw_spear(world, 0.0, fade);
    }
    fn delete(&self) {
        Self::set_alive_count(Self::alive_count() - 1);
        effect_delete(self);
    }
    fn start_effect(&self, archetype: Option<&Rc<EffectArchetype>>) -> bool {
        let started = archetype.expect("A beam effect has no archetype.");
        let beam_effect = started.beam_effect.borrow().clone();
        *self.beam_look.borrow_mut() = beam_effect;
        if self.beam_look.borrow().is_none() {
            return false;
        }

        self.base.kind.set(EffectType::CodeProjectileEffect);
        if let Some(effect_type) = EffectTypes::get(self.base.kind.get()) {
            self.base.priority.set(effect_type.priority.get());
        }
        self.base.stopped.set(false);
        self.add_to_kind_list();
        if Self::with_texture(|texture| texture.borrow().is_none()) {
            let shape = ShapeMapBase::effects().find_shape(Some("code_beam"));
            Self::with_texture(|texture| *texture.borrow_mut() = shape);
            if Self::with_texture(|texture| texture.borrow().is_none()) {
                Log::warning("texture ( code_beam ) for BeamEffect not found");
                effect_stop(self);
                return false;
            }
        }
        true
    }
    fn stop(&self) {
        if self.hit.get() {
            effect_stop(self);
            return;
        }
        self.add_to_kind_list();
        self.detach();
        if self.fade_time_left.get() < 0.0 || self.fade_time_left.get() > Self::FADE_TIME {
            self.fade_time_left.set(Self::FADE_TIME);
        }
    }
}
