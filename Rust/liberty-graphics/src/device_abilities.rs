use liberty_files::profile::ProfileSection;

#[derive(Clone, Debug, Default)]
pub struct DeviceAbilities {
    geometry: bool,
    square_textures_only: bool,
    texture_max_width: u32,
    texture_max_height: u32,
    cube_maps: bool,
    depth_bias: bool,
    fog_w: bool,
    bad_mode_width: u32,
}

impl DeviceAbilities {
    pub fn geometry(&self) -> bool {
        self.geometry
    }

    pub fn square_textures_only(&self) -> bool {
        self.square_textures_only
    }

    pub fn texture_max_width(&self) -> u32 {
        self.texture_max_width
    }

    pub fn texture_max_height(&self) -> u32 {
        self.texture_max_height
    }

    pub fn cube_maps(&self) -> bool {
        self.cube_maps
    }

    pub fn depth_bias(&self) -> bool {
        self.depth_bias
    }

    pub fn fog_w(&self) -> bool {
        self.fog_w
    }

    pub fn bad_mode_width(&self) -> u32 {
        self.bad_mode_width
    }

    pub(crate) fn read(profile: &ProfileSection, max_texture_size: u32) -> DeviceAbilities {
        DeviceAbilities {
            geometry: profile.get_bool("DEVICE_GEOMETRY", true),
            square_textures_only: profile.get_bool("TEXTURE_SQUARE_ONLY", false),
            texture_max_width: profile.get_unsigned("TEXTURE_MAX_WIDTH", max_texture_size),
            texture_max_height: profile.get_unsigned("TEXTURE_MAX_HEIGHT", max_texture_size),
            cube_maps: profile.get_bool("TEXTURE_CUBEMAPS", true),
            depth_bias: profile.get_bool("DEPTH_BIAS", true),
            fog_w: profile.get_bool("FOG_W", true),
            bad_mode_width: profile.get_unsigned("DEVICE_BAD_MODE", 0),
        }
    }
}
