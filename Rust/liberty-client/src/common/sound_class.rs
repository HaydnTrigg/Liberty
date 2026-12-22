#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SoundClass {
    #[default]
    Effect = 0,
    Interface = 1,
    Voice = 2,
    Music = 3,
    Ambience = 4,
    DuckedVoice = 5,
}
