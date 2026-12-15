using System.Diagnostics;
using System;
using Liberty.Physics.Utility;
using Liberty.Platform;

namespace Liberty.Physics.Collisions;

internal class OctreeManager
{
	private const int MaxExponent = 40;

	internal float[] _powersOfTwo = new float[2 * MaxExponent + 1];
	internal OctreeNode _searchNode = new OctreeNode();
	internal VectorList<OctreeElement>? _collisionPartners;
	internal OctreeHash _hashTable;
	internal OctreeNode? _root;
	internal OctreeNode Root => _root ?? throw new InvalidOperationException("The octree is empty.");

	internal float Power2(int exponent)
	{
		return _powersOfTwo[exponent + MaxExponent];
	}

	internal static int FloorToInt(float value)
	{
		return FloatConversion.FloatToInt(MathF.Floor(value));
	}

	internal static int CeilToInt(float value)
	{
		return FloatConversion.FloatToInt(MathF.Ceiling(value));
	}

	public OctreeManager()
	{
		_root = null;
		_hashTable = new OctreeHash(256);

		float power = 1.0f;
		float inversePower = 1.0f;

		for (int exponent = 0; exponent <= MaxExponent; exponent++)
		{
			_powersOfTwo[MaxExponent + exponent] = power;
			_powersOfTwo[MaxExponent - exponent] = inversePower;
			power *= 2.0f;
			inversePower *= 0.5f;
		}

		return;
	}

	internal int LogBase2(float value)
	{
		return FloatMath.GetExponent(value);
	}

	internal bool BoxContainsBox(in OctreeNodeData masterData, OctreeNode subNode, int rasterLevelDifference)
	{
		int masterXInSubRaster = masterData.X << rasterLevelDifference;
		int masterYInSubRaster = masterData.Y << rasterLevelDifference;
		int masterZInSubRaster = masterData.Z << rasterLevelDifference;
		int offset = (2 << rasterLevelDifference) - 2;

		if (subNode.Data.X < masterXInSubRaster) return (false);
		if (subNode.Data.Y < masterYInSubRaster) return (false);
		if (subNode.Data.Z < masterZInSubRaster) return (false);

		if (subNode.Data.X > (masterXInSubRaster + offset)) return (false);
		if (subNode.Data.Y > (masterYInSubRaster + offset)) return (false);
		if (subNode.Data.Z > (masterZInSubRaster + offset)) return (false);

		return (true);
	}

	internal float CalculateOptimalBox(OctreeElement element, float minRadius, float maxRadius)
	{
		float rasterSize = 2.0f * minRadius;
		int sizeLevel = this.LogBase2(rasterSize) + 1;
		int nodeRasterLevel;

		if (sizeLevel < -MaxExponent)
		{
			sizeLevel = -MaxExponent;
		}

		int xMin, xMax;
		int yMin, yMax;
		int zMin, zMax;

		for (; ; sizeLevel++)
		{
			nodeRasterLevel = sizeLevel - 1;
			float inverseRasterDistance = this.Power2(-nodeRasterLevel);
			xMin = FloorToInt((element.Center.Coordinates[0] - minRadius) * inverseRasterDistance);
			xMax = CeilToInt((element.Center.Coordinates[0] + minRadius) * inverseRasterDistance);

			if (xMax > xMin + 2) continue;

			yMin = FloorToInt((element.Center.Coordinates[1] - minRadius) * inverseRasterDistance);
			yMax = CeilToInt((element.Center.Coordinates[1] + minRadius) * inverseRasterDistance);

			if (yMax > yMin + 2) continue;

			zMin = FloorToInt((element.Center.Coordinates[2] - minRadius) * inverseRasterDistance);
			zMax = CeilToInt((element.Center.Coordinates[2] + minRadius) * inverseRasterDistance);

			if (zMax > zMin + 2) continue;

			break;
		}

		_searchNode.Data.X = xMin;
		_searchNode.Data.Y = yMin;
		_searchNode.Data.Z = zMin;
		_searchNode.Data.RasterLevel = nodeRasterLevel;
		_searchNode.Data.SizeLevel = sizeLevel;

		if (minRadius >= maxRadius)
		{
			return (minRadius);
		}

		sizeLevel++;
		nodeRasterLevel = sizeLevel - 1;
		float inverseUpperRasterDistance = this.Power2(-nodeRasterLevel);

		xMin = FloorToInt((element.Center.Coordinates[0] - maxRadius) * inverseUpperRasterDistance);
		xMax = CeilToInt((element.Center.Coordinates[0] + maxRadius) * inverseUpperRasterDistance);

		if (xMax > xMin + 2)
		{
			return (minRadius);
		}

		yMin = FloorToInt((element.Center.Coordinates[1] - maxRadius) * inverseUpperRasterDistance);
		yMax = CeilToInt((element.Center.Coordinates[1] + maxRadius) * inverseUpperRasterDistance);

		if (yMax > yMin + 2)
		{
			return (minRadius);
		}

		zMin = FloorToInt((element.Center.Coordinates[2] - maxRadius) * inverseUpperRasterDistance);
		zMax = CeilToInt((element.Center.Coordinates[2] + maxRadius) * inverseUpperRasterDistance);

		if (zMax > zMin + 2)
		{
			return (minRadius);
		}

		_searchNode.Data.X = xMin;
		_searchNode.Data.Y = yMin;
		_searchNode.Data.Z = zMin;
		_searchNode.Data.RasterLevel = nodeRasterLevel;
		_searchNode.Data.SizeLevel = sizeLevel;

		return (maxRadius);
	}

