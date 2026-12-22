#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ObjectTextLines {
    #[default]
    Name = 0,
    Details = 1,
    Both = 2,
}
