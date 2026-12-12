using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.SurfaceManagers;
using Liberty.Physics.Utility;
using Liberty.Platform;

namespace Liberty.Physics.CompactBuilder;

internal class LedgeSoupSurfaceBuilder
{
	private CompactSurface _compactSurface;
	private int _terminalSphereCount;
	private LedgeSphereCluster[] _sphereClusters;
	private VectorList<CompactLedge> _ledges = new VectorList<CompactLedge>();

	private FloatPoint _extentsMin;
	private FloatPoint _extentsMax;

	protected VectorList<LedgeSphere> AllSpheres = new VectorList<LedgeSphere>();

	public LedgeSoupSurfaceBuilder()
	{
		_compactSurface = null;

		_extentsMin.Set(1000000.0f, 1000000.0f, 1000000.0f);
		_extentsMax.Set(-1000000.0f, -1000000.0f, -1000000.0f);

		return;
	}

	public void InsertLedge(CompactLedge ledge)
	{
		if (ledge == null)
		{
			return;
		}
		_ledges.Add(ledge);
	}

	public CompactSurface Compile()
	{
		if (_ledges.Count() == 0) return null;

		this.LedgesToBoxesAndSpheres();

		this.ClusterSpheresTopDownMedianCut();

		_compactSurface = new CompactSurface();
		_ledges.Clear();
		this.CreateCompactLedgeTree();
		this.InsertRadiusInCompactSurface();

		this.Cleanup();

		CompactSurface compactSurface = _compactSurface;
		_compactSurface = null;

		return compactSurface;
	}

	protected void Cleanup()
	{
		this.AllSpheres.Clear();
		_sphereClusters = null;
		return;
	}

	protected void LedgesToBoxesAndSpheres()
	{
		float boxStepSize = CompactLedge.BoundingBoxStepSize;

		LedgeSphere sphere;

		int ledgeCount = _ledges.Count();
		_terminalSphereCount = ledgeCount;

		this._sphereClusters = new LedgeSphereCluster[_terminalSphereCount + 1];

		_sphereClusters[0].NextIndex = 1;
		int clusterIndex = 1;
		int ledgeIndex;

		for (ledgeIndex = 0; ledgeIndex < ledgeCount; ledgeIndex++)
		{
			CompactLedge compactLedge = _ledges.ElementAt(ledgeIndex);

			sphere = new LedgeSphere();
			this.AllSpheres.Add(sphere);

			FloatPoint boxMin = default, boxMax = default, radiusVector = default;
			CompactLedgeSolver.CalculateBoundingBox(compactLedge, ref boxMin, ref boxMax);

			sphere.Center.SetInterpolate(in boxMax, in boxMin, 0.5f);
			radiusVector.Subtract(in boxMax, in sphere.Center);
			sphere.Radius = radiusVector.Length();

			if (sphere.Center.Coordinates[0] - sphere.Radius < _extentsMin.Coordinates[0]) _extentsMin.Coordinates[0] = sphere.Center.Coordinates[0] - sphere.Radius;
			if (sphere.Center.Coordinates[0] + sphere.Radius > _extentsMax.Coordinates[0]) _extentsMax.Coordinates[0] = sphere.Center.Coordinates[0] + sphere.Radius;
			if (sphere.Center.Coordinates[1] - sphere.Radius < _extentsMin.Coordinates[1]) _extentsMin.Coordinates[1] = sphere.Center.Coordinates[1] - sphere.Radius;
			if (sphere.Center.Coordinates[1] + sphere.Radius > _extentsMax.Coordinates[1]) _extentsMax.Coordinates[1] = sphere.Center.Coordinates[1] + sphere.Radius;
			if (sphere.Center.Coordinates[2] - sphere.Radius < _extentsMin.Coordinates[2]) _extentsMin.Coordinates[2] = sphere.Center.Coordinates[2] - sphere.Radius;
			if (sphere.Center.Coordinates[2] + sphere.Radius > _extentsMax.Coordinates[2]) _extentsMax.Coordinates[2] = sphere.Center.Coordinates[2] + sphere.Radius;

			float boxUnit = sphere.Radius * boxStepSize;
			sphere.BoxSizes[0] = (byte)(FloatConversion.FloatToInt((boxMax.Coordinates[0] - sphere.Center.Coordinates[0]) / boxUnit) + 1);
			sphere.BoxSizes[1] = (byte)(FloatConversion.FloatToInt((boxMax.Coordinates[1] - sphere.Center.Coordinates[1]) / boxUnit) + 1);
			sphere.BoxSizes[2] = (byte)(FloatConversion.FloatToInt((boxMax.Coordinates[2] - sphere.Center.Coordinates[2]) / boxUnit) + 1);

			sphere.Ledge = compactLedge;
			sphere.LeftChild = null;
			sphere.RightChild = null;

			_sphereClusters[clusterIndex].NextIndex = (ushort)(clusterIndex + 1);
			_sphereClusters[clusterIndex].Sphere = sphere;

			clusterIndex++;
		}

		_sphereClusters[clusterIndex - 1].NextIndex = 0;

		return;
	}

