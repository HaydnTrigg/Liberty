namespace Liberty.Physics.Simulation;

internal struct CoreFrictionInfo
{
	private object? _frictionHashOrCoreInfo;

	public FrictionHash? FrictionInfoHash { readonly get => _frictionHashOrCoreInfo as FrictionHash; set => _frictionHashOrCoreInfo = value; }
	public FrictionInfoForCore? MovableCoreFrictionInfo { readonly get => _frictionHashOrCoreInfo as FrictionInfoForCore; set => _frictionHashOrCoreInfo = value; }
}