	internal bool BoxOverlapsWithBox(OctreeNode largeNode, OctreeNode smallNode, int rasterLevelDifference)
	{
		if (smallNode.Data.X + 2 <= (largeNode.Data.X << rasterLevelDifference)) return (false);
		if (smallNode.Data.Y + 2 <= (largeNode.Data.Y << rasterLevelDifference)) return (false);
		if (smallNode.Data.Z + 2 <= (largeNode.Data.Z << rasterLevelDifference)) return (false);

		if (smallNode.Data.X >= ((largeNode.Data.X + 2) << rasterLevelDifference)) return (false);
		if (smallNode.Data.Y >= ((largeNode.Data.Y + 2) << rasterLevelDifference)) return (false);
		if (smallNode.Data.Z >= ((largeNode.Data.Z + 2) << rasterLevelDifference)) return (false);

		return (true);
	}

	internal OctreeNode FindSmallestBox(OctreeNode masterNode, OctreeNode subNode)
	{
		int childIndex;
		int rasterLevelDifference = (masterNode.Data.RasterLevel - 1) - subNode.Data.RasterLevel;
		for (childIndex = 0; childIndex < masterNode.Children.Count(); childIndex++)
		{
			OctreeNode child = masterNode.Children.ElementAt(childIndex);
			if (BoxContainsBox(in child.Data, subNode, rasterLevelDifference))
			{
				return (FindSmallestBox(child, subNode));
			}
		}

		return (masterNode);
	}

	internal void ConnectBoxes(OctreeNode node, OctreeNode newNode)
	{
		int rasterLevelDifference = node.Data.SizeLevel - newNode.Data.SizeLevel;

		if (rasterLevelDifference == 1)
		{
			newNode.Parent = node;
			node.Children.Add(newNode);
			if (node.Children.ElementCount > 27) PhysicsLog.Error($"*** ERROR *** Excessive amount of children: {node.Children.ElementCount}\n");

			return;
		}

		OctreeNode newSubNode = new OctreeNode();

		if (newNode.Data.X >= ((node.Data.X + 1) << rasterLevelDifference))
		{
			newSubNode.Data.X = (node.Data.X + 1) * 2;
		}
		else if (newNode.Data.X >= (((node.Data.X << 1) + 1) << (rasterLevelDifference - 1)))
		{
			newSubNode.Data.X = (node.Data.X * 2) + 1;
		}
		else
		{
			newSubNode.Data.X = node.Data.X * 2;
		}

		if (newNode.Data.Y >= ((node.Data.Y + 1) << rasterLevelDifference))
		{
			newSubNode.Data.Y = (node.Data.Y + 1) * 2;
		}
		else if (newNode.Data.Y >= (((node.Data.Y << 1) + 1) << (rasterLevelDifference - 1)))
		{
			newSubNode.Data.Y = (node.Data.Y * 2) + 1;
		}
		else
		{
			newSubNode.Data.Y = node.Data.Y * 2;
		}

		if (newNode.Data.Z >= ((node.Data.Z + 1) << rasterLevelDifference))
		{
			newSubNode.Data.Z = (node.Data.Z + 1) * 2;
		}
		else if (newNode.Data.Z >= (((node.Data.Z << 1) + 1) << (rasterLevelDifference - 1)))
		{
			newSubNode.Data.Z = (node.Data.Z * 2) + 1;
		}
		else
		{
			newSubNode.Data.Z = node.Data.Z * 2;
		}

		newSubNode.Data.RasterLevel = node.Data.RasterLevel - 1;
		newSubNode.Data.SizeLevel = node.Data.SizeLevel - 1;
		newSubNode.Parent = node;

		node.Children.Add(newSubNode);
		_hashTable.AddNode(newSubNode);

		if (node.Children.ElementCount > 27) PhysicsLog.Error($"*** ERROR *** Excessive amount of children: {node.Children.ElementCount}\n");

		ConnectBoxes(newSubNode, newNode);

		return;
	}