	protected void ClusterSpheresTopDownMedianCut()
	{
		VectorList<LedgeSphere> terminals = new VectorList<LedgeSphere>();

		for (int clusterIndex = _sphereClusters[0].NextIndex; clusterIndex != 0; clusterIndex = _sphereClusters[clusterIndex].NextIndex)
		{
			terminals.Add(_sphereClusters[clusterIndex].Sphere);
		}

		_sphereClusters[_sphereClusters[0].NextIndex].Sphere = this.ClusterSpheresTopDownMedianCutRecursively(terminals);

		return;
	}

	protected void CalculateBoundingBox(VectorList<LedgeSphere> terminals, ref FloatPoint extentsMin, ref FloatPoint extentsMax)
	{
		float boxStepSize = CompactLedge.BoundingBoxStepSize;

		extentsMin.Set(1000000.0f, 1000000.0f, 1000000.0f);
		extentsMax.Set(-1000000.0f, -1000000.0f, -1000000.0f);

		for (int terminalIndex = 0; terminalIndex < terminals.Count(); terminalIndex++)
		{
			LedgeSphere sphere = terminals.ElementAt(terminalIndex);

			float boxUnit = boxStepSize * sphere.Radius;

			FixedArray3<float> sphereMin = default, sphereMax = default;
			sphereMin[0] = sphere.Center.Coordinates[0] - (sphere.BoxSizes[0] * boxUnit);
			sphereMin[1] = sphere.Center.Coordinates[1] - (sphere.BoxSizes[1] * boxUnit);
			sphereMin[2] = sphere.Center.Coordinates[2] - (sphere.BoxSizes[2] * boxUnit);
			sphereMax[0] = sphere.Center.Coordinates[0] + (sphere.BoxSizes[0] * boxUnit);
			sphereMax[1] = sphere.Center.Coordinates[1] + (sphere.BoxSizes[1] * boxUnit);
			sphereMax[2] = sphere.Center.Coordinates[2] + (sphere.BoxSizes[2] * boxUnit);

			if (sphereMin[0] < extentsMin.Coordinates[0]) extentsMin.Coordinates[0] = sphereMin[0];
			if (sphereMax[0] > extentsMax.Coordinates[0]) extentsMax.Coordinates[0] = sphereMax[0];
			if (sphereMin[1] < extentsMin.Coordinates[1]) extentsMin.Coordinates[1] = sphereMin[1];
			if (sphereMax[1] > extentsMax.Coordinates[1]) extentsMax.Coordinates[1] = sphereMax[1];
			if (sphereMin[2] < extentsMin.Coordinates[2]) extentsMin.Coordinates[2] = sphereMin[2];
			if (sphereMax[2] > extentsMax.Coordinates[2]) extentsMax.Coordinates[2] = sphereMax[2];
		}

		return;
	}

