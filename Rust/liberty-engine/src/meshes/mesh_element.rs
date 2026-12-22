#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub enum MeshElement {
    Points,

    BlendWeights,

    Normals,

    Uv0,

    Uv1,

    Color0,

    Edges,

    EdgeAngles,
}
