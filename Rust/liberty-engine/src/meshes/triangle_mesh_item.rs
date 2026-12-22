use std::rc::Rc;

#[derive(Clone, Debug, Default, PartialEq)]
pub struct TriangleMeshItem {
    pub data: Option<Rc<[u8]>>,
    pub size: i32,
    pub count: i32,
    pub indices: Option<Rc<[u32]>>,
}

impl TriangleMeshItem {
    pub fn new(
        data: Option<Rc<[u8]>>,
        size: i32,
        count: i32,
        indices: Option<Rc<[u32]>>,
    ) -> TriangleMeshItem {
        TriangleMeshItem {
            data,
            size,
            count,
            indices,
        }
    }
}
