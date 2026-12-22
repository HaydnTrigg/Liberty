use super::IKMatrix;

#[derive(Clone, Copy, Debug)]
pub(crate) struct IKVector {
    pub elements: [f32; IKMatrix::MAXIMUM_DIMENSION as usize],

    pub length: i32,
}

impl IKVector {
    pub fn new(length: i32) -> IKVector {
        IKVector {
            elements: [0.0; IKMatrix::MAXIMUM_DIMENSION as usize],
            length,
        }
    }

    pub fn get(&self, index: i32) -> f32 {
        self.elements[index as usize]
    }
}
