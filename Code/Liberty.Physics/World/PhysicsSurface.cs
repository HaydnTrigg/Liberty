using System;
using Liberty.Physics.SurfaceManagers;

namespace Liberty.Physics.World;

public sealed class PhysicsSurface
{
	internal readonly CompactSurface CompactSurface;

	private PhysicsSurface(CompactSurface compactSurface) => CompactSurface = compactSurface;

	public static PhysicsSurface FromBytes(ReadOnlySpan<byte> bytes) => new(CompactSurfaceReader.Read(bytes));
}
