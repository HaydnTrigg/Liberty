namespace Liberty.Game.Content.MissionScripts;

public class StartDialogAction : TriggerAction
{
    public IdString Dialog = new();

    public int RepeatDelay;

    public bool Waiting;

    public StartDialogAction(MissionBase? mission) : base(mission)
    {
        RepeatDelay = -1;
        Waiting = false;
    }

    public override void Read(IniFileReader ini)
    {
        Dialog.Id = NicknameId.Create(ini.GetValueString(0));

        if (!ini.IsValueEmpty(1))
        {
            RepeatDelay = ini.GetValueInt(1);
            if (RepeatDelay >= -1 && RepeatDelay != 0 && RepeatDelay <= 10)
            {
                Waiting = true;
            }
            else
            {
                RepeatDelay = -1;
            }
        }
    }

    public override void Execute()
    {
        if (Waiting)
        {
            MissionTimer timer = new();
            timer.TimeLeft = (float)RepeatDelay;
            timer.Action = this;
            Mission.Timers.Add(timer);
            Waiting = false;
            return;
        }

        Content.Dialog.StartById(Dialog.Id, Mission.OwnerClient);
        if (RepeatDelay != -1)
        {
            Waiting = true;
        }
    }
}
