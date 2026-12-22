use crate::common::EngineLight;
use crate::common::LibraryTexture;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Required;
use crate::common::Shape;
use crate::common::ShapeMap;
use crate::flight::BandCullMode;
use crate::flight::ColorMath;
use crate::flight::CurrentSystem;
use crate::flight::FieldPiece;
use crate::flight::GameLightBase;
use crate::flight::GroupCell;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::UniverseZone;
use liberty_platform::FloatConversion;
use liberty_platform::LightType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PieceGroup {
    pub this: Weak<Self>,
    pub shape: RefCell<Option<Rc<Shape>>>,
    pub zone: RefCell<Option<Rc<dyn UniverseZone>>>,
    pub ambient_intensity: Cell<f32>,
    pub diffuse: Cell<Vector>,
    pub ambient: Cell<Vector>,
    pub color_shift: Cell<Vector>,
    pub color: Cell<Vector>,
    pub cells: RefCell<Vec<Rc<GroupCell>>>,
    pub texture_aspect: Cell<f32>,
    pub cell_count: Cell<i32>,
    pub height: Cell<f32>,
    pub vertex_increase: Cell<i32>,
    pub cull_mode: Cell<BandCullMode>,
    pub near_fraction: Cell<f32>,
    pub piece_count: Cell<i32>,
    pub first_piece: Cell<i32>,
    pub pieces: RefCell<Vec<Rc<FieldPiece>>>,
    pub fade_near_out: Cell<f32>,
    pub fade_near_in: Cell<f32>,
    pub fade_far_in: Cell<f32>,
    pub fade_far_out: Cell<f32>,
    pub offset_percent: Cell<bool>,
    pub offset: Cell<f32>,
    pub lit: Cell<bool>,
    pub unlit_frames: Cell<i32>,
}

