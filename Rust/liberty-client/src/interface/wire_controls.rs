use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::interface::FrameSides;
use crate::interface::WindowManager;
use crate::interface::WireStaticControl;
use bytemuck::Pod;
use bytemuck::Zeroable;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_graphics::BlendFactor;
use liberty_graphics::CullMode;
use liberty_graphics::RenderPipelineRef;
use liberty_graphics::ScopedState;
use liberty_platform::PrimitiveType;
use liberty_platform::VertexFormat;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static WIRE_CONTROLS_LINES: Rc<WireControlsLineBatch> = WireControls::initial_lines();
    static WIRE_CONTROLS_SCREEN_LINES: Rc<WireControlsLineBatch> = WireControls::initial_screen_lines();
}

const LINE_BATCH_NOT_INITIALIZED: &str = "The line batch is not initialized.";

const QUAD_INDICES: [i32; 12] = [0, 1, 2, 2, 3, 1, 4, 5, 6, 6, 7, 5];

pub struct WireControls;

impl WireControls {
    pub const FRAME_LINE_WIDTH: f32 = 0.003;
    fn initial_lines() -> Rc<WireControlsLineBatch> {
        WireControlsLineBatch::new()
    }
    pub fn lines() -> Rc<WireControlsLineBatch> {
        WIRE_CONTROLS_LINES.with(Clone::clone)
    }
    fn initial_screen_lines() -> Rc<WireControlsLineBatch> {
        WireControlsLineBatch::new()
    }
    pub fn screen_lines() -> Rc<WireControlsLineBatch> {
        WIRE_CONTROLS_SCREEN_LINES.with(Clone::clone)
    }
    pub fn add_screen_line(from: Vector, end: Vector, color: u32, edge_color: u32, width: f32) {
        Self::screen_lines().add(from, end, color, edge_color, width);
    }
    pub fn startup() {
        Self::lines().initialize();
        Self::screen_lines().initialize();
        Self::screen_lines().ortho.set(true);
    }
    pub fn shutdown() {
        Self::lines().release();
        Self::screen_lines().release();
    }
    pub fn begin() {
        Self::lines().begin();
        Self::screen_lines().begin();
    }
    pub fn flush() {
        Self::lines().flush();
        Self::screen_lines().flush();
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

#[repr(C)]
#[derive(Clone, Copy, Default, Pod, Zeroable)]
pub struct WireControlsLineVertex {
    pub position: Vector,
    pub color: u32,
}

#[derive(Default)]
pub struct WireControlsLineBatch {
    pub this: Weak<Self>,
    pipeline: RefCell<Option<RenderPipelineRef>>,
    pub vertices: RefCell<Vec<WireControlsLineVertex>>,
    pub indices: RefCell<Vec<u16>>,
    pub next_vertex: Cell<i32>,
    pub index: Cell<i32>,
    pub vertex_count: Cell<i32>,
    pub index_count: Cell<i32>,
    pub flushed: Cell<bool>,
    pub ortho: Cell<bool>,
}

impl WireControlsLineBatch {
    pub const MAX_VERTICES: i32 = 3072;
    pub const MAX_INDICES: i32 = 6144;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            pipeline: RefCell::new(Default::default()),
            vertices: RefCell::new(Default::default()),
            indices: RefCell::new(Default::default()),
            next_vertex: Cell::new(Default::default()),
            index: Cell::new(Default::default()),
            vertex_count: Cell::new(Default::default()),
            index_count: Cell::new(Default::default()),
            flushed: Cell::new(true),
            ortho: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn begin(&self) {
        if self.flushed.get() {
            self.flushed.set(false);
            self.vertex_count.set(0);
            self.index_count.set(0);
            self.next_vertex.set(0);
            self.index.set(0);
        }
    }
    fn pipeline(&self) -> RenderPipelineRef {
        self.pipeline
            .borrow()
            .clone()
            .expect(LINE_BATCH_NOT_INITIALIZED)
    }
    pub fn add(&self, from: Vector, end: Vector, color: u32, edge_color: u32, width: f32) {
        if self.index_count.get() + 12 >= Self::MAX_INDICES
            || self.vertex_count.get() + 8 >= Self::MAX_VERTICES
        {
            WireControls::flush();
            WireControls::begin();
        }

        {
            let mut indices = self.indices.borrow_mut();
            assert!(!indices.is_empty(), "{LINE_BATCH_NOT_INITIALIZED}");
            for vertex_offset in QUAD_INDICES {
                indices[self.index.get() as usize] =
                    (self.vertex_count.get() + vertex_offset) as u16;
                self.index.set(self.index.get() + 1);
            }
        }
        self.index_count.set(self.index_count.get() + 12);
        self.vertex_count.set(self.vertex_count.get() + 8);

        let angle = ((end.x - from.x) as f64).atan2((end.y - from.y) as f64) as f32;
        let across = angle as f64 + std::f64::consts::PI / 2.0;
        let sine = across.sin() as f32;
        let cosine = across.cos() as f32;
        let side = Vector::new(sine * width, cosine * width, 0.0);

        let mut vertices = self.vertices.borrow_mut();
        assert!(!vertices.is_empty(), "{LINE_BATCH_NOT_INITIALIZED}");
        for (position, color) in [
            (from, color),
            (
                Vector::new(from.x + side.x, from.y + side.y, from.z),
                edge_color,
            ),
            (end, color),
            (
                Vector::new(end.x + side.x, end.y + side.y, end.z),
                edge_color,
            ),
            (from, color),
            (
                Vector::new(from.x - side.x, from.y - side.y, from.z),
                edge_color,
            ),
            (end, color),
            (
                Vector::new(end.x - side.x, end.y - side.y, end.z),
                edge_color,
            ),
        ] {
            vertices[self.next_vertex.get() as usize] = WireControlsLineVertex { position, color };
            self.next_vertex.set(self.next_vertex.get() + 1);
        }
    }
    pub fn initialize(&self) {
        *self.vertices.borrow_mut() =
            vec![WireControlsLineVertex::default(); Self::MAX_VERTICES as usize];
        *self.indices.borrow_mut() = vec![0; Self::MAX_INDICES as usize];
        self.vertex_count.set(0);
        self.index_count.set(0);
        self.pipeline
            .borrow_mut()
            .get_or_insert_with(RenderHost::pipeline);
    }
    pub fn release(&self) {
        self.vertices.borrow_mut().clear();
        self.indices.borrow_mut().clear();
        *self.pipeline.borrow_mut() = None;
    }
    pub fn flush(&self) {
        self.flushed.set(true);
        if self.vertex_count.get() == 0 {
            return;
        }

        let camera: Rc<dyn IRenderCamera> = WindowManager::camera();
        let pipeline = RenderHost::pipeline();
        if !self.ortho.get() {
            OpenGl::set_camera(Some(&camera));
            OpenGl::disable(GlCapability::Lighting);
            OpenGl::disable(GlCapability::DepthTest);
            OpenGl::disable(GlCapability::CullFace);
            OpenGl::disable(GlCapability::Texture2D);
            OpenGl::enable(GlCapability::Blend);
            OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        } else {
            OpenGl::disable(GlCapability::Lighting);
            OpenGl::disable(GlCapability::Texture2D);
            OpenGl::disable(GlCapability::CullFace);
            OpenGl::disable(GlCapability::DepthTest);
            OpenGl::disable(GlCapability::Fog);
            pipeline.borrow_mut().states().cull_mode = CullMode::None;
            OpenGl::ortho_screen();
            pipeline.borrow_mut().states().ambient = 0xFFFFFFFF;
            OpenGl::enable(GlCapability::Blend);
            OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        }

        MaterialStates::vertex_color(pipeline.borrow_mut().states());
        {
            let _lighting = ScopedState::new(&pipeline, |states| &mut states.lighting, false);
            MaterialStates::disable(pipeline.borrow_mut().stage(0));
            MaterialStates::disable(pipeline.borrow_mut().stage(1));

            self.pipeline().borrow_mut().draw_indexed(
                PrimitiveType::TriangleList,
                VertexFormat::Xyz | VertexFormat::Diffuse,
                &self.vertices.borrow(),
                self.vertex_count.get() as u32,
                &self.indices.borrow(),
                self.index_count.get() as u32,
            );

            pipeline.borrow_mut().states().color_vertex = false;
        }
        if self.ortho.get() {
            OpenGl::set_camera(Some(&camera));
        }
    }
}
