use liberty_platform::VertexFormat;

pub(crate) struct MaterialVertexFormat;

impl MaterialVertexFormat {
    pub fn size_of_texture_coordinates(format: VertexFormat) -> i32 {
        let mut size = 0;
        let count = format.texture_sets();
        for set in 0..count {
            size += match (format.0 >> (16 + 2 * set)) & 3 {
                0 => 8,
                1 => 12,
                2 => 16,
                _ => 4,
            };
        }
        size
    }

    pub fn size_of(format: VertexFormat) -> i32 {
        let mut size = 0;
        if (format & VertexFormat::XyzB4) == VertexFormat::XyzB4 {
            size = 28;
        } else if (format & VertexFormat::XyzRhw) == VertexFormat::XyzRhw {
            size = 16;
        } else if (format & VertexFormat::Xyz) == VertexFormat::Xyz {
            size = 12;
        }
        if (format & VertexFormat::Normal) != VertexFormat::None {
            size += 12;
        }
        if (format & VertexFormat::Diffuse) != VertexFormat::None {
            size += 4;
        }
        if (format & VertexFormat::Specular) != VertexFormat::None {
            size += 4;
        }
        size + Self::size_of_texture_coordinates(format)
    }

    pub fn color_offset(format: VertexFormat) -> i32 {
        Self::size_of(format & (VertexFormat::PositionMask | VertexFormat::Normal))
    }

    pub fn texture_coordinate_offset(format: VertexFormat) -> i32 {
        Self::size_of(
            format
                & (VertexFormat::PositionMask
                    | VertexFormat::Normal
                    | VertexFormat::Diffuse
                    | VertexFormat::Specular),
        )
    }
}
