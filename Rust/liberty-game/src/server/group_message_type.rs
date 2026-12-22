liberty_platform::open_enum! {
    pub struct GroupMessageType(i32) {
        Invite = 0,
        Leave = 1,
        Join = 2,
        InviteSent = 3,
        Invited = 4,
        Joined = 5,
        MemberAdded = 6,
        YouLeft = 7,
        MemberLeft = 8,
        InviteSelf = 9,
        InviteFull = 10,
        InviteMember = 11,
        JoinSelf = 12,
        NotInvited = 13,
        JoinMember = 14,
        OnMission = 15,
        JoinFull = 16,
        NotInGroup = 17,
        MemberDied = 18,
    }
}
