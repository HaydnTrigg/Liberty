use liberty_engine::mathematics::Vector;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct DfmPoint {
    pub position: Vector,

    pub normal: Vector,
}
