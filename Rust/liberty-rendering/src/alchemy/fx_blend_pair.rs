use liberty_graphics::BlendFactor;

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct FxBlendPair {
    pub source: BlendFactor,
    pub destination: BlendFactor,
}

impl FxBlendPair {
    pub fn new(source: BlendFactor, destination: BlendFactor) -> FxBlendPair {
        FxBlendPair {
            source,
            destination,
        }
    }
}
