use liberty_engine::scene::EngineInstanceRef;

use crate::materials::MaterialServices;

pub(crate) struct RootValue;

impl RootValue {
    pub fn try_get_float(
        services: &MaterialServices,
        instance: Option<&EngineInstanceRef>,
        value: &mut f32,
    ) -> bool {
        *value = 0.0;
        let Some(root) = services
            .instances()
            .and_then(|instances| instances.try_get_root_value(instance))
        else {
            return false;
        };
        *value = f32::from_bits(root.bits as u32);
        true
    }
}
