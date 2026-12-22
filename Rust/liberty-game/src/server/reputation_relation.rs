use crate::common::ReputationGroupId;

#[derive(Clone, Copy, Default)]
pub struct ReputationRelation {
    pub group: ReputationGroupId,
    pub feeling: f32,
}
