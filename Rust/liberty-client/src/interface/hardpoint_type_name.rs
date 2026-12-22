use liberty_game::common::HardpointType;
use liberty_game::common::StringId;

#[derive(Clone, Copy, Default)]
pub struct HardpointTypeName {
    pub r#type: HardpointType,
    pub ids: StringId,
}