impl PieceGroup {
    pub const MAX_SUNS: i32 = 4;
    pub const LIGHT_WRAP: f32 = 0.75;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            shape: RefCell::new(None),
            zone: RefCell::new(None),
            ambient_intensity: Cell::new(0.0),
            diffuse: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            ambient: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            color_shift: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            color: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            cells: RefCell::new(Vec::new()),
            texture_aspect: Cell::new(1.0),
            cell_count: Cell::new(0),
            height: Cell::new(1000.0),
            vertex_increase: Cell::new(1),
            cull_mode: Cell::new(BandCullMode::None),
            near_fraction: Cell::new(1.0),
            piece_count: Cell::new(0),
            first_piece: Cell::new(0),
            pieces: RefCell::new(Vec::new()),
            fade_near_out: Cell::new(1500.0),
            fade_near_in: Cell::new(2500.0),
            fade_far_in: Cell::new(100000.0),
            fade_far_out: Cell::new(130000.0),
            offset_percent: Cell::new(false),
            offset: Cell::new(0.0),
            lit: Cell::new(false),
            unlit_frames: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn zone(&self) -> Rc<dyn UniverseZone> {
        self.zone.borrow().clone().expect("The band has no zone.")
    }
    pub fn set_zone(&self, value: Option<Rc<dyn UniverseZone>>) {
        *self.zone.borrow_mut() = value;
    }
    pub fn delete(&self) {
        self.cells.borrow_mut().clear();
        self.cell_count.set(0);
        self.pieces.borrow_mut().clear();
        self.piece_count.set(0);
    }
    pub fn load(&self, ini: &mut IniReader, shapes: &Rc<dyn ShapeMap>) {
        self.lit.set(false);
        self.unlit_frames.set(0);
        self.ambient_intensity.set(1.0);
        self.piece_count.set(1);
        while ini.read_value() {
            if ini.is_value("shape") {
                *self.shape.borrow_mut() = shapes.find_shape(Some(&ini.value()));
            } else if ini.is_value("texture_aspect") {
                self.texture_aspect.set((ini.get_number(0) * 1.15) as f32);
            } else if ini.is_value("height") {
                self.height.set(ini.get_number(0) as f32);
            } else if ini.is_value("offset_dist") {
                self.offset_percent.set(false);
                self.offset.set(ini.get_number(0) as f32);
            } else if ini.is_value("offset_percent") {
                self.offset_percent.set(true);
                self.offset.set(ini.get_number(0) as f32);
            } else if ini.is_value("color_shift") {
                self.color_shift.set(ini.get_vector());
            } else if ini.is_value("fade") {
                self.fade_near_out.set(ini.get_number(0) as f32);
                self.fade_near_in.set(ini.get_number(1) as f32);
                self.fade_far_in.set(ini.get_number(2) as f32);
                self.fade_far_out.set(ini.get_number(3) as f32);
            } else if ini.is_value("vert_increase") {
                let value = FloatConversion::double_to_int(ini.get_number(0));
                self.vertex_increase.set(if value < 1 { 1 } else { value });
            } else if ini.is_value("render_parts") {
                let value = FloatConversion::double_to_int(ini.get_number(0));
                self.piece_count.set(if value < 1 { 1 } else { value });
            } else if ini.is_value("cull_mode") {
                self.cull_mode
                    .set(BandCullMode(FloatConversion::double_to_int(
                        ini.get_number(0),
                    )));
            } else if ini.is_value("ambient_intensity") {
                self.ambient_intensity.set(ini.get_number(0) as f32);
            }
        }
    }
    pub fn build(&self) {
        self.lit.set(false);
        self.unlit_frames.set(0);

        let zone = self.zone();
        let mut size = zone.get_size();
        if size.z < 0.1 {
            size.z = size.x;
        }
        let height = self.height.get();
        let cell_count = FloatConversion::float_to_int(
            (size.x + size.z) * MathConstants::PI / (self.texture_aspect.get() * height) + 0.5,
        ) * self.vertex_increase.get();
        self.cell_count.set(cell_count);
        let cells: Vec<Rc<GroupCell>> = (0..cell_count).map(|_| GroupCell::new()).collect();
        self.fade_near_out.set(self.fade_near_out.get() * height);
        self.fade_near_in.set(self.fade_near_in.get() * height);
        self.fade_far_in.set(self.fade_far_in.get() * height);
        self.fade_far_out.set(self.fade_far_out.get() * height);
        let height = height * 0.5;
        self.height.set(height);

        let mut radius = zone.get_size();
        let orientation = zone.get_orientation();
        let position = zone.get_position();
        if radius.z < 0.1 {
            radius.z = radius.x;
        }
        let offset = self.offset.get();
        if self.offset_percent.get() {
            radius *= offset;
        } else {
            radius -= Vector::new(offset, offset, offset);
        }

        for (cell_index, cell) in cells.iter().enumerate() {
            let angle = cell_index as f32 / cell_count as f32 * (2.0 * MathConstants::PI);
            let local = Vector::new(angle.cos() * radius.x, 0.0, angle.sin() * radius.z);
            cell.position.set(orientation * local + position);
            cell.half_height.set(height);
        }

        let upward = Vector::new(0.0, 1.0, 0.0);
        for cell_index in 0..cells.len() {
            let previous = if cell_index == 0 {
                cells.len() - 1
            } else {
                cell_index - 1
            };
            let next = if cell_index + 1 >= cells.len() {
                cell_index + 1 - cells.len()
            } else {
                cell_index + 1
            };
            let mut next_normal = Vector::cross(
                upward,
                cells[next].position.get() - cells[cell_index].position.get(),
            );
            next_normal.normalize();
            let mut previous_normal = Vector::cross(
                upward,
                cells[cell_index].position.get() - cells[previous].position.get(),
            );
            previous_normal.normalize();
            let mut normal = next_normal + previous_normal;
            normal.normalize();
            cells[cell_index].normal.set(normal);
        }

        if self.piece_count.get() as f32 > cell_count as f32 * 0.5 {
            self.piece_count
                .set(FloatConversion::float_to_int(cell_count as f32 * 0.5));
        }
        let piece_count = self.piece_count.get();
        let pieces: Vec<Rc<FieldPiece>> = (0..piece_count).map(|_| FieldPiece::new()).collect();
        let step = cell_count as f32 / piece_count as f32;
        let mut cursor = 0.0f32;
        let mut end = 0;
        for piece in &pieces {
            cursor += step;
            piece.start.set(end);
            end = FloatConversion::float_to_int(cursor + 0.0001);
            piece.end.set(end);
        }

        for piece in &pieces {
            let start = piece.start.get();
            let last = piece.end.get();
            let span = last - start;
            let mut middle = start - FloatConversion::float_to_int(span as f32 * -0.5);
            if middle >= cell_count {
                middle -= cell_count;
            }
            let middle_position = cells[middle as usize].position.get();
            if span % 2 != 0 {
                piece.position.set(middle_position);
            } else {
                middle += 1;
                if middle >= cell_count {
                    middle -= cell_count;
                }
                piece
                    .position
                    .set((middle_position + cells[middle as usize].position.get()) * 0.5);
            }
            let start_cell = if start < cell_count {
                start
            } else {
                start - cell_count
            };
            let end_cell = if last < cell_count {
                last
            } else {
                last - cell_count
            };
            let start_radius =
                (piece.position.get() - cells[start_cell as usize].position.get()).magnitude();
            let end_radius =
                (piece.position.get() - cells[end_cell as usize].position.get()).magnitude();
            piece.radius.set(if end_radius < start_radius {
                start_radius
            } else {
                end_radius
            });
        }
        *self.cells.borrow_mut() = cells;
        *self.pieces.borrow_mut() = pieces;
    }
    pub fn light_zone(&self) {
        let position = self.zone().get_position();
        let mut lights: Vec<Option<Rc<dyn EngineLight>>> =
            vec![None; GameLightBase::MAX_NEARBY_LIGHTS as usize];
        let found = GameLightBase::find_near(
            &mut lights,
            GameLightBase::MAX_NEARBY_LIGHTS,
            position,
            100.0,
            false,
        );
        if found == 0 {
            return;
        }

        let rgb = CurrentSystem::get_ambient();
        let mut light = Vector::new(f32::from(rgb.r), f32::from(rgb.g), f32::from(rgb.b));
        light /= 255.0;
        light += self.color.get();
        light = ColorMath::modulate(light, self.ambient.get());

        let mut suns: Vec<Rc<PieceGroupLightZoneSun>> = Vec::new();
        for found_light in lights.iter().take(found as usize) {
            if suns.len() as i32 >= Self::MAX_SUNS {
                break;
            }
            let found_light = Required::require(found_light.as_ref());
            if found_light.engine_light_base().r#type.get() == LightType::Directional {
                let mut direction = Vector::default();
                let mut color = Vector::default();
                found_light.illuminate(position, &mut direction, &mut light, &mut color);
                direction.normalize();
                let sun = PieceGroupLightZoneSun::new();
                sun.direction.set(direction);
                sun.color.set(color);
                suns.push(sun);
            }
        }
        light *= self.ambient_intensity.get();

