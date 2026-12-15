using System;
using Liberty.Engine.Mathematics;
using Liberty.Physics.CompactBuilder;
using Liberty.Physics.SurfaceManagers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.World;

public sealed class PhysicsSurface
{
	private const int MaxConvexPoints = 8;

	private CompactSurface? _compactSurface;
	private int _referenceCount;

	internal CompactSurface CompactSurface => _compactSurface ?? throw new InvalidOperationException("The surface was released.");

	private PhysicsSurface(CompactSurface? compactSurface)
	{
		_compactSurface = compactSurface;
		_referenceCount = 1;
	}

	public static PhysicsSurface FromConvexPoints(ReadOnlySpan<Vector> points)
	{
		int pointCount = points.Length;
		if (pointCount > MaxConvexPoints)
		{
			throw PhysicsLog.FatalError();
		}

		VectorList<FloatPoint> physicsPoints = new();
		for (int pointIndex = 0; pointIndex < pointCount; pointIndex++)
		{
			FloatPoint point = default;
			point.Set(points[pointIndex].X, points[pointIndex].Y, points[pointIndex].Z);
			point.HesseValue = 0.0f;
			physicsPoints.Add(point);
		}

		LedgeSoupSurfaceBuilder builder = new();
		builder.InsertLedge(PointSoupSurfaceBuilder.ConvertPointSoupToCompactLedge(physicsPoints));
		return new PhysicsSurface(builder.Compile());
	}

	public static PhysicsSurface FromBytes(ReadOnlySpan<byte> bytes)
	{
		return new PhysicsSurface(CompactSurfaceReader.Read(bytes));
	}

	public void AddReference()
	{
		_referenceCount++;
	}

	public void Release()
	{
		if (--_referenceCount == 0)
		{
			_compactSurface = null;
		}
	}
}
