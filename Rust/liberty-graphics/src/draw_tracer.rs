use std::cell::RefCell;
use std::rc::Rc;

use liberty_platform::{Log, PrimitiveType, VertexFormat};

use crate::fixed_function_state::FixedFunctionState;
use crate::graphics_settings::GraphicsSettings;
use crate::{DrawTrace, RenderPipeline};

pub type DrawTraceRef = Rc<RefCell<DrawTrace>>;

pub(crate) struct DrawTracer {
    trace_frame: u32,
    frame_number: u32,
    trace: Option<DrawTraceRef>,
}

impl DrawTracer {
    pub fn new() -> Self {
        Self {
            trace_frame: GraphicsSettings::trace_frame(),
            frame_number: 0,
            trace: None,
        }
    }

    pub fn trace(&self) -> Option<DrawTraceRef> {
        self.trace.clone()
    }

    pub fn set_trace(&mut self, trace: Option<DrawTraceRef>) {
        self.trace = trace;
    }

    fn logged(&self) -> bool {
        self.trace_frame != 0 && self.frame_number.wrapping_add(1) == self.trace_frame
    }

    pub fn tracing(&self) -> bool {
        self.trace.is_some() || self.logged()
    }

    pub fn frame_ended(&mut self) {
        self.frame_number = self.frame_number.wrapping_add(1);
        if self.trace_frame != 0 && self.frame_number == self.trace_frame {
            Log::notice(&format!(
                "Liberty.Graphics: the draws of frame {} follow",
                self.frame_number
            ));
        }
    }

    pub fn draw(
        &self,
        call: &str,
        r#type: PrimitiveType,
        vertex_format: VertexFormat,
        primitives: u32,
        buffers: &str,
        state: &FixedFunctionState,
    ) {
        let textures: Vec<String> = (0..RenderPipeline::STAGE_COUNT)
            .map(|stage| state.stage_texture(stage).id().to_string())
            .collect();
        let line = format!(
            "{call} type {} fvf 0x{:X} primitives {primitives} {buffers} textures {}",
            r#type.0,
            vertex_format.0,
            textures.join(",")
        );
        if let Some(trace) = self.trace.as_ref() {
            trace.borrow_mut().record(&line);
            #[cfg(feature = "testing")]
            if crate::testing::detailed_trace() {
                trace.borrow_mut().record(&format!(
                    "detail {} {}",
                    state.describe(),
                    state.constants_detail()
                ));
            }
        }
        if self.logged() {
            Log::notice(&format!("draw: {line} {}", state.describe()));
        }
    }

    #[cfg(feature = "testing")]
    pub fn vertices(&self, vertices: &[u8], indices: &[u16]) {
        if let Some(trace) = self
            .trace
            .as_ref()
            .filter(|_| crate::testing::vertex_trace())
        {
            let (vertices, indices) = (
                crate::testing::hash(vertices),
                crate::testing::hash(bytemuck::cast_slice(indices)),
            );
            trace
                .borrow_mut()
                .record(&format!("vertices {vertices:016x} {indices:016x}"));
        }
    }
}
