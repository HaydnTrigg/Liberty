use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::ReputationGroupId;

#[derive(Clone, Copy, Default)]
pub struct MissionParameters {
    pub client: ClientId,
    pub base_2: BaseId,
    pub faction: ReputationGroupId,
    pub difficulty: f32,
}