	internal void ExpandTree(OctreeNode newNode)
	{
		Debug.Assert(_root != null);
		if (_root.Data.SizeLevel > MaxExponent) PhysicsLog.Error($"*** ERROR *** Excessive sizelevel ({_root.Data.SizeLevel}) for element\n");

		OctreeNode oldRoot = _root;

		OctreeNode newRoot = new OctreeNode();

		int remainderX = oldRoot.Data.X % 2;
		int remainderY = oldRoot.Data.Y % 2;
		int remainderZ = oldRoot.Data.Z % 2;
		newRoot.Data.X = oldRoot.Data.X / 2;
		newRoot.Data.Y = oldRoot.Data.Y / 2;
		newRoot.Data.Z = oldRoot.Data.Z / 2;
		newRoot.Data.RasterLevel = oldRoot.Data.RasterLevel + 1;
		newRoot.Data.SizeLevel = oldRoot.Data.SizeLevel + 1;

		float rootRasterDistance = this.Power2(newRoot.Data.RasterLevel);
		float newNodeRasterDistance = this.Power2(newNode.Data.RasterLevel);

		if (remainderX == -1)
		{
			newRoot.Data.X--;
		}
		else if (remainderX == 0)
		{
			if ((newNode.Data.X * newNodeRasterDistance) < (rootRasterDistance * newRoot.Data.X))
			{
				newRoot.Data.X--;
			}
		}
		if (remainderY == -1)
		{
			newRoot.Data.Y--;
		}
		else if (remainderY == 0)
		{
			if ((newNode.Data.Y * newNodeRasterDistance) < (rootRasterDistance * newRoot.Data.Y))
			{
				newRoot.Data.Y--;
			}
		}
		if (remainderZ == -1)
		{
			newRoot.Data.Z--;
		}
		else if (remainderZ == 0)
		{
			if ((newNode.Data.Z * newNodeRasterDistance) < (rootRasterDistance * newRoot.Data.Z))
			{
				newRoot.Data.Z--;
			}
		}

		newRoot.Children.Add(oldRoot);
		oldRoot.Parent = newRoot;
		_hashTable.AddNode(newRoot);

		_root = newRoot;

		return;
	}

	internal void CollectSubBoxCollisionPartners(OctreeElement element, OctreeNode node)
	{
		{
			for (int elementIndex = node.Elements.Count() - 1; elementIndex >= 0; elementIndex--)
			{
				OctreeElement otherElement = node.Elements.ElementAt(elementIndex);
				float squaredDistance = otherElement.Center.SquaredDistanceTo(in element.Center);

				float minimalDistance = element.Radius + otherElement.Radius;
				if (squaredDistance > minimalDistance * minimalDistance) continue;
				Debug.Assert(_collisionPartners != null);
				_collisionPartners.Add(otherElement);
			}
		}
		{
			for (int childIndex = node.Children.Count() - 1; childIndex >= 0; childIndex--)
			{
				CollectSubBoxCollisionPartners(element, node.Children.ElementAt(childIndex));
			}
		}
		return;
	}

