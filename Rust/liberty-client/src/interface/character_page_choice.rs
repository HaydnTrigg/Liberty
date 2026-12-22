#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum CharacterPageChoice {
    #[default]
    MainMenu = 0,
    Back = 1,
    Load = 2,
    NewCharacter = 3,
}
