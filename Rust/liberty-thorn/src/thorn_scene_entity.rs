use std::cell::Cell;
use std::rc::Rc;

use crate::{
    Axis, FogPropertyIndex, PropertySet, SceneEntityProperties, ThornControl, ThornEntity,
    ThornEntityBase,
};

pub struct ThornSceneEntity {
    base: ThornEntityBase,
    pub properties: Cell<SceneEntityProperties>,
    pub(crate) current: Cell<SceneEntityProperties>,
}

impl ThornSceneEntity {
    pub fn new() -> ThornSceneEntity {
        ThornSceneEntity {
            base: ThornEntityBase::new(),
            properties: Cell::new(SceneEntityProperties {
                up_axis: Axis::Undefined,
                front_axis: Axis::Undefined,
                ..SceneEntityProperties::default()
            }),
            current: Cell::new(SceneEntityProperties::default()),
        }
    }

    pub(crate) fn set_fog(&self, fog_mask: PropertySet<FogPropertyIndex>) {
        let Some(control) = self.base.control() else {
            return;
        };
        if fog_mask.contains(FogPropertyIndex::IsOn) {
            control.set_fog_on(self.current.get().fog.fog_on);
        }
        if fog_mask.contains(FogPropertyIndex::Table) || fog_mask.contains(FogPropertyIndex::Mode) {
            control.set_fog_mode(
                self.current.get().fog.fog_table,
                self.current.get().fog.fog_mode,
            );
        }
        if fog_mask.contains(FogPropertyIndex::Start)
            || fog_mask.contains(FogPropertyIndex::End)
            || fog_mask.contains(FogPropertyIndex::Density)
        {
            let fog = self.current.get().fog;
            control.set_fog_range(fog.fog_start, fog.fog_end, fog.fog_density);
        }
        if fog_mask.contains(FogPropertyIndex::Color) {
            control.set_fog_color(self.current.get().fog.fog_color);
        }
    }

    pub(crate) fn set_properties(&self, properties: SceneEntityProperties) {
        self.current.set(properties);
        if let Some(scene) = self.base.scene() {
            scene.up_axis.set(self.current.get().up_axis);
            scene.front_axis.set(self.current.get().front_axis);
        }
    }

    #[cfg(feature = "testing")]
    pub fn current_for_testing(&self) -> SceneEntityProperties {
        self.current.get()
    }
}

impl Default for ThornSceneEntity {
    fn default() -> ThornSceneEntity {
        ThornSceneEntity::new()
    }
}

impl ThornEntity for ThornSceneEntity {
    fn base(&self) -> &ThornEntityBase {
        &self.base
    }

    fn initialize(&self) {
        self.current.set(self.properties.get());
    }

    fn bind(&self, control: Rc<dyn ThornControl>) {
        self.base.bind_control(control);

        if self.properties.get().front_axis == Axis::Undefined {
            let mut properties = self.properties.get();
            properties.front_axis = Axis::NegativeZ;
            self.properties.set(properties);
            let mut current = self.current.get();
            current.front_axis = Axis::NegativeZ;
            self.current.set(current);
        }
        if self.properties.get().up_axis == Axis::Undefined {
            let mut properties = self.properties.get();
            properties.up_axis = Axis::Y;
            self.properties.set(properties);
            let mut current = self.current.get();
            current.up_axis = Axis::Y;
            self.current.set(current);
        }
    }
}
