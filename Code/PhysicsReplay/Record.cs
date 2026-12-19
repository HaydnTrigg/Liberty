namespace Liberty.Physics.Replay;

internal enum Record : byte
{
	Call = 1,
	Result = 2,
	Callback = 3,
	Answer = 4,
	Snapshot = 5,
}
