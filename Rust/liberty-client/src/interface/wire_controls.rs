use crate::common::Blend;
use crate::common::Paint;
use crate::common::argb_color;
use crate::common::draw_mesh;
use crate::interface::FrameSides;
use crate::interface::WindowManager;
use crate::interface::WireStaticControl;
use epaint::Mesh;
use epaint::Pos2;
use epaint::Vertex;
use epaint::pos2;
use glam::Vec3;
use std::cell::RefCell;
use std::f32::consts::FRAC_PI_2;
use std::rc::Rc;

thread_local! {
    static WIRE_CONTROLS_LINES: RefCell<Mesh> = RefCell::new(Mesh::default());
    static WIRE_CONTROLS_SCREEN_LINES: RefCell<Mesh> = RefCell::new(Mesh::default());
}

pub struct WireControls;

impl WireControls {
    pub const FRAME_LINE_WIDTH: f32 = 0.003;
    pub fn add_line(from: Vec3, end: Vec3, color: u32, edge_color: u32, width: f32) {
        let camera = WindowManager::camera();
        let place = |point: Vec3| {
            let (mut x, mut y, mut depth) = (0.0, 0.0, 0.0);
            camera
                .point_to_screen(&mut x, &mut y, &mut depth, point)
                .then_some(pos2(x, y))
        };
        WIRE_CONTROLS_LINES.with(|mesh| {
            Self::add(
                &mut mesh.borrow_mut(),
                [from, end],
                [color, edge_color],
                width,
                place,
            )
        });
    }
    pub fn add_screen_line(from: Vec3, end: Vec3, color: u32, edge_color: u32, width: f32) {
        WIRE_CONTROLS_SCREEN_LINES.with(|mesh| {
            Self::add(
                &mut mesh.borrow_mut(),
                [from, end],
                [color, edge_color],
                width,
                |point| Some(pos2(point.x, point.y)),
            )
        });
    }
    fn add(
        mesh: &mut Mesh,
        [from, end]: [Vec3; 2],
        [color, edge_color]: [u32; 2],
        width: f32,
        place: impl Fn(Vec3) -> Option<Pos2>,
    ) {
        let angle = (end.x - from.x).atan2(end.y - from.y);
        let (sine, cosine) = (angle + FRAC_PI_2).sin_cos();
        let side = Vec3::new(sine, cosine, 0.0) * width;
        let (color, edge_color) = (argb_color(color), argb_color(edge_color));
        let corners = [
            (from, color),
            (from + side, edge_color),
            (end, color),
            (end + side, edge_color),
            (from - side, edge_color),
            (end - side, edge_color),
        ];
        let Some(placed) = corners
            .iter()
            .map(|&(point, color)| Some(Vertex::untextured(place(point)?, color)))
            .collect::<Option<Vec<Vertex>>>()
        else {
            return;
        };
        let first = mesh.vertices.len() as u32;
        mesh.vertices.extend(placed);
        for [a, b, c] in [[0, 1, 2], [2, 3, 1], [0, 4, 2], [2, 5, 4]] {
            mesh.add_triangle(first + a, first + b, first + c);
        }
    }
    pub fn line_meshes<R>(f: impl FnOnce(&Mesh, &Mesh) -> R) -> R {
        WIRE_CONTROLS_LINES.with(|lines| {
            WIRE_CONTROLS_SCREEN_LINES.with(|screen| f(&lines.borrow(), &screen.borrow()))
        })
    }
    pub fn flush() {
        for batch in [&WIRE_CONTROLS_LINES, &WIRE_CONTROLS_SCREEN_LINES] {
            let mesh = batch.with(|mesh| std::mem::take(&mut *mesh.borrow_mut()));
            draw_mesh(&mesh, &Paint::flat(Blend::ALPHA));
        }
    }
    pub fn share_sides(buttons: &[Option<Rc<dyn WireStaticControl>>], count: i32) {
        let mut previous: Option<Rc<dyn WireStaticControl>> = None;
        for button_index in 0..count as usize {
            let button = buttons[button_index]
                .clone()
                .expect("The button is missing.");
            let next = if button_index as i32 + 1 != count {
                buttons[button_index + 1].clone()
            } else {
                None
            };
            let wire = button.wire_static_control_base();
            let next_wire = next.as_ref().map(|next| next.wire_static_control_base());
            let previous_wire = previous
                .as_ref()
                .map(|previous| previous.wire_static_control_base());

            let lit = wire.highlight.get() || wire.mouse_over.get();
            let over = lit
                && !next_wire.is_some_and(|next| next.selected.get())
                && !previous_wire.is_some_and(|previous| previous.selected.get());

            let shown_next = next
                .as_ref()
                .filter(|next| {
                    next.window3_d_base().visible.get() && next.window3_d_base().active.get()
                })
                .and(next_wire);
            if let Some(next) = shown_next
                && !wire.selected.get()
                && !over
            {
                if lit {
                    wire.sides.set(FrameSides::new(
                        previous_wire.is_none_or(|previous| !previous.selected.get()),
                        true,
                        !next.selected.get(),
                        true,
                    ));
                } else if previous_wire.is_some_and(|previous| {
                    previous.mouse_over.get() || previous.highlight.get() || previous.selected.get()
                }) {
                    wire.sides.set(FrameSides::left_and_right());
                } else {
                    wire.sides.set(FrameSides {
                        bottom: false,
                        ..FrameSides::all()
                    });
                }
            } else {
                wire.sides.set(FrameSides::all());
            }

            if let Some(previous) = previous_wire {
                let mut previous_sides = previous.sides.get();
                let mut sides = wire.sides.get();
                if !previous_sides.bottom
                    && sides.top
                    && !previous.has_color.get()
                    && wire.has_color.get()
                {
                    previous_sides.bottom = true;
                    sides.top = false;
                    previous.sides.set(previous_sides);
                    wire.sides.set(sides);
                }
            }
            previous = Some(button);
        }
    }
    pub fn pack_color(alpha: u8, red: u8, green: u8, blue: u8) -> u32 {
        (alpha as u32) << 24 | (red as u32) << 16 | (green as u32) << 8 | blue as u32
    }
}
