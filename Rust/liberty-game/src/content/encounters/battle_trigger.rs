#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BattleTrigger {
    #[default]
    PlayersLeft = 0,
    PlayersBack = 1,
    GiveUp = 2,
    PreBattleAlert = 3,
    PreBattleNear = 4,
    PreBattleSpawn = 5,
    PreBattleEnd = 6,
    MainBattleApproach = 7,
    MainBattleAlert = 8,
    MainBattleClose = 9,
    MainBattleSpawn = 10,
}