	internal void CollectCollisionPartners(OctreeElement element, OctreeNode masterNode, OctreeNode newNode)
	{
		{
			for (int elementIndex = masterNode.Elements.Count() - 1; elementIndex >= 0; elementIndex--)
			{
				OctreeElement otherElement = masterNode.Elements.ElementAt(elementIndex);
				float squaredDistance = otherElement.Center.SquaredDistanceTo(in element.Center);

				float minimalDistance = element.Radius + otherElement.Radius;
				if (squaredDistance > minimalDistance * minimalDistance) continue;
				Debug.Assert(_collisionPartners != null);
				_collisionPartners.Add(otherElement);
			}
		}
		if ((masterNode.Data.SizeLevel - 1) > newNode.Data.SizeLevel)
		{
			int rasterLevelDifference = (masterNode.Data.RasterLevel - 1) - newNode.Data.RasterLevel;
			for (int childIndex = 0; childIndex < masterNode.Children.Count(); childIndex++)
			{
				OctreeNode child = masterNode.Children.ElementAt(childIndex);
				if (child == newNode)
				{
					CollectSubBoxCollisionPartners(element, child);
				}
				else
				{
					if (BoxOverlapsWithBox(child, newNode, rasterLevelDifference))
					{
						CollectCollisionPartners(element, child, newNode);
					}
				}
			}
		}
		else
		{
			int rasterLevelDifference = newNode.Data.RasterLevel - (masterNode.Data.RasterLevel - 1);
			for (int childIndex = 0; childIndex < masterNode.Children.Count(); childIndex++)
			{
				OctreeNode child = masterNode.Children.ElementAt(childIndex);
				if (child == newNode)
				{
					CollectSubBoxCollisionPartners(element, child);
				}
				else
				{
					if (BoxOverlapsWithBox(newNode, child, rasterLevelDifference))
					{
						CollectCollisionPartners(element, child, newNode);
					}
				}
			}
		}

		return;
	}

	public float InsertOctreeElement(OctreeElement? element, float minRadius, float maxRadius,
		VectorList<OctreeElement> collidingBalls)
	{
		if (element == null)
		{
			return (0);
		}

		float usedRadius;

		usedRadius = CalculateOptimalBox(element, minRadius, maxRadius);
		element.Radius = (float)usedRadius;

		OctreeNode? newNode = null;
		newNode = _hashTable.FindNode(_searchNode);

		if (newNode != null)
		{
			newNode.Elements.Add(element);
			element.Node = newNode;
		}
		else
		{
			newNode = new OctreeNode();
			newNode.Data.X = _searchNode.Data.X;
			newNode.Data.Y = _searchNode.Data.Y;
			newNode.Data.Z = _searchNode.Data.Z;
			newNode.Data.RasterLevel = _searchNode.Data.RasterLevel;
			newNode.Data.SizeLevel = _searchNode.Data.SizeLevel;

			newNode.Elements.Add(element);
			element.Node = newNode;

			if (_root == null)
			{
				_root = newNode;
				_hashTable.AddNode(newNode);
				return (usedRadius);
			}

			for (; ; )
			{
				if (_root.Data.RasterLevel >= newNode.Data.RasterLevel)
				{
					if (!BoxContainsBox(in _root.Data, newNode, _root.Data.RasterLevel - newNode.Data.RasterLevel))
					{
						ExpandTree(newNode);
						continue;
					}
				}
				else
				{
					ExpandTree(newNode);
					continue;
				}
				break;
			}

			if (_root.Data.RasterLevel == newNode.Data.RasterLevel)
			{
				_root.Elements.Add(element);
				element.Node = _root;

				newNode.Delete();
				newNode = _root;
			}
			else
			{
				this._hashTable.AddNode(newNode);

				OctreeNode smallestNode;
				smallestNode = FindSmallestBox(_root, newNode);

				ConnectBoxes(smallestNode, newNode);
			}
		}

		_collisionPartners = collidingBalls;
		if (_collisionPartners != null)
		{
			Debug.Assert(_root != null);
			CollectCollisionPartners(element, _root, newNode);
		}

		return (usedRadius);
	}

	internal OctreeNode? CleanupNode(OctreeNode node)
	{
		if (node.Elements.ElementCount != 0) return (null);
		if (node.Children.ElementCount != 0) return (null);

		if (node.Parent == null)
		{
			_root = null;
		}

		_hashTable.RemoveNode(node);

		OctreeNode? parent = node.Parent;
		node.Delete();

		return (parent);
	}

	public void RemoveOctreeElement(OctreeElement element)
	{
		OctreeNode? node = element.Node;
		if (node == null) return;

		element.Node = null;
		node.Elements.Remove(element);

		while ((node = CleanupNode(node)) != null) {; }

		return;
	}

	internal void GetLeftUpperFrontCornerWorldSpace(OctreeNode node, ref FloatPoint corner, ref float cubeSize)
	{
		corner.Coordinates[0] = (float)(this.Power2(node.Data.RasterLevel) * node.Data.X);
		corner.Coordinates[1] = (float)(this.Power2(node.Data.RasterLevel) * node.Data.Y);
		corner.Coordinates[2] = (float)(this.Power2(node.Data.RasterLevel) * node.Data.Z);
		cubeSize = (float)(this.Power2(node.Data.SizeLevel));

		return;
	}
}
