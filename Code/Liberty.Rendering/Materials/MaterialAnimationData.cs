namespace Liberty.Rendering.Materials;

public sealed record MaterialAnimationData(uint Crc, uint Flags, MaterialAnimationDelta[] Deltas, MaterialAnimationKey[] Keys);
