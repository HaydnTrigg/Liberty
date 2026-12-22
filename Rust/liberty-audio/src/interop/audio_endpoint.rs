use super::output;

pub(crate) struct AudioEndpoint;

impl AudioEndpoint {
    pub fn mix_channels(mask: &mut u32) -> i32 {
        *mask = 0;
        match output::default_format() {
            Some((channels, _)) => channels as i32,
            None => 0,
        }
    }
}
