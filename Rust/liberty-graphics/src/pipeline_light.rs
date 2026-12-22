use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use liberty_platform::LightType;

use crate::numerics::{Vector3, Vector4};
use crate::{Light, RenderPipeline};

struct PipelineLightData {
    pipeline: Option<Weak<RefCell<RenderPipeline>>>,
    values: Cell<Light>,
    enabled: Cell<bool>,
    index: Cell<i32>,
}

#[derive(Clone)]
pub struct PipelineLight(Rc<PipelineLightData>);

thread_local! {
    static NONE: PipelineLight = PipelineLight::new(None);
}

impl PipelineLight {
    pub(crate) fn none() -> PipelineLight {
        NONE.with(|none| none.clone())
    }

    pub(crate) fn new(pipeline: Option<Weak<RefCell<RenderPipeline>>>) -> PipelineLight {
        PipelineLight(Rc::new(PipelineLightData {
            pipeline,
            values: Cell::new(Self::unset()),
            enabled: Cell::new(false),
            index: Cell::new(-1),
        }))
    }

    fn unset() -> Light {
        Light {
            r#type: LightType::Directional,
            diffuse: Vector4::new(1.0, 1.0, 1.0, 0.0),
            direction: Vector3::UNIT_Z,
            ..Light::default()
        }
    }

    pub(crate) fn index(&self) -> i32 {
        self.0.index.get()
    }

    pub(crate) fn set_index(&self, index: i32) {
        self.0.index.set(index);
    }

    pub fn is_live(&self) -> bool {
        self.index() >= 0
    }

    pub fn values(&self) -> Light {
        self.0.values.get()
    }

    pub fn set_values(&self, value: Light) {
        let Some(pipeline) = self.0.pipeline.as_ref().and_then(Weak::upgrade) else {
            return;
        };
        let mut pipeline = pipeline.borrow_mut();
        if pipeline.track_light(self) {
            self.0.values.set(
                if value.r#type == LightType::Spot && value.theta >= value.phi {
                    Light {
                        theta: 0.0,
                        falloff: 0.0,
                        ..value
                    }
                } else {
                    value
                },
            );
            pipeline.lights_changed();
        }
    }

    pub fn enabled(&self) -> bool {
        self.0.enabled.get()
    }

    pub fn set_enabled(&self, value: bool) {
        let Some(pipeline) = self.0.pipeline.as_ref().and_then(Weak::upgrade) else {
            return;
        };
        let mut pipeline = pipeline.borrow_mut();
        if pipeline.track_light(self) && self.0.enabled.get() != value {
            self.0.enabled.set(value);
            pipeline.lights_changed();
        }
    }

    pub(crate) fn switch_off(&self) {
        self.0.enabled.set(false);
    }

    pub(crate) fn forget(&self) {
        self.0.index.set(-1);
        self.0.enabled.set(false);
        self.0.values.set(Self::unset());
    }

    pub fn dispose(&self) {
        if let Some(pipeline) = self.0.pipeline.as_ref().and_then(Weak::upgrade) {
            pipeline.borrow_mut().destroy_light(self);
        }
    }
}

impl PartialEq for PipelineLight {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.0, &other.0)
    }
}

impl Eq for PipelineLight {}