        let diffuse = self.diffuse.get();
        for cell in self.cells.borrow().iter() {
            let mut front = light;
            let mut back = light;
            for sun in &suns {
                let mut dot = Vector::dot(sun.direction.get(), cell.normal.get());
                if dot > -Self::LIGHT_WRAP {
                    back += ColorMath::modulate(sun.color.get(), diffuse)
                        * ((Self::LIGHT_WRAP + dot) / (Self::LIGHT_WRAP + 1.0));
                }
                dot = -dot;
                if dot > -Self::LIGHT_WRAP {
                    front += ColorMath::modulate(sun.color.get(), diffuse)
                        * ((dot + Self::LIGHT_WRAP) / (Self::LIGHT_WRAP + 1.0));
                }
            }
            ColorMath::saturate(&mut front);
            ColorMath::saturate(&mut back);
            cell.front_color.set(front);
            cell.back_color.set(back);
        }
        self.lit.set(true);
    }
    pub fn update(&self, camera_position: Vector) {
        if !self.lit.get() {
            self.unlit_frames.set(self.unlit_frames.get() + 1);
            if self.unlit_frames.get() > 1 {
                self.light_zone();
            }
        }
        if f64::from(self.near_fraction.get()) < 0.001 {
            return;
        }
        let near_out = self.fade_near_out.get() * self.fade_near_out.get();
        let near_in = self.fade_near_in.get() * self.fade_near_in.get();
        let far_in = self.fade_far_in.get() * self.fade_far_in.get();
        let far_out = self.fade_far_out.get() * self.fade_far_out.get();
        for cell in self.cells.borrow().iter() {
            cell.update_fade(camera_position, near_out, near_in, far_in, far_out);
        }
    }
    pub fn draw_piece(&self, piece: i32) {
        if !self.lit.get() {
            self.light_zone();
        }
        let mut piece_index = piece - self.first_piece.get();
        if piece_index >= self.piece_count.get() || piece_index < 0 {
            piece_index = 0;
        }
        let near_fraction = self.near_fraction.get();
        if near_fraction < 0.01 {
            return;
        }

        let cell_count = self.cell_count.get();
        let vertex_increase = self.vertex_increase.get();
        let cull_mode = self.cull_mode.get();
        let step = 1.0 / vertex_increase as f32;
        let shape = self.shape.borrow().clone();
        if let Some(shape) = shape {
            OpenGl::bind_texture(shape.get_pipeline_handle(0));
        }
        let cells = self.cells.borrow().clone();
        let piece = self.pieces.borrow()[piece_index as usize].clone();
        let shown_color = |cell: &GroupCell, fade: &mut f32| {
            if cell.facing.get() {
                if cull_mode == BandCullMode::Front {
                    *fade = 0.0;
                }
                cell.front_color.get()
            } else {
                if cull_mode == BandCullMode::Behind {
                    *fade = 0.0;
                }
                cell.back_color.get()
            }
        };
        let mut row = 0;
        let mut next = 1;
        OpenGl::begin(PrimitiveMode::Triangles);
        for side in 0..2 {
            if BandCullMode(side + 1) == cull_mode {
                continue;
            }
            for cell_index in piece.start.get()..piece.end.get() {
                if next > vertex_increase {
                    row -= vertex_increase;
                    next -= vertex_increase;
                }
                let texture_start = row as f32 * step;
                let texture_end = next as f32 * step;
                row += 1;
                next += 1;

                let next_index = if cell_index + 1 >= cell_count {
                    cell_index + 1 - cell_count
                } else {
                    cell_index + 1
                };
                let cell_a = &cells[cell_index as usize];
                let cell_b = &cells[next_index as usize];
                let both_facing = cell_a.facing.get() && cell_b.facing.get();
                if both_facing == (side == 0) {
                    continue;
                }

                let mut fade_a = cell_a.fade.get();
                let mut fade_b = cell_b.fade.get();
                let color_a = shown_color(cell_a, &mut fade_a);
                let color_b = shown_color(cell_b, &mut fade_b);
                if fade_a < 0.01 && fade_b < 0.01 {
                    continue;
                }
                fade_a = if near_fraction < fade_a {
                    near_fraction
                } else {
                    fade_a
                };
                fade_b = if near_fraction < fade_b {
                    near_fraction
                } else {
                    fade_b
                };

                let half_height = cell_a.half_height.get();
                let position_a = cell_a.position.get();
                let position_b = cell_b.position.get();
                let bottom_a = Vector::new(position_a.x, position_a.y - half_height, position_a.z);
                let top_a = Vector::new(position_a.x, position_a.y + half_height, position_a.z);
                let bottom_b = Vector::new(position_b.x, position_b.y - half_height, position_b.z);
                let top_b = Vector::new(position_b.x, position_b.y + half_height, position_b.z);
                OpenGl::color4f(color_a.x, color_a.y, color_a.z, fade_a);
                OpenGl::tex_coord2f(texture_start, 1.0);
                OpenGl::vertex3fv(top_a);
                OpenGl::tex_coord2f(texture_start, 0.0);
                OpenGl::vertex3fv(bottom_a);
                OpenGl::color4f(color_b.x, color_b.y, color_b.z, fade_b);
                OpenGl::tex_coord2f(texture_end, 0.0);
                OpenGl::vertex3fv(bottom_b);
                OpenGl::tex_coord2f(texture_end, 0.0);
                OpenGl::vertex3fv(bottom_b);
                OpenGl::tex_coord2f(texture_end, 1.0);
                OpenGl::vertex3fv(top_b);
                OpenGl::color4f(color_a.x, color_a.y, color_a.z, fade_a);
                OpenGl::tex_coord2f(texture_start, 1.0);
                OpenGl::vertex3fv(top_a);
            }
        }
        OpenGl::end();
    }
    fn piece_of(&self, piece: i32) -> Rc<FieldPiece> {
        let index = (piece - self.first_piece.get()).max(0);
        self.pieces.borrow()[index as usize].clone()
    }
    pub fn get_piece_position(&self, piece: i32) -> Vector {
        self.piece_of(piece).position.get()
    }
    pub fn get_piece_radius(&self, piece: i32) -> f32 {
        self.piece_of(piece).radius.get()
    }
    pub fn set_lighting(&self, diffuse: Vector, ambient: Vector) {
        let mut diffuse = ColorMath::modulate(self.color_shift.get(), diffuse);
        let mut ambient = ColorMath::modulate(self.color_shift.get(), ambient);
        ColorMath::saturate(&mut diffuse);
        ColorMath::saturate(&mut ambient);
        self.diffuse.set(diffuse);
        self.ambient.set(ambient);
    }
    pub fn set_color(&self, color: Vector) {
        self.color.set(color);
    }
}

#[derive(Default)]
pub struct PieceGroupLightZoneSun {
    pub this: Weak<Self>,
    pub direction: Cell<Vector>,
    pub color: Cell<Vector>,
}

impl PieceGroupLightZoneSun {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            direction: Cell::new(Default::default()),
            color: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
