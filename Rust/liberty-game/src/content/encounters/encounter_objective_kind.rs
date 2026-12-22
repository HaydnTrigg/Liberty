#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EncounterObjectiveKind {
    #[default]
    None = 0,
    GuideToPreBattle = 1,
    GuideToMainBattle = 2,
    GuideToMainFromPre = 3,
    KillBigSolar = 4,
    KillOtherSolars = 5,
    KillShips = 6,
    KillBigShips = 7,
    DontKillShips = 8,
    ReturnToBattle = 9,
    DestroyLoot = 10,
    TractorLoot = 11,
    ReturnLoot = 12,
    JettisonLoot = 13,
    PreBattleKillShips = 14,
    PreBattleKillBigShips = 15,
    PreBattleDontKillShips = 16,
    MainBattleKillShips = 17,
    MainBattleKillBigShips = 18,
    MainBattleDontKillShips = 19,
}