	protected LedgeSphere ClusterSpheresTopDownMedianCutRecursively(VectorList<LedgeSphere> terminals)
	{
		if (terminals.Count() == 1) return (terminals.ElementAt(0));

		this.CalculateBoundingBox(terminals, ref _extentsMin, ref _extentsMax);

		float boxStepSize = CompactLedge.BoundingBoxStepSize;
		FloatPoint radiusVector = default;
		FloatPoint newCenter = default;
		float newRadius;
		newCenter.SetInterpolate(in _extentsMax, in _extentsMin, 0.5f);
		radiusVector.Subtract(in _extentsMax, in newCenter);
		newRadius = radiusVector.Length();
		float boxUnit = newRadius * boxStepSize;

		LedgeSphere newSphere = new LedgeSphere();
		this.AllSpheres.Add(newSphere);
		newSphere.Radius = newRadius;
		newSphere.Center = newCenter;
		newSphere.Ledge = null;
		newSphere.BoxSizes[0] = (byte)(FloatConversion.FloatToInt((_extentsMax.Coordinates[0] - newCenter.Coordinates[0]) / boxUnit) + 1);
		newSphere.BoxSizes[1] = (byte)(FloatConversion.FloatToInt((_extentsMax.Coordinates[1] - newCenter.Coordinates[1]) / boxUnit) + 1);
		newSphere.BoxSizes[2] = (byte)(FloatConversion.FloatToInt((_extentsMax.Coordinates[2] - newCenter.Coordinates[2]) / boxUnit) + 1);

		if (terminals.Count() == 2)
		{
			VectorList<LedgeSphere> singleLeftTerminal = new VectorList<LedgeSphere>(), singleRightTerminal = new VectorList<LedgeSphere>();
			singleLeftTerminal.Add(terminals.ElementAt(0));
			singleRightTerminal.Add(terminals.ElementAt(1));
			newSphere.LeftChild = this.ClusterSpheresTopDownMedianCutRecursively(singleLeftTerminal);
			newSphere.RightChild = this.ClusterSpheresTopDownMedianCutRecursively(singleRightTerminal);

			return (newSphere);
		}

		VectorList<LedgeSphere>[] leftTerminalsPerAxis = new VectorList<LedgeSphere>[3], rightTerminalsPerAxis = new VectorList<LedgeSphere>[3];
		leftTerminalsPerAxis[0] = new VectorList<LedgeSphere>(terminals.Count());
		leftTerminalsPerAxis[1] = new VectorList<LedgeSphere>(terminals.Count());
		leftTerminalsPerAxis[2] = new VectorList<LedgeSphere>(terminals.Count());
		rightTerminalsPerAxis[0] = new VectorList<LedgeSphere>(terminals.Count());
		rightTerminalsPerAxis[1] = new VectorList<LedgeSphere>(terminals.Count());
		rightTerminalsPerAxis[2] = new VectorList<LedgeSphere>(terminals.Count());

		FixedArray3<float> boundingBoxVolumeSums = default;

		for (int axis = 0; axis < 3; axis++)
		{
			float median = 0.0f;

			for (int terminalIndex = 0; terminalIndex < terminals.Count(); terminalIndex++)
			{
				median += terminals.ElementAt(terminalIndex).Center.Coordinates[axis];
			}

			median /= terminals.Count();

			bool toggle = true;

			for (int terminalIndex = 0; terminalIndex < terminals.Count(); terminalIndex++)
			{
				LedgeSphere terminalSphere = terminals.ElementAt(terminalIndex);

				if (terminalSphere.Center.Coordinates[axis] < (median - NumericLimits.FloatResolution))
				{
					leftTerminalsPerAxis[axis].Add(terminalSphere);
				}
				else if (terminalSphere.Center.Coordinates[axis] > (median + NumericLimits.FloatResolution))
				{
					rightTerminalsPerAxis[axis].Add(terminalSphere);
				}
				else
				{
					LedgeSphere referenceSphere;

					if (terminalIndex == terminals.Count() - 1)
					{
						referenceSphere = terminals.ElementAt(terminalIndex - 1);
					}
					else
					{
						referenceSphere = terminals.ElementAt(terminalIndex + 1);
					}

					if (referenceSphere.Center.Coordinates[axis] < (median - NumericLimits.FloatResolution))
					{
						rightTerminalsPerAxis[axis].Add(terminalSphere);
						continue;
					}

					if (referenceSphere.Center.Coordinates[axis] > (median + NumericLimits.FloatResolution))
					{
						leftTerminalsPerAxis[axis].Add(terminalSphere);
						continue;
					}

					{
						if (leftTerminalsPerAxis[axis].Count() == 0)
						{
							leftTerminalsPerAxis[axis].Add(terminalSphere);
							continue;
						}

						if (rightTerminalsPerAxis[axis].Count() == 0)
						{
							rightTerminalsPerAxis[axis].Add(terminalSphere);
							continue;
						}

						if (toggle)
						{
							leftTerminalsPerAxis[axis].Add(terminalSphere);
							toggle = false;
						}
						else
						{
							rightTerminalsPerAxis[axis].Add(terminalSphere);
							toggle = true;
						}
					}
				}
			}

			FixedArray2<FloatPoint> childMin = default, childMax = default;
			this.CalculateBoundingBox(leftTerminalsPerAxis[axis], ref childMin[0], ref childMax[0]);
			this.CalculateBoundingBox(rightTerminalsPerAxis[axis], ref childMin[1], ref childMax[1]);

			FloatPoint leftSize = new FloatPoint(MathF.Abs(childMax[0].Coordinates[0] - childMin[0].Coordinates[0]), MathF.Abs(childMax[0].Coordinates[1] - childMin[0].Coordinates[1]), MathF.Abs(childMax[0].Coordinates[2] - childMin[0].Coordinates[2]));
			FloatPoint rightSize = new FloatPoint(MathF.Abs(childMax[1].Coordinates[0] - childMin[1].Coordinates[0]), MathF.Abs(childMax[1].Coordinates[1] - childMin[1].Coordinates[1]), MathF.Abs(childMax[1].Coordinates[2] - childMin[1].Coordinates[2]));
			float leftVolume = leftSize.Coordinates[0] * leftSize.Coordinates[1] * leftSize.Coordinates[2];
			float rightVolume = rightSize.Coordinates[0] * rightSize.Coordinates[1] * rightSize.Coordinates[2];
			boundingBoxVolumeSums[axis] = rightVolume + leftVolume;
		}

		int chosenAxis = 0;
		{
			float smallestVolumeSum = NumericLimits.DoubleMax;

			for (int candidateAxis = 0; candidateAxis < 3; candidateAxis++)
			{
				if (boundingBoxVolumeSums[candidateAxis] < smallestVolumeSum)
				{
					if ((leftTerminalsPerAxis[candidateAxis].Count() != 0) && (rightTerminalsPerAxis[candidateAxis].Count() != 0))
						chosenAxis = candidateAxis;

					smallestVolumeSum = boundingBoxVolumeSums[candidateAxis];
				}
			}
		}

		newSphere.LeftChild = this.ClusterSpheresTopDownMedianCutRecursively(leftTerminalsPerAxis[chosenAxis]);
		newSphere.RightChild = this.ClusterSpheresTopDownMedianCutRecursively(rightTerminalsPerAxis[chosenAxis]);

		return (newSphere);
	}

