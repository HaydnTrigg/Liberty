using System.Diagnostics.CodeAnalysis;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using System.Diagnostics;

namespace Liberty.Physics.Collisions;

internal class MatrixCache
{
	public RealObject Object;
	public Core Core;

	public enum MatrixSource : byte
	{
		NotCalculated,
		CalculatedMatrix,
		ObjectCacheMatrix,
	}

	public readonly MatrixSource[] WorldFromObjectSources = new MatrixSource[Solver3D.MaxStepsPerPsi + 1];
	private ObjectCache _objectCache;

	public readonly TransformMatrix[] CalculatedMatrices = new TransformMatrix[Solver3D.MaxStepsPerPsi + 1];

	public ref TransformMatrix GetWorldFromObject(int stepIndex)
	{
		switch (WorldFromObjectSources[stepIndex])
		{
			case MatrixSource.CalculatedMatrix: return ref CalculatedMatrices[stepIndex];
			case MatrixSource.ObjectCacheMatrix: return ref _objectCache.WorldFromObject;
			default: throw new UnreachableException();
		}
	}

	public ref TransformMatrix CalculateMatrixAt(PhysicsTime time, int stepIndex)
	{
		if (WorldFromObjectSources[stepIndex] == MatrixSource.NotCalculated)
		{
			WorldFromObjectSources[stepIndex] = MatrixSource.CalculatedMatrix;
			Object.CalculateAtMatrix(time, ref GetWorldFromObject(stepIndex));
		}
		return ref GetWorldFromObject(stepIndex);
	}

	public ref TransformMatrix GetMatrixAtNow() => ref GetWorldFromObject(0);

	[MemberNotNull(nameof(Object), nameof(Core), nameof(_objectCache))]
	private void Initialize(ObjectCache objectCache)
	{
		Object = objectCache.RealObject;
		Core = Object.PhysicalCore;
		_objectCache = objectCache;
		if (!Object.Flags.ObjectMovementState.IsSimulated())
		{
			for (int stepIndex = Solver3D.MaxStepsPerPsi; stepIndex >= 0; stepIndex--)
			{
				WorldFromObjectSources[stepIndex] = MatrixSource.ObjectCacheMatrix;
			}
		}
		else
		{
			for (int stepIndex = Solver3D.MaxStepsPerPsi; stepIndex > 0; stepIndex--)
			{
				WorldFromObjectSources[stepIndex] = MatrixSource.NotCalculated;
			}
			WorldFromObjectSources[0] = MatrixSource.ObjectCacheMatrix;
		}
	}

	public MatrixCache(ObjectCache objectCache) => Initialize(objectCache);
}
