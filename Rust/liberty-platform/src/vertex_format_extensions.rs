use crate::VertexFormat;

const TEXTURE_COUNT_SHIFT: i32 = 8;

impl VertexFormat {
    pub fn blend_values(self) -> i32 {
        match self & VertexFormat::PositionKindMask {
            VertexFormat::XyzB1 => 1,
            VertexFormat::XyzB2 => 2,
            VertexFormat::XyzB3 => 3,
            VertexFormat::XyzB4 => 4,
            VertexFormat::XyzB5 => 5,
            _ => 0,
        }
    }

    pub fn position_size(self) -> i32 {
        match self & VertexFormat::PositionKindMask {
            VertexFormat::None => 0,
            VertexFormat::Xyz => 12,
            VertexFormat::XyzRhw => 16,
            _ => 12 + self.blend_values() * 4,
        }
    }

    pub fn texture_sets(self) -> i32 {
        ((self & VertexFormat::TextureCountMask).0 >> TEXTURE_COUNT_SHIFT) as i32
    }

    pub fn texture_set_size(self, set: i32) -> i32 {
        match (self.0 >> (set * 2 + 16)) & 3 {
            0 => 2,
            1 => 3,
            2 => 4,
            _ => 1,
        }
    }

    pub fn size(self) -> i32 {
        let mut size = self.position_size();
        if (self & VertexFormat::Normal) != VertexFormat::None {
            size += 12;
        }
        if (self & VertexFormat::PointSize) != VertexFormat::None {
            size += 4;
        }
        if (self & VertexFormat::Diffuse) != VertexFormat::None {
            size += 4;
        }
        if (self & VertexFormat::Specular) != VertexFormat::None {
            size += 4;
        }
        for set in 0..self.texture_sets() {
            size += self.texture_set_size(set) * 4;
        }
        size
    }
}