	protected CompactLedgeTreeNode BuildLedgeTree(LedgeSphere node)
	{
		CompactLedgeTreeNode currentNode = new CompactLedgeTreeNode();

		currentNode.Center.Set(node.Center.Coordinates);
		currentNode.Radius = (float)(node.Radius);

		for (int direction = 0; direction < CompactLedge.BoundingBoxDirectionCount; direction++)
		{
			currentNode.BoxSizes[direction] = node.BoxSizes[direction];
		}

		if (node.LeftChild != null)
		{
			CompactLedgeTreeNode leftBranch = BuildLedgeTree(node.LeftChild);
			CompactLedgeTreeNode rightBranch = BuildLedgeTree(node.RightChild);

			currentNode.SetSons(leftBranch, rightBranch);
		}
		else
		{
			node.Ledge._hasChildren = false;

			currentNode.SetCompactLedge(node.Ledge);
		}

		return (currentNode);
	}

	protected void InsertRadiusInCompactSurface()
	{
		FloatPoint massCenter = default;
		FloatPoint rotationInertia = default;
		RotationInertiaSolver.CalculateMassCenterAndRotationInertia(_compactSurface, ref massCenter, ref rotationInertia);

		float massRadius = default, massRadiusDeviation = default;
		CompactLedgeSolver.CalculateRadiusToGivenCenter(_compactSurface, in massCenter,
			ref massRadius, ref massRadiusDeviation);

		_compactSurface.RotationInertia.Set(rotationInertia.Coordinates);
		_compactSurface.MassCenter.Set(massCenter.Coordinates);
		_compactSurface.UpperLimitRadius = (float)massRadius;
		_compactSurface.MaxFactorSurfaceDeviation = 0xff & (uint)FloatConversion.FloatToInt(1.0f + massRadiusDeviation / (massRadius * CompactSurface.DeviationStepSize));
	}

	protected ResultCode CreateCompactLedgeTree()
	{
		LedgeSphere rootSphere = _sphereClusters[_sphereClusters[0].NextIndex].Sphere;

		_compactSurface.SetCompactLedgeTreeRoot(this.BuildLedgeTree(rootSphere));
		_sphereClusters[0].NextIndex = 0;

		return (ResultCode.Success);
	}
}
