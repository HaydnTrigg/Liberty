liberty_platform::open_enum! {
    pub struct ControlNotification(i32) {
        StaticClicked = 26,
        StaticDoubleClicked = 27,
        MouseOver = 37,
        Clicked = 38,
        DoubleClicked = 39,
        ReleasedOutside = 41,
        MouseEnter = 44,
        MouseLeave = 45,
        ToggleChanged = 48,
        ScrollChanged = 62,
        TextMouseOver = 70,
        HandlesToolTip = 79,
    }
}
