use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use liberty_game::common::RandomPoints;
use liberty_graphics::BlendFactor;
use liberty_graphics::PipelineTexture;
use liberty_graphics::textures::TextureObject;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BeamSegment {
    pub this: Weak<Self>,
    pub bulb: Cell<bool>,
    pub texture: RefCell<TextureObject>,
    pub start: Cell<Vector>,
    pub end: Cell<Vector>,
    pub center: Cell<Vector>,
    pub eye: Cell<Vector>,
    pub color: Cell<Vector>,
    pub piece_length: Cell<f32>,
    pub wander: Cell<f32>,
    pub thickness: Cell<f32>,
}

impl BeamSegment {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            bulb: Cell::new(false),
            texture: RefCell::new(TextureObject::none()),
            start: Default::default(),
            end: Default::default(),
            center: Default::default(),
            eye: Default::default(),
            color: Default::default(),
            piece_length: Cell::new(0.0),
            wander: Cell::new(0.0),
            thickness: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn draw(beam: &Rc<BeamSegment>) {
        if beam.bulb.get() {
            Self::draw_bulb(beam);
            return;
        }

        let (start, end, color) = (beam.start.get(), beam.end.get(), beam.color.get());
        let direction = end - start;
        let length = direction.magnitude();
        let count = FloatConversion::double_to_int(
            f64::from(length / beam.piece_length.get()).floor() + 1.0,
        );
        let step = length / count as f32;
        let mut delta = direction;
        delta.resize(step);
        OpenGl::color3f(color.x, color.y, color.z);
        let width = beam.wander.get() * beam.piece_length.get();

        let texture = beam.texture.borrow().clone();
        if texture != TextureObject::none() {
            let texture = Self::begin_textured_pieces(&texture);
            let mut previous = start;
            for piece in 1..=count {
                let next = if piece == count {
                    end
                } else {
                    start + delta * piece as f32 + RandomPoints::vector_of_length(width)
                };
                Self::draw_piece(
                    &texture,
                    previous,
                    next,
                    beam.eye.get(),
                    0.5,
                    1.25,
                    1.25 * beam.thickness.get(),
                );
                previous = next;
            }
        } else {
            OpenGl::disable(GlCapability::Texture2D);
            OpenGl::disable(GlCapability::Blend);
            OpenGl::begin(PrimitiveMode::LineStrip);
            OpenGl::vertex3fv(start);
            for piece in 1..count {
                OpenGl::vertex3fv(
                    start + delta * piece as f32 + RandomPoints::vector_of_length(width),
                );
            }
            OpenGl::vertex3fv(end);
            OpenGl::end();
        }
    }
    pub fn draw_bulb(beam: &Rc<BeamSegment>) {
        let (start, center, color) = (beam.start.get(), beam.center.get(), beam.color.get());
        let start_offset = start - center;
        let mut end_offset = beam.end.get() - center;

        let radius = start_offset.magnitude();
        if f64::from(radius) < 0.001 || f64::from(end_offset.magnitude()) < 0.001 {
            return;
        }

        let piece_length = beam.piece_length.get();
        let width = beam.wander.get() * piece_length;
        end_offset.resize(radius);

        let radius_squared = radius * radius;
        let angle =
            Self::clamp_cosine(Vector::dot(start_offset, end_offset) / radius_squared).acos();
        let piece_angle =
            Self::clamp_cosine(1.0 - piece_length * piece_length / (2.0 * radius_squared)).acos();
        let count = FloatConversion::double_to_int(f64::from(angle / piece_angle).floor() + 1.0);
        let step = angle / count as f32;

        let axis = Vector::cross(start_offset, end_offset);

        let point = |piece: i32| {
            center
                + Matrix3::from_quaternion(Quaternion::from_axis_angle(axis, piece as f32 * step))
                    * start_offset
                + RandomPoints::vector_of_length(width)
        };

        let texture = beam.texture.borrow().clone();
        if texture != TextureObject::none() {
            let texture = Self::begin_textured_pieces(&texture);
            let mut previous = start;
            for piece in 1..=count {
                let next = if piece == count {
                    center + end_offset
                } else {
                    point(piece)
                };
                Self::draw_piece(&texture, previous, next, beam.eye.get(), 1.0, 1.2, 1.2);
                previous = next;
            }
        } else {
            OpenGl::disable(GlCapability::Texture2D);
            OpenGl::disable(GlCapability::Blend);
            OpenGl::color3f(color.x, color.y, color.z);
            OpenGl::begin(PrimitiveMode::LineStrip);
            OpenGl::vertex3fv(start);
            for piece in 1..count {
                OpenGl::vertex3fv(point(piece));
            }
            OpenGl::vertex3fv(center + end_offset);
            OpenGl::end();
        }
    }
    pub fn clamp_cosine(cosine: f32) -> f32 {
        if cosine < -1.0 {
            return -1.0;
        }
        if cosine > 1.0 {
            return 1.0;
        }
        cosine
    }
    pub fn begin_textured_pieces(texture: &TextureObject) -> PipelineTexture {
        let frame = texture.frame(0);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::One, BlendFactor::One);
        frame.texture()
    }
    pub fn draw_piece(
        texture: &PipelineTexture,
        previous: Vector,
        next: Vector,
        eye: Vector,
        side_scale: f32,
        along_scale: f32,
        across_scale: f32,
    ) {
        let mut side = Vector::cross(next - previous, eye - previous);
        let middle = previous + (next - previous) * 0.5;
        side.resize((middle - previous).magnitude() * side_scale);
        let along = (previous - middle) * along_scale;
        let across = side * across_scale;

        OpenGl::bind_texture(texture.clone());
        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::tex_coord2f(0.0, 0.0);
        OpenGl::vertex3fv(middle + along);
        OpenGl::tex_coord2f(1.0, 0.0);
        OpenGl::vertex3fv(middle + across);
        OpenGl::tex_coord2f(1.0, 1.0);
        OpenGl::vertex3fv(middle - along);
        OpenGl::tex_coord2f(0.0, 1.0);
        OpenGl::vertex3fv(middle - across);
        OpenGl::end();
    }
}
