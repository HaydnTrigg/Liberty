using System.Diagnostics.CodeAnalysis;
using System.Diagnostics;
using System;
using System.Globalization;
using Liberty.Physics.Utility;

namespace Liberty.Physics.ConvexHulls;

internal static class Qhull
{
	public static QhullMemory MemoryAllocator = new();

	public static int SizeOfFacet => System.IntPtr.Size == 8 ? 120 : 88;

	public static int SizeOfVertex => System.IntPtr.Size == 8 ? 40 : 24;

	public static int SizeOfRidge => System.IntPtr.Size == 8 ? 32 : 16;

	public static int SizeOfMerge => System.IntPtr.Size == 8 ? 32 : 24;

	public static int SizeOfHashEntry => System.IntPtr.Size == 8 ? 24 : 12;

	public static int SizeOfSet => 2 * System.IntPtr.Size;

	public const bool AllOption = true;

	public const int MaxMergeCount = 511;

	public const int MaxId = 0xFFFFFF;

	public const int UnknownPointId = -1;

	public const int InteriorPointId = -2;

	public const int NullPointId = -3;

	public static QhullState CurrentState = new();

	public static QhullState State => CurrentState;

	public static Facet OtherFacet(Ridge ridge, Facet facet) => ((ridge.Top == facet) ? ridge.Bottom : ridge.Top);

	[DoesNotReturn]
	public static void LongJump(JumpBuffer target, int value) => throw new QhullLongJump(target, value == 0 ? 1 : value);

	public static int SetElementSize => IntPtr.Size;

	public static object? PointAsElement(double[]? point) => point;

	public static double[]? ElementAsPoint(object? element) => (double[]?)element;

	public static object? SetElementAt(QhullSet set, int index) => set.Elements[index].Value;

	public static object? SetFirst(QhullSet set) => set.Elements[0].Value;

	public static object? SetSecond(QhullSet set) => set.Elements[1].Value;

	public static int SetSizeUnchecked(QhullSet set)
	{
		int size;
		return ((size = set.Elements[set.MaxSize].IntegerValue) != 0) ? (--size) : (size = set.MaxSize);
	}

	public static void QuickSort<T>(Span<T> elements, Func<T, T, int> comparison) => Liberty.Platform.CRuntimeSort.QuickSort(elements, comparison);

	public static void QuickSort(QhullSet set, int count, Func<object?, object?, int> comparison)
	{
		QuickSort<SetElement>(set.Elements.AsSpan(0, count), (first, second) => comparison(first.Value, second.Value));
	}

	public static string FormatGeneral(double value, int width, int precision, bool upper = false)
	{
		string text;
		if (double.IsNaN(value))
			text = upper ? "NAN" : "nan";
		else if (double.IsInfinity(value))
			text = value < 0 ? (upper ? "-INF" : "-inf") : (upper ? "INF" : "inf");
		else
		{
			int significantDigits = precision < 0 ? 6 : precision == 0 ? 1 : precision;
			string exponentForm = value.ToString("E" + (significantDigits - 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
			int exponentPosition = exponentForm.IndexOf('E');
			int decimalExponent = int.Parse(exponentForm.AsSpan(exponentPosition + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
			if (value == 0)
				decimalExponent = 0;
			string mantissa;
			string exponent = "";
			if (significantDigits > decimalExponent && decimalExponent >= -4)
				mantissa = value.ToString("F" + (significantDigits - 1 - decimalExponent).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
			else
			{
				mantissa = exponentForm.Substring(0, exponentPosition);
				exponent = (upper ? "E" : "e") + (decimalExponent < 0 ? "-" : "+") + Math.Abs(decimalExponent).ToString("00", CultureInfo.InvariantCulture);
			}
			if (mantissa.Contains('.'))
				mantissa = mantissa.TrimEnd('0').TrimEnd('.');
			text = mantissa + exponent;
			if (value == 0 && double.IsNegative(value) && !text.StartsWith('-'))
				text = "-" + text;
		}
		return text.PadLeft(width);
	}

	public static double Absolute(double value) => ((value < 0) ? -value : value);

	public static double Maximum(double first, double second) => (first < second ? second : first);

	public static double Determinant2x2(double a1, double a2, double b1, double b2) => (a1 * b2 - a2 * b1);

	public static double Determinant3x3(double a1, double a2, double a3, double b1, double b2, double b3, double c1, double c2, double c3) =>
		(a1 * Determinant2x2(b2, b3, c2, c3)
		- b1 * Determinant2x2(a2, a3, c2, c3) + c1 * Determinant2x2(a2, a3, b2, b3));

	public const double DegenerateAngle = 5.0;

	public const double ConcaveAngleOffset = 1.5;

	public const bool MergeApex = true;

	public const int DataFault = 1;

	public static readonly Facet DuplicateRidgeMarker = new();

	public static readonly Facet MergeRidgeMarker = new();

	public const double RealMax = double.MaxValue;

	public const double RealMin = 2.2250738585072014e-308;

	public const double RealEpsilon = 2.2204460492503131e-016;

	public const double RandomMax = (double)2147483646U;

	public const bool OrientClockwise = false;

	public const int HashFactor = 2;

	public static int MemoryAlignment => sizeof(double) < System.IntPtr.Size ? System.IntPtr.Size : sizeof(double);

	public const int MemoryBufferSize = 0x10000;

	public const int InitialMemoryBufferSize = 0x20000;

	public const int Dimension = 3;

	public const int BestCentrumExtraVertices = 20;

	public const int BestCentrumVertexFactor = 2;

	public const int BestNonConvexExtraVertices = 15;

	public const int MaxNewCentrumExtraVertices = 5;

	public static double ClearlyOutsideDistance => Maximum(4 * State.MinOutside, 2 * State.MaxOutside);

	public const int NearInsideRatio = 5;

	public const int UseFindBestNewMerges = 50;

	public const int WideCoplanarFactor = 6;

	public const double MaxNarrowCosine = -0.98;

	internal static int CompareAngle(object? first, object? second)
	{
		Merge firstMerge = (Merge)first!, secondMerge = (Merge)second!;

		return ((firstMerge.Angle > secondMerge.Angle) ? 1 : -1);
	}

	internal static int CompareVisitId(object? first, object? second)
	{
		Vertex firstVertex = (Vertex)first!, secondVertex = (Vertex)second!;

		return unchecked((int)(firstVertex.VisitId - secondVertex.VisitId));
	}

	public static void Premerge(double maxCentrum, double maxCosine)
	{
		bool alreadyMerged = false;
		Facet? newFacet;

		if (CheckZero(testAll: false))
			return;
		State.CentrumRadius = maxCentrum;
		State.MaxCosine = maxCosine;
		State.DegenerateMergeSet = SetTemporary(State.TemporarySetSize);
		State.FacetMergeSet = SetTemporary(State.TemporarySetSize);
		MarkDuplicateRidges(State.NewFacetList);
		MergeAllCycles(State.NewFacetList, ref alreadyMerged);
		MergeDuplicateRidges(ref alreadyMerged);
		for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
		{
			if (!newFacet.Simplicial && !newFacet.MergeRidge)
				CheckDegenerateRedundantNeighbors(newFacet, null);
		}
		if (MergeDegenerateRedundant() != 0)
			alreadyMerged = true;
		MergeFlippedFacets(State.NewFacetList, ref alreadyMerged);
		GetInitialMergeSet(State.NewFacetList);
		MergeAll(alreadyMerged);
		SetTemporaryFree(ref State.FacetMergeSet);
		SetTemporaryFree(ref State.DegenerateMergeSet);
	}

	public static void MergeAll(bool alreadyMerged)
	{
		Facet firstFacet, secondFacet;
		Merge? merge;
		bool wasMerged = true;
		MergeType mergeType;

		while (true)
		{
			wasMerged = false;
			while (SetSize(State.FacetMergeSet) != 0)
			{
				while ((merge = (Merge?)SetDeleteLast(State.FacetMergeSet)) != null)
				{
					firstFacet = merge.FirstFacet;
					secondFacet = merge.SecondFacet;
					mergeType = merge.Type;
					if (firstFacet.Visible || secondFacet.Visible)
						continue;
					if ((firstFacet.NewFacet && !firstFacet.Tested)
						|| (secondFacet.NewFacet && !secondFacet.Tested))
					{
						if (mergeType <= MergeType.AngleCoplanar)
							continue;
					}
					MergeNonConvex(firstFacet, secondFacet);
					MergeDegenerateRedundant();
					wasMerged = true;
				}
				GetMergeSet(State.NewFacetList);
			}
			if (State.HasVertexNeighbors && (wasMerged || alreadyMerged))
			{
				alreadyMerged = false;
				if (ReduceVertices())
				{
					GetMergeSet(State.NewFacetList);
					continue;
				}
			}
			break;
		}
	}

	public static void AppendMergeSet(Facet facet, Facet neighbor, MergeType mergeType, double? angle)
	{
		Merge merge;
		Merge? lastMerge;

		if (facet.Redundant)
			return;
		if (facet.Degenerate && mergeType == MergeType.Degenerate)
			return;
		merge = new Merge(facet, neighbor, mergeType);
		merge.Angle = 0.0;
		if (angle != null)
			merge.Angle = angle.Value;
		if (mergeType < MergeType.Degenerate)
			SetAppend(ref State.FacetMergeSet, merge);
		else if (mergeType == MergeType.Degenerate)
		{
			facet.Degenerate = true;
			if ((lastMerge = (Merge?)SetLast(State.DegenerateMergeSet)) == null
			|| lastMerge.Type == MergeType.Degenerate)
				SetAppend(ref State.DegenerateMergeSet, merge);
			else
				SetAddNth(ref State.DegenerateMergeSet, 0, merge);
		}
		else
		{
			facet.Redundant = true;
			SetAppend(ref State.DegenerateMergeSet, merge);
		}
	}

	public static QhullSet? GetBaseVertices(Facet sameCycle)
	{
		Facet? sameFacet;
		Vertex? apex, vertex;
		int nextVertexIndex;
		QhullSet? vertices = SetTemporary(State.TemporarySetSize);

		apex = (Vertex?)SetFirst(sameCycle.RequiredVertices);
		apex!.VisitId = ++State.VertexVisitId;
		for (sameFacet = sameCycle.Link.SameCycle; sameFacet != null; sameFacet = (sameFacet == sameCycle ? null : sameFacet.Link.SameCycle))
		{
			if (sameFacet.MergeRidge)
				continue;
			vertex = null; if (sameFacet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)sameFacet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			{
				if (vertex.VisitId != State.VertexVisitId)
				{
					SetAppend(ref vertices, vertex);
					vertex.VisitId = State.VertexVisitId;
					vertex.Seen = false;
				}
			}
		}
		return vertices;
	}

	public static bool CheckZero(bool testAll)
	{
		Facet? facet, neighbor;
		int nextNeighborIndex;
		Facet? horizon, facetList;
		int vertexIndex;
		Vertex? vertex;
		int nextVertexIndex;
		double distance = 0;

		if (testAll)
			facetList = State.FacetList;
		else
		{
			facetList = State.NewFacetList;
			if (facetList != null) for (facet = facetList; facet != null && facet.Next != null; facet = facet.Next)
			{
				horizon = (Facet?)SetFirst(facet.RequiredNeighbors);
				if (!horizon!.Simplicial
					|| facet.Flipped || facet.DuplicateRidge || !facet.HasNormal)
				{
					State.CheckZeroAlwaysSucceeds = false;
					return false;
				}
			}
		}
		if (facetList != null) for (facet = facetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			State.VertexVisitId++;
			vertexIndex = 0;
			horizon = null;
			neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
			{
				if (vertexIndex == 0 && !testAll)
				{
					horizon = neighbor;
					vertexIndex++;
					continue;
				}
				vertex = (Vertex?)SetElementAt(facet.RequiredVertices, vertexIndex++);
				vertex!.VisitId = State.VertexVisitId;
				DistanceToPlane(vertex.Point, neighbor, ref distance);
				if (distance >= -State.DistanceRoundoff)
				{
					State.CheckZeroAlwaysSucceeds = false;
					return false;
				}
			}
			if (!testAll)
			{
				vertex = null; if (horizon!.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)horizon.Vertices.Elements[nextVertexIndex++].Value) != null;)
				{
					if (vertex.VisitId != State.VertexVisitId)
					{
						DistanceToPlane(vertex.Point, facet, ref distance);
						if (distance >= -State.DistanceRoundoff)
						{
							State.CheckZeroAlwaysSucceeds = false;
							return false;
						}
						break;
					}
				}
			}
		}
		return true;
	}

	public static void CopyNonConvex(Ridge nonConvexRidge)
	{
		Facet? facet, otherFacet;
		Ridge? ridge;
		int nextRidgeIndex;

		facet = nonConvexRidge.Top;
		otherFacet = nonConvexRidge.Bottom;
		ridge = null; if (facet!.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			if (otherFacet == OtherFacet(ridge, facet) && ridge != nonConvexRidge)
			{
				ridge.NonConvex = true;
				break;
			}
		}
	}

	public static void CheckDegenerateRedundantFacet(Facet facet)
	{
		Vertex? vertex;
		int nextVertexIndex;
		Facet? neighbor;
		int nextNeighborIndex;

		neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			State.VertexVisitId++;
			vertex = null; if (neighbor.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)neighbor.Vertices.Elements[nextVertexIndex++].Value) != null;)
				vertex.VisitId = State.VertexVisitId;
			vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			{
				if (vertex.VisitId != State.VertexVisitId)
					break;
			}
			if (vertex == null)
			{
				AppendMergeSet(facet, neighbor, MergeType.Redundant, null);
				return;
			}
		}
		if (SetSize(facet.Neighbors) < Dimension)
		{
			AppendMergeSet(facet, facet, MergeType.Degenerate, null);
		}
	}

	public static void CheckDegenerateRedundantNeighbors(Facet facet, Facet? deletedFacet)
	{
		Vertex? vertex;
		int nextVertexIndex;
		Facet? neighbor;
		int nextNeighborIndex;

		if (SetSize(facet.Neighbors) < Dimension)
		{
			AppendMergeSet(facet, facet, MergeType.Degenerate, null);
		}
		if (deletedFacet == null)
			deletedFacet = facet;
		State.VertexVisitId++;
		vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			vertex.VisitId = State.VertexVisitId;
		neighbor = null; if (deletedFacet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)deletedFacet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			if (neighbor == facet)
				continue;
			vertex = null; if (neighbor.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)neighbor.Vertices.Elements[nextVertexIndex++].Value) != null;)
			{
				if (vertex.VisitId != State.VertexVisitId)
					break;
			}
			if (vertex == null)
			{
				AppendMergeSet(neighbor, facet, MergeType.Redundant, null);
			}
		}
		neighbor = null; if (deletedFacet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)deletedFacet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			if (neighbor == facet)
				continue;
			if (SetSize(neighbor.Neighbors) < Dimension)
			{
				AppendMergeSet(neighbor, neighbor, MergeType.Degenerate, null);
			}
		}
	}

	public static Vertex? FindNewVertex(Vertex oldVertex, QhullSet? vertices, QhullSet? ridges)
	{
		Vertex? vertex;
		int nextVertexIndex;
		QhullSet? newRidges;
		Ridge? ridge;
		int nextRidgeIndex;
		int hashSize;
		int hashSlot = 0;

		vertex = null; if (vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)vertices.Elements[nextVertexIndex++].Value) != null;)
			vertex.VisitId = 0;
		ridge = null; if (ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			vertex = null; if (ridge.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)ridge.Vertices.Elements[nextVertexIndex++].Value) != null;)
				vertex.VisitId++;
		}
		vertex = null; if (vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if (vertex.VisitId == 0)
			{
				SetDeleteNth(vertices, (nextVertexIndex - 1));
				nextVertexIndex--;
			}
		}
		State.VertexVisitId += (uint)SetSize(ridges);
		if (SetSize(vertices) == 0)
		{
			return null;
		}
		QuickSort(vertices!, SetSize(vertices), CompareVisitId);
		hashSize = NewHashTable(SetSize(ridges));
		ridge = null; if (ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)ridges.Elements[nextRidgeIndex++].Value) != null;)
			HashRidge(State.HashTable, hashSize, ridge, oldVertex);
		vertex = null; if (vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			newRidges = GetVertexRidges(vertex);
			ridge = null; if (newRidges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)newRidges.Elements[nextRidgeIndex++].Value) != null;)
			{
				if (FindHashedRidge(State.HashTable, hashSize, ridge, vertex, oldVertex, ref hashSlot) != null)
				{
					break;
				}
			}
			SetTemporaryFree(ref newRidges);
			if (ridge == null)
				break;
		}
		SetFree(ref State.HashTable);
		return vertex;
	}

	public static void TestBestNeighbor(bool testCentrum, Facet facet, Facet? neighbor, ref Facet? bestFacet, ref double bestDistance, ref double bestMinDistance, ref double bestMaxDistance)
	{
		double distance = 0, minDistance = 0, maxDistance = 0;

		if (testCentrum)
		{
			DistanceToPlane(facet.Center, neighbor, ref distance);
			distance *= Dimension;
			if (distance < 0)
			{
				maxDistance = 0;
				minDistance = distance;
				distance = -distance;
			}
			else
				maxDistance = distance;
		}
		else
			distance = GetDistance(facet, neighbor, ref minDistance, ref maxDistance);
		if (distance < bestDistance)
		{
			bestFacet = neighbor;
			bestMinDistance = minDistance;
			bestMaxDistance = maxDistance;
			bestDistance = distance;
		}
	}

	public static Facet? FindBestNeighbor(Facet facet, ref double distance, ref double minDistance, ref double maxDistance)
	{
		Facet? neighbor, bestFacet = null;
		int nextNeighborIndex;
		Ridge? ridge;
		int nextRidgeIndex;
		bool nonConvex = true, testCentrum = false;
		int size = SetSize(facet.Vertices);

		distance = RealMax;
		if (size > BestCentrumVertexFactor * Dimension + BestCentrumExtraVertices)
		{
			testCentrum = true;
			if (!facet.HasCenter)
				facet.Center = GetCentrum(facet);
		}
		if (size > Dimension + BestNonConvexExtraVertices)
		{
			ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
			{
				if (ridge.NonConvex)
				{
					neighbor = OtherFacet(ridge, facet);
					TestBestNeighbor(testCentrum, facet, neighbor,
							  ref bestFacet, ref distance, ref minDistance, ref maxDistance);
				}
			}
		}
		if (bestFacet == null)
		{
			nonConvex = false;
			neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
				TestBestNeighbor(testCentrum, facet, neighbor,
						ref bestFacet, ref distance, ref minDistance, ref maxDistance);
		}
		if (bestFacet == null)
		{
			PhysicsLog.Message($"qhull internal error (qh_findbestneighbor): no neighbors for f{facet.Id}\n");

			ErrorExit(QhullError.Internal);
		}
		if (testCentrum)
			GetDistance(facet, bestFacet, ref minDistance, ref maxDistance);
		_ = nonConvex;
		return bestFacet;
	}

	public static void MergeFlippedFacets(Facet? facetList, ref bool wasMerged)
	{
		Facet? facet, neighbor, flippedFacet;
		double distance = 0, minDistance = 0, maxDistance = 0;
		Merge? merge;
		int nextMergeIndex;
		QhullSet? otherMerges;
		int mergeCount = 0;

		if (facetList != null) for (facet = facetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet.Flipped && !facet.Visible)
				AppendMergeSet(facet, facet, MergeType.Flipped, null);
		}
		otherMerges = SetTemporaryPop();
		State.FacetMergeSet = SetTemporary(State.TemporarySetSize);
		SetTemporaryPush(otherMerges);
		merge = null; if (otherMerges != null) for (nextMergeIndex = 0; (merge = (Merge?)otherMerges.Elements[nextMergeIndex++].Value) != null;)
		{
			flippedFacet = merge.FirstFacet;
			if (merge.Type != MergeType.Flipped || flippedFacet!.Visible)
				continue;
			neighbor = FindBestNeighbor(flippedFacet, ref distance, ref minDistance, ref maxDistance);
			MergeFacet(flippedFacet, neighbor, minDistance, maxDistance, mergeApex: false);
			mergeCount++;
			MergeDegenerateRedundant();
		}
		merge = null; if (otherMerges != null) for (nextMergeIndex = 0; (merge = (Merge?)otherMerges.Elements[nextMergeIndex++].Value) != null;)
		{
			if (!merge.FirstFacet.Visible && !merge.SecondFacet.Visible)
				SetAppend(ref State.FacetMergeSet, merge);
		}
		SetTemporaryFree(ref otherMerges);
		if (mergeCount != 0)
			wasMerged = true;
	}

	public static void MergeDuplicateRidges(ref bool wasMerged)
	{
		Facet? firstFacet, secondFacet;
		Merge? merge;
		int nextMergeIndex;
		double firstDistance, secondDistance, firstMinDistance = 0, secondMinDistance = 0, firstMaxDistance = 0, secondMaxDistance = 0;
		QhullSet? otherMerges;
		int mergeCount = 0;

		otherMerges = SetTemporaryPop();
		State.FacetMergeSet = SetTemporary(State.TemporarySetSize);
		SetTemporaryPush(otherMerges);
		merge = null; if (otherMerges != null) for (nextMergeIndex = 0; (merge = (Merge?)otherMerges.Elements[nextMergeIndex++].Value) != null;)
		{
			if (merge.Type != MergeType.DuplicateRidge)
				continue;
			firstFacet = merge.FirstFacet;
			secondFacet = merge.SecondFacet;
			while (firstFacet!.Visible)
				firstFacet = firstFacet.Link.Replacement;
			while (secondFacet!.Visible)
				secondFacet = secondFacet.Link.Replacement;
			if (firstFacet == secondFacet)
				continue;
			if (!SetContains(secondFacet.Neighbors, firstFacet))
			{
				PhysicsLog.Message($"qhull internal error (qh_forcedmerges): f{merge.FirstFacet.Id} and f{merge.SecondFacet.Id} had a duplicate ridge but as f{firstFacet.Id} and f{secondFacet.Id} they are no longer neighbors\n");
				ErrorExit(QhullError.Internal);
			}
			firstDistance = GetDistance(firstFacet, secondFacet, ref firstMinDistance, ref firstMaxDistance);
			secondDistance = GetDistance(secondFacet, firstFacet, ref secondMinDistance, ref secondMaxDistance);
			if (firstDistance < secondDistance)
				MergeFacet(firstFacet, secondFacet, firstMinDistance, firstMaxDistance, mergeApex: false);
			else
			{
				MergeFacet(secondFacet, firstFacet, secondMinDistance, secondMaxDistance, mergeApex: false);
				firstDistance = secondDistance;
				firstFacet = secondFacet;
			}
			if (!firstFacet.Flipped)
				mergeCount++;
		}
		merge = null; if (otherMerges != null) for (nextMergeIndex = 0; (merge = (Merge?)otherMerges.Elements[nextMergeIndex++].Value) != null;)
		{
			if (merge.Type != MergeType.DuplicateRidge)
				SetAppend(ref State.FacetMergeSet, merge);
		}
		SetTemporaryFree(ref otherMerges);
		if (mergeCount != 0)
			wasMerged = true;
	}

	public static void GetMergeSet(Facet? facetList)
	{
		Facet? facet, neighbor;
		int nextNeighborIndex;
		Ridge? ridge;
		int nextRidgeIndex;
		int mergeCount;

		mergeCount = SetSize(State.FacetMergeSet);
		State.VisitId++;
		if (facetList != null) for (facet = facetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet.Tested)
				continue;
			facet.VisitId = State.VisitId;
			facet.Tested = true;
			neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
				neighbor.Seen = false;
			ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
			{
				if (ridge.Tested && !ridge.NonConvex)
					continue;
				neighbor = OtherFacet(ridge, facet);
				if (neighbor!.Seen)
				{
					ridge.Tested = true;
					ridge.NonConvex = false;
				}
				else if (neighbor.VisitId != State.VisitId)
				{
					ridge.Tested = true;
					ridge.NonConvex = false;
					neighbor.Seen = true;
					if (TestAppendMerge(facet, neighbor))
						ridge.NonConvex = true;
				}
			}
		}
		mergeCount = SetSize(State.FacetMergeSet);
		QuickSort(State.FacetMergeSet!, mergeCount, CompareAngle);
	}

	public static void GetInitialMergeSet(Facet? facetList)
	{
		Facet? facet, neighbor;
		int nextNeighborIndex;
		Ridge? ridge;
		int nextRidgeIndex;
		int mergeCount;

		State.VisitId++;
		if (facetList != null) for (facet = facetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			facet.VisitId = State.VisitId;
			facet.Tested = true;
			neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
			{
				if (neighbor.VisitId != State.VisitId)
				{
					if (TestAppendMerge(facet, neighbor))
					{
						ridge = null; if (neighbor.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)neighbor.Ridges.Elements[nextRidgeIndex++].Value) != null;)
						{
							if (facet == OtherFacet(ridge, neighbor))
							{
								ridge.NonConvex = true;
								break;
							}
						}
					}
				}
			}
			ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
				ridge.Tested = true;
		}
		mergeCount = SetSize(State.FacetMergeSet);
		QuickSort(State.FacetMergeSet!, mergeCount, CompareAngle);
	}

	public static void HashRidge(QhullSet? hashTable, int hashSize, Ridge ridge, Vertex oldVertex)
	{
		int hash;
		Ridge? slotRidge;

		hash = (int)ComputeHash(hashSize, ridge.Vertices, Dimension - 1, 0, oldVertex);
		while (true)
		{
			if ((slotRidge = (Ridge?)SetElementAt(hashTable!, hash)) == null)
			{
				Debug.Assert(hashTable != null);
				hashTable.Elements[hash].Value = ridge;
				break;
			}
			else if (slotRidge == ridge)
				break;
			if (++hash == hashSize)
				hash = 0;
		}
	}

	public static Ridge? FindHashedRidge(QhullSet? hashTable, int hashSize, Ridge ridge, Vertex vertex, Vertex oldVertex, ref int hashSlot)
	{
		int hash;
		Ridge? slotRidge;

		hashSlot = 0;
		hash = (int)ComputeHash(hashSize, ridge.Vertices, Dimension - 1, 0, vertex);
		while ((slotRidge = (Ridge?)SetElementAt(hashTable!, hash)) != null)
		{
			if (slotRidge == ridge)
				hashSlot = -1;
			else
			{
				if (SetEqualExcept(ridge.RequiredVertices, vertex, slotRidge.RequiredVertices, oldVertex))
					return slotRidge;
			}
			if (++hash == hashSize)
				hash = 0;
		}
		if (hashSlot == 0)
			hashSlot = hash;
		return null;
	}

	public static void MakeRidges(Facet? facet)
	{
		Facet? neighbor;
		int nextNeighborIndex;
		Ridge? ridge;
		int nextRidgeIndex;
		int neighborIndex, neighborCount;
		bool topOrient, hasMergeRidge = false;

		if (!facet!.Simplicial)
			return;
		facet.Simplicial = false;
		neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			if (neighbor == MergeRidgeMarker)
				hasMergeRidge = true;
			else
				neighbor.Seen = false;
		}
		ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
			OtherFacet(ridge, facet).Seen = true;
		neighbor = null; if (facet.Neighbors != null) for (neighborIndex = 0, neighbor = (Facet?)facet.Neighbors.Elements[0].Value,
			neighborCount = SetSize(facet.Neighbors); neighborIndex < neighborCount; neighbor = (Facet?)facet.Neighbors.Elements[++neighborIndex].Value)
		{
			if (neighbor == MergeRidgeMarker)
				continue;
			else if (!neighbor!.Seen)
			{
				topOrient = facet.TopOrient ^ ((neighborIndex & 0x1) != 0);
				ridge = NewRidge(topOrient ? facet : neighbor, topOrient ? neighbor : facet);
				ridge.Vertices = NewSetDeleteNthSorted(facet.RequiredVertices, Dimension,
										  neighborIndex, 0);
				SetAppend(ref facet.Ridges, ridge);
				SetAppend(ref neighbor.Ridges, ridge);
			}
		}
		if (hasMergeRidge)
		{
			while (SetDelete(facet.Neighbors, MergeRidgeMarker) != null)
				;
		}
	}

	public static void MarkDuplicateRidges(Facet? facetList)
	{
		Facet? facet, neighbor;
		int nextNeighborIndex;
		int mergeCount = 0;
		Merge? merge;
		int nextMergeIndex;

		if (facetList != null) for (facet = facetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet.DuplicateRidge)
			{
				neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
				{
					if (neighbor == MergeRidgeMarker)
					{
						facet.MergeRidge = true;
						continue;
					}
					if (neighbor.DuplicateRidge
					&& !SetContains(neighbor.Neighbors, facet))
					{
						AppendMergeSet(facet, neighbor, MergeType.DuplicateRidge, null);
						facet.NeighborMergeRidge = true;
						facet.MergeRidge = true;
						mergeCount++;
					}
				}
			}
		}
		if (mergeCount == 0)
			return;
		if (facetList != null) for (facet = facetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet.MergeRidge && !facet.NeighborMergeRidge)
				MakeRidges(facet);
		}
		merge = null; if (State.FacetMergeSet != null) for (nextMergeIndex = 0; (merge = (Merge?)State.FacetMergeSet.Elements[nextMergeIndex++].Value) != null;)
		{
			if (merge.Type == MergeType.DuplicateRidge)
			{
				SetAppend(ref merge.SecondFacet.Neighbors, merge.FirstFacet);
				MakeRidges(merge.FirstFacet);
			}
		}
	}

	public static void MayDropNeighbor(Facet facet)
	{
		Ridge? ridge;
		int nextRidgeIndex;
		double degenerateAngle = DegenerateAngle;
		Facet? neighbor;
		int nextNeighborIndex;

		State.VisitId++;
		ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			ridge.Top.VisitId = State.VisitId;
			ridge.Bottom.VisitId = State.VisitId;
		}
		neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			if (neighbor.VisitId != State.VisitId)
			{
				SetDelete(facet.Neighbors, neighbor);
				nextNeighborIndex--;
				SetDelete(neighbor.Neighbors, facet);
				if (SetSize(neighbor.Neighbors) < Dimension)
				{
					AppendMergeSet(neighbor, neighbor, MergeType.Degenerate, degenerateAngle);
				}
			}
		}
		if (SetSize(facet.Neighbors) < Dimension)
		{
			AppendMergeSet(facet, facet, MergeType.Degenerate, degenerateAngle);
		}
	}

	public static int MergeDegenerateRedundant()
	{
		int size;
		Merge? merge;
		Facet? bestNeighbor, mergedFacet, targetFacet;
		double distance = 0, minDistance = 0, maxDistance = 0;
		Vertex? vertex;
		int nextVertexIndex;
		int mergeCount = 0;
		MergeType mergeType;

		while ((merge = (Merge?)SetDeleteLast(State.DegenerateMergeSet)) != null)
		{
			mergedFacet = merge.FirstFacet;
			targetFacet = merge.SecondFacet;
			mergeType = merge.Type;
			if (mergedFacet.Visible)
				continue;
			mergedFacet.Degenerate = false;
			mergedFacet.Redundant = false;
			if (mergeType == MergeType.Redundant)
			{
				while (targetFacet.Visible)
				{
					if (targetFacet.Link.Replacement == null)
					{
						PhysicsLog.Message($"qhull internal error (qh_merge_degenredunant): f{mergedFacet.Id} redundant but f{targetFacet.Id} has no replacement\n");
						ErrorExit(QhullError.Internal);
					}
					targetFacet = targetFacet.Link.Replacement;
				}
				if (mergedFacet == targetFacet)
				{
					CheckDegenerateRedundantFacet(mergedFacet);
					continue;
				}
				MergeFacet(mergedFacet, targetFacet, null, null, mergeApex: false);
				mergeCount++;
			}
			else
			{
				if ((size = SetSize(mergedFacet.Neighbors)) == 0)
				{
					MarkForDeletion(mergedFacet, null);
					vertex = null; if (mergedFacet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)mergedFacet.Vertices.Elements[nextVertexIndex++].Value) != null;)
					{
						SetDelete(vertex.Neighbors, mergedFacet);
						if (SetFirst(vertex.RequiredNeighbors) == null)
						{
							vertex.Deleted = true;
							SetAppend(ref State.DeletedVertices, vertex);
						}
					}
					mergeCount++;
				}
				else if (size < Dimension)
				{
					bestNeighbor = FindBestNeighbor(mergedFacet, ref distance, ref minDistance, ref maxDistance);
					MergeFacet(mergedFacet, bestNeighbor, minDistance, maxDistance, mergeApex: false);
					mergeCount++;
				}
			}
		}
		return mergeCount;
	}

	public static void MergeNonConvex(Facet firstFacet, Facet secondFacet)
	{
		Facet? bestFacet, firstNeighbor, secondNeighbor;
		double firstDistance = 0, secondDistance = 0, firstMinDistance = 0, secondMinDistance = 0, firstMaxDistance = 0, secondMaxDistance = 0;

		if (!firstFacet.NewFacet)
		{
			bestFacet = secondFacet;
			secondFacet = firstFacet;
			firstFacet = bestFacet;
		}
		else
			bestFacet = firstFacet;
		firstNeighbor = FindBestNeighbor(bestFacet, ref firstDistance, ref firstMinDistance, ref firstMaxDistance);
		secondNeighbor = FindBestNeighbor(secondFacet, ref secondDistance, ref secondMinDistance, ref secondMaxDistance);
		if (firstDistance < secondDistance)
		{
			MergeFacet(bestFacet, firstNeighbor, firstMinDistance, firstMaxDistance, mergeApex: false);
		}
		else {
			MergeFacet(secondFacet, secondNeighbor, secondMinDistance, secondMaxDistance, mergeApex: false);
			firstDistance = secondDistance;
		}
	}

	public static void MergeCycle(Facet sameCycle, Facet newFacet)
	{
		Vertex? apex;

		if (!State.HasVertexNeighbors)
			ComputeVertexNeighbors();
		State.TotalMerges++;
		apex = (Vertex?)SetFirst(sameCycle.RequiredVertices);
		MakeRidges(newFacet);
		MergeCycleNeighbors(sameCycle, newFacet);
		MergeCycleRidges(sameCycle, newFacet);
		MergeCycleVertexNeighbors(sameCycle, newFacet);
		if ((Vertex?)SetFirst(newFacet.RequiredVertices) != apex)
			SetAddNth(ref newFacet.Vertices, 0, apex);
		if (!newFacet.NewFacet)
			AppendNewVertices(newFacet.Vertices);
		MergeCycleFacets(sameCycle, newFacet);
	}

	public static void MergeAllCycles(Facet? facetList, ref bool wasMerged)
	{
		Facet? facet, sameFacet, previousSame, horizon;
		Facet? sameCycle = null, nextFacet, nextSame;
		Vertex? apex, vertex;
		int nextVertexIndex;
		int cycleCount = 0, facetCount, mergeCount;

		for (facet = facetList; facet != null && (nextFacet = facet.Next) != null; facet = nextFacet)
		{
			if (facet.HasNormal)
				continue;
			if (!facet.MergeHorizon)
			{
				PhysicsLog.Message($"qh_mergecycle_all: f{facet.Id} without normal\n");
				ErrorExit(QhullError.Internal);
			}
			horizon = (Facet?)SetFirst(facet.RequiredNeighbors);
			if (facet.Link.SameCycle == facet)
			{
				apex = (Vertex?)SetFirst(facet.RequiredVertices);
				vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
				{
					if (vertex != apex)
						vertex.InDeletedRidge = true;
				}
				horizon!.Link.NewCycle = null;
				MergeFacet(facet, horizon, null, null, MergeApex);
			}
			else
			{
				sameCycle = facet;
				facetCount = 0;
				previousSame = facet;
				for (sameFacet = facet.Link.SameCycle; sameFacet != null;
					 sameFacet = (sameFacet == facet ? null : nextSame))
				{
					nextSame = sameFacet.Link.SameCycle;
					if (sameFacet.CycleDone || sameFacet.Visible)
						ReportInfiniteLoop();
					sameFacet.CycleDone = true;
					if (sameFacet.HasNormal)
					{
						previousSame.Link.SameCycle = sameFacet.Link.SameCycle;
						sameFacet.Link.SameCycle = null;
					}
					else
					{
						previousSame = sameFacet;
						facetCount++;
					}
				}
				while (nextFacet != null && nextFacet.CycleDone)
					nextFacet = nextFacet.Next;
				horizon!.Link.NewCycle = null;
				MergeCycle(sameCycle, horizon);
				mergeCount = (int)horizon.MergeCount + facetCount;
				if (mergeCount > MaxMergeCount)
					horizon.MergeCount = MaxMergeCount;
				else
					horizon.MergeCount = (uint)mergeCount;
			}
			cycleCount++;
		}
		if (cycleCount != 0)
			wasMerged = true;
	}

	public static void MergeCycleFacets(Facet sameCycle, Facet newFacet)
	{
		Facet? sameFacet, nextSame;

		RemoveFacet(newFacet);
		AppendFacet(newFacet);
		newFacet.NewFacet = true;
		newFacet.Simplicial = false;
		newFacet.NewMerge = true;

		for (sameFacet = sameCycle.Link.SameCycle; sameFacet != null; sameFacet = (sameFacet == sameCycle ? null : nextSame))
		{
			nextSame = sameFacet.Link.SameCycle;
			MarkForDeletion(sameFacet, newFacet);
		}
		if (newFacet.HasCenter
			&& SetSize(newFacet.Vertices) <= Dimension + MaxNewCentrumExtraVertices)
		{
			newFacet.ClearCenter();
		}
	}

	public static void MergeCycleNeighbors(Facet sameCycle, Facet newFacet)
	{
		Facet? sameFacet, neighbor;
		int nextNeighborIndex;
		uint sameVisitId;
		Ridge? ridge;
		int nextRidgeIndex;

		sameVisitId = ++State.VisitId;
		for (sameFacet = sameCycle.Link.SameCycle; sameFacet != null; sameFacet = (sameFacet == sameCycle ? null : sameFacet.Link.SameCycle))
		{
			if (sameFacet.VisitId == sameVisitId || sameFacet.Visible)
				ReportInfiniteLoop();
			sameFacet.VisitId = sameVisitId;
		}
		newFacet.VisitId = ++State.VisitId;
		neighbor = null; if (newFacet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)newFacet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			if (neighbor.VisitId == sameVisitId)
			{
				newFacet.Neighbors.Elements[nextNeighborIndex - 1].Value = null;
			}
			else
				neighbor.VisitId = State.VisitId;
		}
		SetCompact(newFacet.Neighbors);

		for (sameFacet = sameCycle.Link.SameCycle; sameFacet != null; sameFacet = (sameFacet == sameCycle ? null : sameFacet.Link.SameCycle))
		{
			neighbor = null; if (sameFacet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)sameFacet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
			{
				if (neighbor.VisitId == sameVisitId)
					continue;
				if (neighbor.Simplicial)
				{
					if (neighbor.VisitId != State.VisitId)
					{
						SetAppend(ref newFacet.Neighbors, neighbor);
						SetReplace(neighbor.RequiredNeighbors, sameFacet, newFacet);
						neighbor.VisitId = State.VisitId;
						ridge = null; if (neighbor.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)neighbor.Ridges.Elements[nextRidgeIndex++].Value) != null;)
						{
							if (ridge.Top == sameFacet)
							{
								ridge.Top = newFacet;
								break;
							}
							else if (ridge.Bottom == sameFacet)
							{
								ridge.Bottom = newFacet;
								break;
							}
						}
					}
					else
					{
						MakeRidges(neighbor);
						SetDelete(neighbor.Neighbors, sameFacet);
					}
				}
				else
				{
					SetDelete(neighbor.Neighbors, sameFacet);
					if (neighbor.VisitId != State.VisitId)
					{
						SetAppend(ref neighbor.Neighbors, newFacet);
						SetAppend(ref newFacet.Neighbors, neighbor);
						neighbor.VisitId = State.VisitId;
					}
				}
			}
		}
	}

	public static void MergeCycleRidges(Facet sameCycle, Facet newFacet)
	{
		Facet? sameFacet, neighbor = null;
		int neighborIndex, neighborCount;
		uint sameVisitId;
		Ridge? ridge;
		int nextRidgeIndex;
		bool topOrient;

		sameVisitId = State.VisitId - 1;
		ridge = null; if (newFacet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)newFacet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			neighbor = OtherFacet(ridge, newFacet);
			if (neighbor!.VisitId == sameVisitId)
				newFacet.Ridges.Elements[nextRidgeIndex - 1].Value = null;
		}
		SetCompact(newFacet.Ridges);

		for (sameFacet = sameCycle.Link.SameCycle; sameFacet != null; sameFacet = (sameFacet == sameCycle ? null : sameFacet.Link.SameCycle))
		{
			ridge = null; if (sameFacet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)sameFacet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
			{
				if (ridge.Top == sameFacet)
				{
					ridge.Top = newFacet;
					neighbor = ridge.Bottom;
				}
				else if (ridge.Bottom == sameFacet)
				{
					ridge.Bottom = newFacet;
					neighbor = ridge.Top;
				}
				else if (ridge.Top == newFacet || ridge.Bottom == newFacet)
				{
					SetAppend(ref newFacet.Ridges, ridge);
					continue;
				}
				else
				{
					PhysicsLog.Message($"qhull internal error (qh_mergecycle_ridges): bad ridge r{ridge.Id}\n");
					ErrorExit(QhullError.Internal);
				}
				if (neighbor == newFacet)
				{
					SetFree(ref ridge.Vertices);
				}
				else if (neighbor!.VisitId == sameVisitId)
				{
					SetDelete(neighbor.Ridges, ridge);
					SetFree(ref ridge.Vertices);
				}
				else
				{
					SetAppend(ref newFacet.Ridges, ridge);
				}
			}
			if (sameFacet.Ridges != null)
				SetTruncate(sameFacet.Ridges, 0);
			if (!sameFacet.Simplicial)
				continue;
			neighbor = null; if (sameFacet.Neighbors != null) for (neighborIndex = 0, neighbor = (Facet?)sameFacet.Neighbors.Elements[0].Value,
				neighborCount = SetSize(sameFacet.Neighbors); neighborIndex < neighborCount; neighbor = (Facet?)sameFacet.Neighbors.Elements[++neighborIndex].Value)
			{
				if (neighbor!.VisitId != sameVisitId && neighbor.Simplicial)
				{
					topOrient = sameFacet.TopOrient ^ ((neighborIndex & 0x1) != 0);
					ridge = NewRidge(topOrient ? newFacet : neighbor, topOrient ? neighbor : newFacet);
					ridge.Vertices = NewSetDeleteNthSorted(sameFacet.RequiredVertices, Dimension,
											  neighborIndex, 0);
					SetAppend(ref newFacet.Ridges, ridge);
					SetAppend(ref neighbor.Ridges, ridge);
				}
			}
		}
	}

	public static void MergeCycleVertexNeighbors(Facet sameCycle, Facet newFacet)
	{
		Facet? neighbor;
		int nextNeighborIndex;
		uint mergeVisitId;
		Vertex? vertex, apex;
		int nextVertexIndex;
		QhullSet? vertices;

		mergeVisitId = State.VisitId - 1;
		newFacet.VisitId = mergeVisitId;
		vertices = GetBaseVertices(sameCycle);
		apex = (Vertex?)SetFirst(sameCycle.RequiredVertices);
		SetAppend(ref vertices, apex);
		vertex = null; if (vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			vertex.InDeletedRidge = true;
			neighbor = null; if (vertex.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)vertex.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
			{
				if (neighbor.VisitId == mergeVisitId)
					vertex.Neighbors.Elements[nextNeighborIndex - 1].Value = null;
			}
			SetCompact(vertex.Neighbors);
			SetAppend(ref vertex.Neighbors, newFacet);
			if (SetSecond(vertex.RequiredNeighbors) == null)
			{
				SetDeleteSorted(newFacet.Vertices, vertex);
				vertex.Deleted = true;
				SetAppend(ref State.DeletedVertices, vertex);
			}
		}
		SetTemporaryFree(ref vertices);
	}

	public static void MergeFacet(Facet mergedFacet, Facet? targetFacet, double? optionalMinDistance, double? optionalMaxDistance, bool mergeApex)
	{
		Vertex? vertex;
		int nextVertexIndex;
		int mergeCount;

		State.TotalMerges++;
		if (mergedFacet == targetFacet || mergedFacet.Visible || targetFacet!.Visible)
		{
			PhysicsLog.Message($"qhull internal error (qh_mergefacet): either f{mergedFacet.Id} and f{targetFacet!.Id} are the same or one is a visible facet\n");
			ErrorExit(QhullError.Internal);
		}
		if (State.FacetCount - State.VisibleCount <= Dimension + 1)
		{
			PhysicsLog.Message($"\nqhull precision error: Only {Dimension + 1} facets remain.  Can not merge another\npair.  The convexity constraints may be too strong.  Reduce the\nmagnitude of 'Cn' or increase the magnitude of 'An'.  For example,\ntry 'C-0.001' instead of 'C-0.1' or 'A-0.999' instead of 'A-0.9'.\n");
			ErrorExit(QhullError.Input);
		}
		if (!State.HasVertexNeighbors)
			ComputeVertexNeighbors();
		MakeRidges(mergedFacet);
		MakeRidges(targetFacet);
		if (optionalMinDistance is double minDistance && optionalMaxDistance is double maxDistance)
		{
			if (State.MaxOutside < maxDistance) State.MaxOutside = maxDistance;
			if (State.MaxVertexDistance < maxDistance) State.MaxVertexDistance = maxDistance;
			if (targetFacet.MaxOutside < maxDistance) targetFacet.MaxOutside = maxDistance;
			if (State.MinVertexDistance > minDistance) State.MinVertexDistance = minDistance;
			if (!targetFacet.KeepCentrum
			&& (maxDistance > State.WideFacetSize || minDistance < -State.WideFacetSize))
			{
				targetFacet.KeepCentrum = true;
			}
		}
		mergeCount = (int)mergedFacet.MergeCount + (int)targetFacet.MergeCount + 1;
		if (mergeCount >= MaxMergeCount)
			targetFacet.MergeCount = MaxMergeCount;
		else
			targetFacet.MergeCount = (uint)mergeCount;
		targetFacet.NewMerge = true;
		targetFacet.DuplicateRidge = false;
		UpdateTested(mergedFacet, targetFacet);
		if (SetSize(mergedFacet.Vertices) == Dimension)
			MergeSimplex(mergedFacet, targetFacet, mergeApex);
		else
		{
			State.VertexVisitId++;
			vertex = null; if (targetFacet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)targetFacet.Vertices.Elements[nextVertexIndex++].Value) != null;)
				vertex.VisitId = State.VertexVisitId;
			MergeNeighbors(mergedFacet, targetFacet);
			MergeVertices(mergedFacet.Vertices, ref targetFacet.Vertices);
			MergeRidges(mergedFacet, targetFacet);
			MergeVertexNeighbors(mergedFacet, targetFacet);
			if (!targetFacet.NewFacet)
				AppendNewVertices(targetFacet.Vertices);
		}
		if (!mergeApex)
			CheckDegenerateRedundantNeighbors(targetFacet, mergedFacet);
		MarkForDeletion(mergedFacet, targetFacet);
		RemoveFacet(targetFacet);
		AppendFacet(targetFacet);
		targetFacet.NewFacet = true;
		targetFacet.Tested = false;
	}

	public static void MergeNeighbors(Facet mergedFacet, Facet targetFacet)
	{
		Facet? neighbor;
		int nextNeighborIndex;

		State.VisitId++;
		neighbor = null; if (targetFacet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)targetFacet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			neighbor.VisitId = State.VisitId;
		}
		neighbor = null; if (mergedFacet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)mergedFacet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			if (neighbor.VisitId == State.VisitId)
			{
				if (neighbor.Simplicial)
					MakeRidges(neighbor);
				if ((Facet?)SetFirst(neighbor.RequiredNeighbors) != mergedFacet)
					SetDelete(neighbor.Neighbors, mergedFacet);
				else
				{
					SetDelete(neighbor.Neighbors, targetFacet);
					SetReplace(neighbor.RequiredNeighbors, mergedFacet, targetFacet);
				}
			}
			else if (neighbor != targetFacet)
			{
				SetAppend(ref targetFacet.Neighbors, neighbor);
				SetReplace(neighbor.RequiredNeighbors, mergedFacet, targetFacet);
			}
		}
		SetDelete(mergedFacet.Neighbors, targetFacet);
		SetDelete(targetFacet.Neighbors, mergedFacet);
	}

	public static void MergeRidges(Facet mergedFacet, Facet targetFacet)
	{
		Ridge? ridge;
		int nextRidgeIndex;
		Vertex? vertex;
		int nextVertexIndex;

		ridge = null; if (targetFacet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)targetFacet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			if ((ridge.Top == mergedFacet) || (ridge.Bottom == mergedFacet))
			{
				vertex = null; if (ridge.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)ridge.Vertices.Elements[nextVertexIndex++].Value) != null;)
					vertex.InDeletedRidge = true;
				DeleteRidge(ridge);
				nextRidgeIndex--;
			}
		}
		ridge = null; if (mergedFacet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)mergedFacet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			if (ridge.Top == mergedFacet)
				ridge.Top = targetFacet;
			else
				ridge.Bottom = targetFacet;
			SetAppend(ref targetFacet.Ridges, ridge);
		}
	}

	public static void MergeSimplex(Facet mergedFacet, Facet targetFacet, bool mergeApex)
	{
		Vertex? vertex, apex;
		int nextVertexIndex;
		Ridge? ridge;
		int nextRidgeIndex;
		bool isSubset = false;
		int vertexIndex = -1, vertexCount;
		Facet? neighbor, otherFacet;
		int nextNeighborIndex;

		if (mergeApex)
		{
			if (!targetFacet.NewFacet)
				AppendNewVertices(targetFacet.Vertices);
			apex = (Vertex?)SetFirst(mergedFacet.RequiredVertices);
			if ((Vertex?)SetFirst(targetFacet.RequiredVertices) != apex)
				SetAddNth(ref targetFacet.Vertices, 0, apex);
			else
				isSubset = true;
		}
		else
		{
			vertex = null; if (mergedFacet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)mergedFacet.Vertices.Elements[nextVertexIndex++].Value) != null;)
				vertex.Seen = false;
			ridge = null; if (mergedFacet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)mergedFacet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
			{
				if (OtherFacet(ridge, mergedFacet) == targetFacet)
				{
					vertex = null; if (ridge.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)ridge.Vertices.Elements[nextVertexIndex++].Value) != null;)
					{
						vertex.Seen = true;
						vertex.InDeletedRidge = true;
					}
					break;
				}
			}
			vertex = null; if (mergedFacet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)mergedFacet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			{
				if (!vertex.Seen)
					break;
			}
			apex = vertex;
			vertex = null; if (targetFacet.Vertices != null) for (vertexIndex = 0, vertex = (Vertex?)targetFacet.Vertices.Elements[0].Value,
				vertexCount = SetSize(targetFacet.Vertices); vertexIndex < vertexCount; vertex = (Vertex?)targetFacet.Vertices.Elements[++vertexIndex].Value)
			{
				if (vertex!.Id < apex!.Id)
				{
					break;
				}
				else if (vertex.Id == apex.Id)
				{
					isSubset = true;
					break;
				}
			}
			if (!isSubset)
				SetAddNth(ref targetFacet.Vertices, vertexIndex, apex);
			if (!targetFacet.NewFacet)
				AppendNewVertices(targetFacet.Vertices);
			else if (!apex!.OnNewList)
			{
				RemoveVertex(apex);
				AppendVertex(apex);
			}
		}
		vertex = null; if (mergedFacet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)mergedFacet.Vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if (vertex == apex && !isSubset)
				SetReplace(vertex.RequiredNeighbors, mergedFacet, targetFacet);
			else
			{
				SetDelete(vertex.Neighbors, mergedFacet);
				if (SetSecond(vertex.RequiredNeighbors) == null)
					DeleteMergedVertex(vertex, targetFacet);
			}
		}
		State.VisitId++;
		neighbor = null; if (targetFacet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)targetFacet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
			neighbor.VisitId = State.VisitId;
		ridge = null; if (mergedFacet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)mergedFacet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			otherFacet = OtherFacet(ridge, mergedFacet);
			if (otherFacet == targetFacet)
			{
				SetDelete(targetFacet.Ridges, ridge);
				SetFree(ref ridge.Vertices);
				SetDelete(targetFacet.Neighbors, mergedFacet);
			}
			else
			{
				SetAppend(ref targetFacet.Ridges, ridge);
				if (otherFacet!.VisitId != State.VisitId)
				{
					SetAppend(ref targetFacet.Neighbors, otherFacet);
					SetReplace(otherFacet.RequiredNeighbors, mergedFacet, targetFacet);
					otherFacet.VisitId = State.VisitId;
				}
				else
				{
					if (otherFacet.Simplicial)
						MakeRidges(otherFacet);
					if ((Facet?)SetFirst(otherFacet.RequiredNeighbors) != mergedFacet)
						SetDelete(otherFacet.Neighbors, mergedFacet);
					else
					{
						SetDelete(otherFacet.Neighbors, targetFacet);
						SetReplace(otherFacet.RequiredNeighbors, mergedFacet, targetFacet);
					}
				}
				if (ridge.Top == mergedFacet)
					ridge.Top = targetFacet;
				else
					ridge.Bottom = targetFacet;
			}
		}
		mergedFacet.RequiredRidges.Elements[0].Value = null;
	}

	public static void DeleteMergedVertex(Vertex vertex, Facet targetFacet)
	{
		SetDeleteSorted(targetFacet.Vertices, vertex);
		vertex.Deleted = true;
		SetAppend(ref State.DeletedVertices, vertex);
	}

	public static void MergeVertexNeighbors(Facet mergedFacet, Facet targetFacet)
	{
		Vertex? vertex;
		int nextVertexIndex;

		vertex = null; if (mergedFacet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)mergedFacet.Vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if (vertex.VisitId != State.VertexVisitId)
				SetReplace(vertex.RequiredNeighbors, mergedFacet, targetFacet);
			else
			{
				SetDelete(vertex.Neighbors, mergedFacet);
				if (SetSecond(vertex.RequiredNeighbors) == null)
					DeleteMergedVertex(vertex, targetFacet);
			}
		}
	}

	public static void MergeVertices(QhullSet? mergedVertices, ref QhullSet? targetVertices)
	{
		int newSize = SetSize(mergedVertices) + SetSize(targetVertices) - Dimension + 1;
		QhullSet? combinedVertices;
		Vertex? vertex;
		int nextVertexIndex;
		QhullSet targetSet = targetVertices!; int targetIndex = 0;

		combinedVertices = SetTemporary(newSize);
		vertex = null; if (mergedVertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)mergedVertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if (targetSet.Elements[targetIndex].Value == null || vertex.Id > ((Vertex)targetSet.Elements[targetIndex].Value!).Id)
				SetAppend(ref combinedVertices, vertex);
			else
			{
				while (targetSet.Elements[targetIndex].Value != null && ((Vertex)targetSet.Elements[targetIndex].Value!).Id > vertex.Id)
					SetAppend(ref combinedVertices, targetSet.Elements[targetIndex++].Value);
				if (targetSet.Elements[targetIndex].Value == null || ((Vertex)targetSet.Elements[targetIndex].Value!).Id < vertex.Id)
					SetAppend(ref combinedVertices, vertex);
				else
					SetAppend(ref combinedVertices, targetSet.Elements[targetIndex++].Value);
			}
		}
		while (targetSet.Elements[targetIndex].Value != null)
			SetAppend(ref combinedVertices, targetSet.Elements[targetIndex++].Value);
		if (newSize < SetSize(combinedVertices))
		{
			PhysicsLog.Message("qhull internal error (qh_mergevertices): facets did not share a ridge\n");
			ErrorExit(QhullError.Internal);
		}
		SetFree(ref targetVertices);
		targetVertices = combinedVertices;
		SetTemporaryPop();
	}

	public static void AppendNewVertices(QhullSet? vertices)
	{
		Vertex? vertex;
		int nextVertexIndex;

		vertex = null; if (vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if (!vertex.OnNewList)
			{
				RemoveVertex(vertex);
				AppendVertex(vertex);
			}
		}
	}

	public static bool ReduceVertices()
	{
		bool mergedDegenerateRedundant = false;
		Facet? newFacet;
		Vertex? vertex;
		int nextVertexIndex;

		if (MergeDegenerateRedundant() != 0)
			mergedDegenerateRedundant = true;
		for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
		{
			if (newFacet.NewMerge)
			{
				RemoveExtraVertices(newFacet);
			}
		}
		for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
		{
			if (newFacet.NewMerge)
			{
				newFacet.NewMerge = false;
				vertex = null; if (newFacet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)newFacet.Vertices.Elements[nextVertexIndex++].Value) != null;)
				{
					if (vertex.InDeletedRidge)
					{
						if (RenameSharedVertex(vertex, newFacet) != null)
						{
							nextVertexIndex--;
						}
					}
				}
			}
		}
		for (vertex = State.NewVertexList; vertex != null && vertex.Next != null; vertex = vertex.Next)
		{
			if (vertex.InDeletedRidge && !vertex.Deleted)
			{
				vertex.InDeletedRidge = false;
			}
		}
		return mergedDegenerateRedundant;
	}

	public static bool RemoveExtraVertices(Facet facet)
	{
		Ridge? ridge;
		int nextRidgeIndex;
		Vertex? vertex;
		int nextVertexIndex;
		bool foundExtra = false;

		vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			vertex.Seen = false;
		ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			vertex = null; if (ridge.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)ridge.Vertices.Elements[nextVertexIndex++].Value) != null;)
				vertex.Seen = true;
		}
		vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if (!vertex.Seen)
			{
				foundExtra = true;
				SetDeleteSorted(facet.Vertices, vertex);
				SetDelete(vertex.Neighbors, facet);
				if (SetSize(vertex.Neighbors) == 0)
				{
					vertex.Deleted = true;
					SetAppend(ref State.DeletedVertices, vertex);
				}
				nextVertexIndex--;
			}
		}
		return foundExtra;
	}

	public static Vertex? RenameSharedVertex(Vertex vertex, Facet facet)
	{
		Facet? sharingNeighbor = null;
		QhullSet? vertices, ridges;
		Vertex? newVertex;

		if (SetSize(vertex.Neighbors) == 2)
		{
			sharingNeighbor = (Facet?)SetFirst(vertex.RequiredNeighbors);
			if (sharingNeighbor == facet)
				sharingNeighbor = (Facet?)SetSecond(vertex.RequiredNeighbors);
		}
		else return null;
		ridges = SetTemporary(State.TemporarySetSize);
		sharingNeighbor!.VisitId = ++State.VisitId;
		AddVertexRidgesOfFacet(vertex, facet, ref ridges);
		vertices = IntersectVertices(facet.Vertices, sharingNeighbor.Vertices);
		SetDelete(vertices, vertex);
		SetTemporaryPush(vertices);
		if ((newVertex = FindNewVertex(vertex, vertices, ridges)) != null)
			RenameVertex(vertex, newVertex, ridges, facet, sharingNeighbor);
		SetTemporaryFree(ref vertices);
		SetTemporaryFree(ref ridges);
		return newVertex;
	}

	public static void RenameRidgeVertex(Ridge ridge, Vertex oldVertex, Vertex newVertex)
	{
		int insertIndex = 0, oldIndex;
		Facet oldTop;
		Vertex? vertex;
		int nextVertexIndex;

		oldIndex = SetIndexOf(ridge.Vertices, oldVertex);
		SetDeleteNthSorted(ridge.RequiredVertices, oldIndex);
		vertex = null; if (ridge.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)ridge.Vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if (vertex == newVertex)
			{
				if (ridge.NonConvex)
					CopyNonConvex(ridge);
				DeleteRidge(ridge);
				return;
			}
			if (vertex.Id < newVertex.Id)
				break;
			insertIndex++;
		}
		SetAddNth(ref ridge.Vertices, insertIndex, newVertex);
		if ((Math.Abs(oldIndex - insertIndex) % 2) != 0)
		{
			oldTop = ridge.Top;
			ridge.Top = ridge.Bottom;
			ridge.Bottom = oldTop;
		}
	}

	public static void RenameVertex(Vertex oldVertex, Vertex newVertex, QhullSet? ridges, Facet? oldFacet, Facet sharingNeighbor)
	{
		Facet? neighbor;
		int nextNeighborIndex;
		Ridge? ridge;
		int nextRidgeIndex;
		ridge = null; if (ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)ridges.Elements[nextRidgeIndex++].Value) != null;)
			RenameRidgeVertex(ridge, oldVertex, newVertex);
		if (oldFacet == null)
		{
			neighbor = null; if (oldVertex.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)oldVertex.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
			{
				MayDropNeighbor(neighbor);
				SetDeleteSorted(neighbor.Vertices, oldVertex);
				if (RemoveExtraVertices(neighbor))
					nextNeighborIndex--;
			}
			if (!oldVertex.Deleted)
			{
				oldVertex.Deleted = true;
				SetAppend(ref State.DeletedVertices, oldVertex);
			}
		}
		else if (SetSize(oldVertex.Neighbors) == 2)
		{
			neighbor = null; if (oldVertex.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)oldVertex.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
				SetDeleteSorted(neighbor.Vertices, oldVertex);
			oldVertex.Deleted = true;
			SetAppend(ref State.DeletedVertices, oldVertex);
		}
		else
		{
			SetDeleteSorted(oldFacet.Vertices, oldVertex);
			SetDelete(oldVertex.Neighbors, oldFacet);
			RemoveExtraVertices(sharingNeighbor);
		}
	}

	public static bool TestAppendMerge(Facet facet, Facet neighbor)
	{
		double centrumDistance = 0, neighborCentrumDistance = -RealMax, angle = -RealMax;
		bool isConcave = false, isCoplanar = false, hasAngle = false;

		if (State.MaxCosine < RealMax / 2)
		{
			angle = GetAngle(facet.Normal, neighbor.Normal);
			if (angle > State.MaxCosine)
			{
				AppendMergeSet(facet, neighbor, MergeType.AngleCoplanar, angle);
				return true;
			}
			else
				hasAngle = true;
		}
		if (!facet.HasCenter)
			facet.Center = GetCentrum(facet);
		DistanceToPlane(facet.Center, neighbor, ref centrumDistance);
		if (centrumDistance > State.CentrumRadius)
			isConcave = true;
		else
		{
			if (centrumDistance > -State.CentrumRadius)
				isCoplanar = true;
			if (!neighbor.HasCenter)
				neighbor.Center = GetCentrum(neighbor);
			DistanceToPlane(neighbor.Center, facet, ref neighborCentrumDistance);
			if (neighborCentrumDistance > State.CentrumRadius)
				isConcave = true;
			else if (!isCoplanar && neighborCentrumDistance > -State.CentrumRadius)
				isCoplanar = true;
		}
		if (!isConcave && (!isCoplanar))
			return false;
		if (!hasAngle)
		{
			angle = GetAngle(facet.Normal, neighbor.Normal);
		}
		if (isConcave)
		{
			angle += ConcaveAngleOffset + 0.5;
			AppendMergeSet(facet, neighbor, MergeType.Concave, angle);
		}
		else
		{
			AppendMergeSet(facet, neighbor, MergeType.Coplanar, angle);
		}
		return true;
	}

	public static void UpdateTested(Facet mergedFacet, Facet targetFacet)
	{
		Ridge? ridge;
		int nextRidgeIndex;
		int size;

		targetFacet.Tested = false;
		ridge = null; if (mergedFacet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)mergedFacet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
			ridge.Tested = false;
		if (!targetFacet.HasCenter)
			return;
		size = SetSize(targetFacet.Vertices);
		if (!targetFacet.KeepCentrum)
		{
			if (size > Dimension + MaxNewCentrumExtraVertices)
			{
				targetFacet.KeepCentrum = true;
			}
		}
		else if (size <= Dimension + MaxNewCentrumExtraVertices)
		{
			if (size == Dimension)
				targetFacet.KeepCentrum = false;
		}
		if (!targetFacet.KeepCentrum)
		{
			targetFacet.ClearCenter();
			ridge = null; if (targetFacet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)targetFacet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
				ridge.Tested = false;
		}
	}

	public static QhullSet? GetVertexRidges(Vertex vertex)
	{
		Facet? neighbor;
		int nextNeighborIndex;
		QhullSet? ridges = SetTemporary(State.TemporarySetSize);

		State.VisitId++;
		neighbor = null; if (vertex.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)vertex.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
			neighbor.VisitId = State.VisitId;
		neighbor = null; if (vertex.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)vertex.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			if (vertex.Neighbors.Elements[nextNeighborIndex].Value != null)
				AddVertexRidgesOfFacet(vertex, neighbor, ref ridges);
		}
		return ridges;
	}

	public static void AddVertexRidgesOfFacet(Vertex vertex, Facet facet, ref QhullSet? ridges)
	{
		Ridge? ridge;
		int nextRidgeIndex;
		Facet? neighbor;

		ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			neighbor = OtherFacet(ridge, facet);
			if (neighbor!.VisitId == State.VisitId
			&& SetContains(ridge.Vertices, vertex))
				SetAppend(ref ridges, ridge);
		}
		facet.VisitId = State.VisitId - 1;
	}

	public static void MarkForDeletion(Facet facet, Facet? replacement)
	{
		RemoveFacet(facet);
		PrependFacet(facet, ref State.VisibleList);
		State.VisibleCount++;
		facet.Visible = true;
		facet.Link.Replacement = replacement;
	}

	public static void ComputeHull()
	{
		if (State.JoggleMax < RealMax / 2)
			BuildWithJoggledInput();
		else
		{
			InitializeBuild();
			BuildHull();
		}
		if (!(State.CheckZeroAlwaysSucceeds && !State.WasCoplanar))
		{
			CheckMaxOutside();
		}
		if (!State.MaxOutsideDone)
			RemoveNearInsidePoints();
		if (SetSize(MemoryAllocator.TemporaryStack) != 0)
		{
			PhysicsLog.Message($"qhull internal error (qh_qhull): temporary sets not empty ({SetSize(MemoryAllocator.TemporaryStack)})\n");
			ErrorExit(QhullError.Internal);
		}
	}

	public static void AddPoint(double[] furthest, Facet? facet)
	{
		Facet? newFacet;

		State.MaxOutsideDone = false;
		if (GetPointId(furthest) == UnknownPointId)
			SetAppend(ref State.OtherPoints, PointAsElement(furthest));
		if (facet == null)
		{
			PhysicsLog.Message("qh_addpoint: NULL facet.  Use qh_findbestfacet\n");
			ErrorExit(QhullError.Internal);
		}
		WrapVisitIds();
		FindHorizon(furthest, facet);
		MakeNewFacets(furthest);
		MakeNewPlanes();
		MatchNewFacets();
		UpdateVertices();
		Premerge(State.PremergeCentrum, RealMax);
		if (State.TotalMerges > UseFindBestNewMerges)
			State.UseFindBestNew = true;
		else
		{
			for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
			{
				if (!newFacet.Simplicial)
				{
					State.UseFindBestNew = true;
					break;
				}
			}
		}
		PartitionVisible();
		State.UseFindBestNew = false;
		State.NewFacetsNotSharp = false;
		DeleteVisibleFacets();
		State.HasNewFacets = false;
		ResetLists();
	}

	public static void BuildWithJoggledInput()
	{
		FreeBuild(true);
		JoggleInput();
		InitializeBuild();
		BuildHull();
	}

	public static void BuildHull()
	{
		Facet? facet = null;
		double[]? furthest;
		Vertex? vertex;

		for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet.Visible || facet.NewFacet)
			{
				PhysicsLog.Message($"qhull internal error (qh_buildhull): visible or new facet f{facet.Id} in facet list\n");
				ErrorExit(QhullError.Internal);
			}
		}
		for (vertex = State.VertexList; vertex != null && vertex.Next != null; vertex = vertex.Next)
		{
			if (vertex.OnNewList)
			{
				PhysicsLog.Message($"qhull internal error (qh_buildhull): new vertex f{vertex.Id} in vertex list\n");
				ErrorExit(QhullError.Internal);
			}
		}
		State.NextFacetToProcess = State.FacetList;
		while ((furthest = NextFurthest(ref facet)) != null)
		{
			State.OutsideCount--;
			AddPoint(furthest, facet);
		}
		if (State.NarrowHull)
			MoveOutsideToCoplanar();
		if (State.OutsideCount != 0 && furthest == null)
		{
			PhysicsLog.Message($"qhull internal error (qh_buildhull): {State.OutsideCount} outside points were never processed.\n");
			ErrorExit(QhullError.Internal);
		}
	}

	public static void WrapVisitIds()
	{
		Facet? facet;
		Vertex? vertex;

		if (State.VisitId > (uint)int.MaxValue)
		{
			State.VisitId = 0;
			for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
				facet.VisitId = State.VisitId;
		}
		if (State.VertexVisitId > (uint)int.MaxValue)
		{
			State.VertexVisitId = 0;
			for (vertex = State.VertexList; vertex != null && vertex.Next != null; vertex = vertex.Next)
				vertex.VisitId = State.VertexVisitId;
		}
	}

	public static void FindHorizon(double[] point, Facet? facet)
	{
		Facet? neighbor, visible;
		int nextNeighborIndex;
		int horizonCount = 0;
		double distance = 0;

		RemoveFacet(facet);
		AppendFacet(facet);
		State.VisibleCount = 1;
		State.VisibleList = facet;
		Debug.Assert(facet != null);
		facet.Visible = true;
		facet.Link.Replacement = null;
		State.VisitId++;
		for (visible = State.VisibleList; visible != null && visible.Visible; visible = visible.Next)
		{
			visible.VisitId = State.VisitId;
			neighbor = null; if (visible.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)visible.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
			{
				if (neighbor.VisitId == State.VisitId)
					continue;
				neighbor.VisitId = State.VisitId;
				DistanceToPlane(point, neighbor, ref distance);
				if (distance > State.MinVisible)
				{
					RemoveFacet(neighbor);
					AppendFacet(neighbor);
					neighbor.Visible = true;
					neighbor.Link.Replacement = null;
					State.VisibleCount++;
				}
				else
				{
					if (distance > -State.MaxCoplanar)
					{
						neighbor.Coplanar = true;
						if (distance > 0)
						{
							if (State.MaxOutside < distance) State.MaxOutside = distance;
							if (State.MaxVertexDistance < distance) State.MaxVertexDistance = distance;
							if (neighbor.MaxOutside < distance) neighbor.MaxOutside = distance;
						}
						else
							if (State.MinVertexDistance > distance) State.MinVertexDistance = distance;
					}
					else
						neighbor.Coplanar = false;
					horizonCount++;
				}
			}
		}
		if (horizonCount == 0)
		{
			ErrorExit(QhullError.Precision);
		}
	}

	public static double[]? NextFurthest(ref Facet? visible)
	{
		Facet? facet;
		int size;
		double distance;

		while ((facet = State.NextFacetToProcess) != State.FacetTail)
		{
			if (facet!.OutsideSet == null)
			{
				State.NextFacetToProcess = facet.Next;
				continue;
			}
			size = SetSizeUnchecked(facet.OutsideSet);
			if (size == 0)
			{
				SetFree(ref facet.OutsideSet);
				State.NextFacetToProcess = facet.Next;
				continue;
			}
			if (State.NarrowHull)
			{
				if (facet.NotFurthest)
					MoveFurthestOutsideLast(facet);
				distance = facet.FurthestDistance;
				if (distance < State.MinOutside)
				{
					State.NextFacetToProcess = facet.Next;
					continue;
				}
			}
			visible = facet;
			return (ElementAsPoint(SetDeleteLast(facet.OutsideSet)));
		}
		return null;
	}

	public static void PartitionAll(QhullSet? vertices, double[][] points, int pointCount)
	{
		QhullSet? pointSet;
		Vertex? vertex;
		int nextVertexIndex;
		double[]? point, bestPoint;
		int nextPointIndex;
		int size, pointSetIndex, pointSetSize, keptCount, remainingFacets, inputIndex, id;
		Facet? facet;
		double bestDistance = -RealMax, distance = 0, outsideDistance;

		pointSet = SetTemporary(pointCount);
		State.OutsideCount = 0;
		nextPointIndex = 0;
		for (inputIndex = 0; inputIndex < pointCount; inputIndex++)
			pointSet.Elements[nextPointIndex++].Value = PointAsElement(points[inputIndex]);
		SetTruncate(pointSet, pointCount);
		vertex = null; if (vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if ((id = GetPointId(vertex.Point)) >= 0)
				pointSet.Elements[id].Value = null;
		}
		outsideDistance = ClearlyOutsideDistance;
		remainingFacets = State.FacetCount;
		keptCount = pointCount;
		for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			size = keptCount / (remainingFacets--) + 100;
			facet.OutsideSet = NewSet(size);
			bestPoint = null;
			keptCount = 0;
			point = null; if (pointSet != null) for (pointSetIndex = 0, point = ElementAsPoint(pointSet.Elements[0].Value), pointSetSize = SetSize(pointSet); pointSetIndex < pointSetSize; point = ElementAsPoint(pointSet.Elements[++pointSetIndex].Value))
			{
				if (point != null)
				{
					DistanceToPlane(point, facet, ref distance);
					if (distance < outsideDistance)
						pointSet.Elements[keptCount++].Value = PointAsElement(point);
					else
					{
						State.OutsideCount++;
						if (bestPoint == null)
						{
							bestPoint = point;
							bestDistance = distance;
						}
						else if (distance > bestDistance)
						{
							SetAppend(ref facet.OutsideSet, PointAsElement(bestPoint));
							bestPoint = point;
							bestDistance = distance;
						}
						else
							SetAppend(ref facet.OutsideSet, PointAsElement(point));
					}
				}
			}
			if (bestPoint != null)
			{
				SetAppend(ref facet.OutsideSet, PointAsElement(bestPoint));
				facet.FurthestDistance = bestDistance;
			}
			else
				SetFree(ref facet.OutsideSet);
			Debug.Assert(pointSet != null);
			SetTruncate(pointSet, keptCount);
		}
		State.UseFindBestNew = true;
		point = null; if (pointSet != null) for (pointSetIndex = 0, point = ElementAsPoint(pointSet.Elements[0].Value), pointSetSize = SetSize(pointSet); pointSetIndex < pointSetSize; point = ElementAsPoint(pointSet.Elements[++pointSetIndex].Value))
		{
			if (point != null)
				PartitionPoint(point, State.FacetList);
		}
		State.UseFindBestNew = false;
		SetTemporaryFree(ref pointSet);
	}

	public static void PartitionCoplanar(double[] point, Facet? facet, double? distance)
	{
		Facet? bestFacet;
		double[]? oldFurthest;
		double bestDistance = 0, furthestDistance = 0;
		bool isOutside = false;

		State.WasCoplanar = true;
		if (distance == null)
		{
			if (State.UseFindBestNew)
				bestFacet = FindBestNewFacet(point, facet,
						  ref bestDistance, false, ref isOutside);
			else
				bestFacet = FindBestFacet(point, facet, AllOption, false, noUpper: false,
						  ref bestDistance, true, ref isOutside);
			if (bestDistance < -State.NearInsideDistance)
			{
				return;
			}
		}
		else
		{
			bestFacet = facet;
			bestDistance = distance.Value;
		}
		oldFurthest = ElementAsPoint(SetLast(bestFacet!.CoplanarSet));
		if (oldFurthest != null)
		{
			DistanceToPlane(oldFurthest, bestFacet, ref furthestDistance);
		}
		if (oldFurthest == null || furthestDistance < bestDistance)
		{
			SetAppend(ref bestFacet.CoplanarSet, PointAsElement(point));
			if (bestDistance > State.MaxOutside)
				State.MaxOutside = bestDistance;
		}
		else
			SetAppendSecondLast(ref bestFacet.CoplanarSet, PointAsElement(point));
	}

	public static void PartitionPoint(double[] point, Facet? facet)
	{
		double bestDistance = 0;
		bool isOutside = false;
		Facet? bestFacet;

		if (State.UseFindBestNew)
			bestFacet = FindBestNewFacet(point, facet,
					  ref bestDistance, true, ref isOutside);
		else
			bestFacet = FindBestFacet(point, facet, false, true, noUpper: false,
					  ref bestDistance, true, ref isOutside);
		if (State.NarrowHull)
		{
			if (bestDistance >= -State.NearInsideDistance)
				isOutside = true;
		}

		if (isOutside)
		{
			if (bestFacet!.OutsideSet == null
			|| SetLast(bestFacet.OutsideSet) == null)
			{
				SetAppend(ref bestFacet.OutsideSet, PointAsElement(point));
				if (!bestFacet.NewFacet)
				{
					RemoveFacet(bestFacet);
					AppendFacet(bestFacet);
				}
				bestFacet.FurthestDistance = bestDistance;
			}
			else
			{
				if (bestFacet.FurthestDistance < bestDistance)
				{
					SetAppend(ref bestFacet.OutsideSet, PointAsElement(point));
					bestFacet.FurthestDistance = bestDistance;
				}
				else
					SetAppendSecondLast(ref bestFacet.OutsideSet, PointAsElement(point));
			}
			State.OutsideCount++;
		}
		else if (bestDistance >= -State.MaxCoplanar)
		{
			PartitionCoplanar(point, bestFacet, bestDistance);
		}
		else if (bestDistance > -State.NearInsideDistance)
		{
			PartitionCoplanar(point, bestFacet, bestDistance);
		}
	}

	public static void PartitionVisible()
	{
		Facet? visible, newFacet;
		double[]? point;
		int nextPointIndex;
		int size;
		uint replaceSteps;
		Vertex? vertex;
		int nextVertexIndex;

		for (visible = State.VisibleList; visible != null && visible.Visible; visible = visible.Next)
		{
			if (visible.OutsideSet == null && visible.CoplanarSet == null)
				continue;
			newFacet = visible.Link.Replacement;
			replaceSteps = 0;
			while (newFacet != null && newFacet.Visible)
			{
				newFacet = newFacet.Link.Replacement;
				if (replaceSteps++ > State.NextFacetId)
					ReportInfiniteLoop();
			}
			if (newFacet == null)
				newFacet = State.NewFacetList;
			if (visible.OutsideSet != null)
			{
				size = SetSize(visible.OutsideSet);
				State.OutsideCount -= size;
				point = null; if (visible.OutsideSet != null) for (nextPointIndex = 0; (point = ElementAsPoint(visible.OutsideSet.Elements[nextPointIndex++].Value)) != null;)
					PartitionPoint(point, newFacet);
			}
			if (visible.CoplanarSet != null)
			{
				point = null; if (visible.CoplanarSet != null) for (nextPointIndex = 0; (point = ElementAsPoint(visible.CoplanarSet.Elements[nextPointIndex++].Value)) != null;)
					PartitionCoplanar(point, newFacet, null);
			}
		}
		vertex = null; if (State.DeletedVertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)State.DeletedVertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if (vertex.HasPoint)
				PartitionCoplanar(vertex.Point, State.NewFacetList, null);
		}
	}
	public static void BackSubstituteNormal(double[][] rows, int rowCount, int columnCount, bool sign, double[] normal, ref bool nearZero)
	{
		int row, column;
		int currentColumn, tailColumn, rowColumn, knownColumn;
		double diagonal;
		bool wasZero;
		int zeroColumn = -1;

		currentColumn = columnCount - 1;
		normal[currentColumn--] = (sign ? -1.0 : 1.0);
		for (row = rowCount; row-- != 0;)
		{
			normal[currentColumn] = 0.0;
			rowColumn = row + 1;
			knownColumn = currentColumn + 1;
			for (column = row + 1; column < columnCount; column++)
				normal[currentColumn] -= rows[row][rowColumn++] * normal[knownColumn++];
			diagonal = (rows[row])[row];
			if (Absolute(diagonal) > State.MinNormalizeDenominator)
				normal[currentColumn--] /= diagonal;
			else
			{
				wasZero = false;
				normal[currentColumn] = DivideNearZero(normal[currentColumn], diagonal, State.MinNormalizeUnitDenominator, ref wasZero);
				if (wasZero)
				{
					zeroColumn = row;
					normal[currentColumn--] = (sign ? -1.0 : 1.0);
					for (tailColumn = currentColumn + 2; tailColumn < columnCount; tailColumn++)
						normal[tailColumn] = 0.0;
				}
				else
					currentColumn--;
			}
		}
		if (zeroColumn != -1)
		{
			nearZero = true;
		}
	}

	public static void DistanceToPlane(double[] point, Facet? facet, ref double distance)
	{
		double[] normal = facet!.Normal;

		distance = facet.Offset + point[0] * normal[0] + point[1] * normal[1] + point[2] * normal[2];
	}

	public static void GaussianElimination(double[][] rows, int rowCount, int columnCount, ref bool sign, ref bool nearZero)
	{
		double[] swappedRow;
		int rowColumn, pivotRowColumn, columnAfterPivot;
		double factor, pivot, pivotMagnitude = 0.0, magnitude;
		int row, columnsLeft, column, pivotRow;

		nearZero = false;
		for (column = 0; column < rowCount; column++)
		{
			pivotMagnitude = Absolute((rows[column])[column]);
			pivotRow = column;
			for (row = column + 1; row < rowCount; row++)
			{
				if ((magnitude = Absolute((rows[row])[column])) > pivotMagnitude)
				{
					pivotMagnitude = magnitude;
					pivotRow = row;
				}
			}
			if (pivotRow != column)
			{
				swappedRow = rows[pivotRow];
				rows[pivotRow] = rows[column];
				rows[column] = swappedRow;
				sign = !sign;
			}
			if (pivotMagnitude <= State.NearZero[column])
			{
				nearZero = true;
				if (pivotMagnitude == 0.0)
				{
					continue;
				}
			}
			columnAfterPivot = column;
			pivot = rows[column][columnAfterPivot++];
			for (row = column + 1; row < rowCount; row++)
			{
				rowColumn = column;
				pivotRowColumn = columnAfterPivot;
				factor = (rows[row][rowColumn++]) / pivot;
				for (columnsLeft = columnCount - (column + 1); columnsLeft-- != 0;)
					rows[row][rowColumn++] -= factor * rows[column][pivotRowColumn++];
			}
		}
	}

	public static double GetAngle(double[] firstVector, double[] secondVector)
	{
		double angle = 0;
		int axis;

		for (axis = 0; axis < Dimension; axis++)
			angle += firstVector[axis] * secondVector[axis];
		return angle;
	}

	public static double[] GetCenter(QhullSet? vertices)
	{
		int axis;
		double[] center;
		Vertex? vertex;
		int nextVertexIndex;
		int count = SetSize(vertices);

		if (count < 2)
		{
			PhysicsLog.Message($"qhull internal error (qh_getcenter): not defined for {count} points\n");
			ErrorExit(QhullError.Internal);
		}
		center = new double[Dimension];
		for (axis = 0; axis < Dimension; axis++)
		{
			center[axis] = 0.0;
			vertex = null; if (vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)vertices.Elements[nextVertexIndex++].Value) != null;)
				center[axis] += vertex.Point[axis];
			center[axis] /= count;
		}
		return center;
	}

	public static double[] GetCentrum(Facet facet)
	{
		double distance = 0;
		double[] centrum, point;

		point = GetCenter(facet.Vertices);
		DistanceToPlane(point, facet, ref distance);
		centrum = ProjectPoint(point, facet, distance);
		return centrum;
	}

	public static double GetDistance(Facet facet, Facet? neighbor, ref double minDistance, ref double maxDistance)
	{
		Vertex? vertex;
		int nextVertexIndex;
		double distance = 0, largest, smallest;

		vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			vertex.Seen = false;
		vertex = null; if (neighbor!.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)neighbor.Vertices.Elements[nextVertexIndex++].Value) != null;)
			vertex.Seen = true;
		smallest = 0.0;
		largest = 0.0;
		vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if (!vertex.Seen)
			{
				DistanceToPlane(vertex.Point, neighbor, ref distance);
				if (distance < smallest)
					smallest = distance;
				else if (distance > largest)
					largest = distance;
			}
		}
		minDistance = smallest;
		maxDistance = largest;
		smallest = -smallest;
		if (largest > smallest)
			return largest;
		else
			return smallest;
	}

	public static void Normalize(double[] normal, bool topOrient)
	{
		int remaining;
		int axis, maxAxis;
		double norm, component;
		bool dividedByZero = false;

		norm = Math.Sqrt(normal[0] * normal[0] + normal[1] * normal[1] + normal[2] * normal[2]);
		if (norm > State.MinDenominator)
		{
			if (!topOrient)
				norm = -norm;
			normal[0] /= norm;
			normal[1] /= norm;
			normal[2] /= norm;
		}
		else if (norm == 0.0)
		{
			component = Math.Sqrt(1.0 / Dimension);
			for (remaining = Dimension, axis = 0; remaining-- != 0;)
				normal[axis++] = component;
		}
		else
		{
			if (!topOrient)
				norm = -norm;
			for (remaining = Dimension, axis = 0; remaining-- != 0; axis++)
			{
				component = DivideNearZero(normal[axis], norm, State.MinUnitDenominator, ref dividedByZero);
				if (!dividedByZero)
					normal[axis] = component;
				else
				{
					maxAxis = IndexOfMaxAbsolute(normal, Dimension);
					component = ((normal[maxAxis] * norm >= 0.0) ? 1.0 : -1.0);
					for (remaining = Dimension, axis = 0; remaining-- != 0; axis++)
						normal[axis] = 0.0;
					normal[maxAxis] = component;
					return;
				}
			}
		}
	}

	public static double[] ProjectPoint(double[] point, Facet facet, double distance)
	{
		double[] projected, normal;
		int axis;

		projected = new double[Dimension];
		normal = facet.Normal;
		for (axis = 0; axis < Dimension; axis++)
			projected[axis] = point[axis] - distance * normal[axis];
		return projected;
	}

	public static void SetFacetPlane(Facet? facet)
	{
		Vertex? vertex;
		int nextVertexIndex;
		int axis, row;
		double distance = 0;
		double[] firstPoint = ((Vertex?)SetFirst(facet!.RequiredVertices))!.Point;
		bool nearZero = false;

		State.FacetPlaneCount++;
		if (!facet.HasNormal)
			facet.Normal = new double[Dimension];
		row = 0;
		vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			State.GeometryRows[row++] = vertex.Point;
		SetHyperplaneByDeterminant(State.GeometryRows, firstPoint, facet.TopOrient,
			facet.Normal, ref facet.Offset, ref nearZero);
		if (nearZero)
		{
			row = 0;
			vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			{
				if (vertex.Point != firstPoint)
				{
					double[] matrixRow = State.GeometryRows[row] = State.GeometryMatrix[row];
					row++;
					for (axis = 0; axis < Dimension; axis++)
						matrixRow[axis] = vertex.Point[axis] - firstPoint[axis];
				}
			}
			State.GeometryRows[row] = State.GeometryMatrix[row];
			SetHyperplaneByGaussianElimination(State.GeometryRows, firstPoint, facet.TopOrient,
				facet.Normal, ref facet.Offset, ref nearZero);
			if (nearZero)
			{
				OrientOutside(facet);
			}
		}
		facet.UpperDelaunay = false;
		if (State.JoggleMax < RealMax)
		{
			vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			{
				if (vertex.Point != firstPoint)
				{
					DistanceToPlane(vertex.Point, facet, ref distance);
					distance = Absolute(distance);
					if (distance > State.MaxNewVertexDistance)
					{
						State.MaxNewVertexDistance = distance;
						if (distance > State.MaxOutside)
							State.MaxOutside = distance;
					}
				}
			}
		}
	}

	public static void SetHyperplaneByDeterminant(double[][] rows, double[] firstPoint, bool topOrient, double[] normal, ref double offset, ref bool nearZero)
	{
		double maxRoundoff, distance;
		int row;
		double[] point;

		normal[0] = Determinant2x2((rows[2][1] - rows[0][1]), (rows[2][2] - rows[0][2]),
			(rows[1][1] - rows[0][1]), (rows[1][2] - rows[0][2]));
		normal[1] = Determinant2x2((rows[1][0] - rows[0][0]), (rows[1][2] - rows[0][2]),
			(rows[2][0] - rows[0][0]), (rows[2][2] - rows[0][2]));
		normal[2] = Determinant2x2((rows[2][0] - rows[0][0]), (rows[2][1] - rows[0][1]),
			(rows[1][0] - rows[0][0]), (rows[1][1] - rows[0][1]));
		Normalize(normal, topOrient);
		offset = -(firstPoint[0] * normal[0] + firstPoint[1] * normal[1]
			+ firstPoint[2] * normal[2]);
		maxRoundoff = State.DistanceRoundoff;
		for (row = Dimension; row-- != 0;)
		{
			point = rows[row];
			if (point != firstPoint)
			{
				distance = offset + (point[0] * normal[0] + point[1] * normal[1]
					+ point[2] * normal[2]);
				if (distance > maxRoundoff || distance < -maxRoundoff)
				{
					nearZero = true;
					break;
				}
			}
		}
	}

	public static void SetHyperplaneByGaussianElimination(double[][] rows, double[] firstPoint, bool topOrient, double[] normal, ref double offset, ref bool nearZero)
	{
		int axis;
		bool sign = topOrient, backSubstitutionNearZero = false;

		GaussianElimination(rows, Dimension - 1, Dimension, ref sign, ref nearZero);
		for (axis = Dimension - 1; axis-- != 0;)
		{
			if ((rows[axis])[axis] < 0)
				sign = !sign;
		}
		BackSubstituteNormal(rows, Dimension - 1, Dimension, sign, normal, ref backSubstitutionNearZero);
		if (backSubstitutionNearZero)
			nearZero = true;
		Normalize(normal, true);
		offset = -(firstPoint[0] * normal[0]);
		for (axis = 1; axis < Dimension; axis++)
			offset -= firstPoint[axis] * normal[axis];
	}

	public static Facet? FindBestFacet(double[] point, Facet? startFacet, bool bestOutside, bool newFacets, bool noUpper, ref double distance, bool wantIsOutside, ref bool isOutside)
	{
		double bestDistance = -RealMax / 2, searchDistance;
		double cutoff, minCutoff;
		Facet? facet, neighbor, bestFacet = null;
		int nextNeighborIndex;
		int searchSize = 0;
		bool newBest;
		bool isCheckMax = bestOutside && !newFacets && !wantIsOutside;
		bool isPartition = newFacets && wantIsOutside;
		bool isFindFacet = !newFacets && wantIsOutside;
		bool testHorizon = isPartition;

		if (!isCheckMax && !isPartition && !isFindFacet)
		{
			PhysicsLog.Message("qhull internal error (qh_findbest): unknown combination of arguments\n");
			ErrorExit(QhullError.Internal);
		}
		if (wantIsOutside)
			isOutside = true;

		if (!startFacet!.Flipped)
		{
			DistanceToPlane(point, startFacet, ref distance);
			if (!startFacet.UpperDelaunay || (!noUpper && distance >= State.MinOutside))
			{
				bestDistance = distance;
				bestFacet = startFacet;
				if (!bestOutside && distance >= State.MinOutside)
					return bestFacet;
			}
			if (isCheckMax && distance > startFacet.MaxOutside)
				startFacet.MaxOutside = distance;
		}
		if (isPartition)
			searchDistance = 2 * State.DistanceRoundoff;
		else
			searchDistance = State.MaxOutside + 2 * State.DistanceRoundoff
				+ Maximum(State.MinVisible, State.MaxCoplanar);
		cutoff = bestDistance - searchDistance;
		minCutoff = 0;
		if (isCheckMax)
		{
			minCutoff = -(State.DistanceRoundoff - Maximum(State.MinVisible, State.MaxCoplanar));
			if (cutoff > minCutoff) cutoff = minCutoff;
		}
		startFacet.VisitId = ++State.VisitId;
		facet = startFacet;
		do
		{
			bool restart;
			do
			{
				restart = false;
				newBest = false;
				neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
				{
					if (isPartition && !neighbor.NewFacet)
						continue;
					if (!neighbor.Flipped)
					{
						if (neighbor.VisitId == State.VisitId)
							continue;
						neighbor.VisitId = State.VisitId;
						DistanceToPlane(point, neighbor, ref distance);
						if (!bestOutside && distance >= State.MinOutside
							&& (!noUpper || !neighbor.UpperDelaunay))
						{
							bestFacet = neighbor;
							return bestFacet;
						}
						if (isCheckMax)
						{
							if (distance > neighbor.MaxOutside)
								neighbor.MaxOutside = distance;
							else if (bestFacet != null && distance < cutoff)
								continue;
						}
						else if (bestFacet != null && distance < cutoff)
							continue;
						if (distance > bestDistance)
						{
							if (!neighbor.UpperDelaunay
								|| (bestOutside && !noUpper && distance >= State.MinOutside))
							{
								if (isCheckMax)
								{
									bestDistance = distance;
									bestFacet = neighbor;
									cutoff = bestDistance - searchDistance;
									if (cutoff > minCutoff) cutoff = minCutoff;
								}
								else if (distance > bestDistance + searchDistance)
								{
									bestDistance = distance;
									bestFacet = neighbor;
									cutoff = bestDistance - searchDistance;
									searchSize = 0;
									facet = neighbor;
									if (newBest)
										facet.VisitId = ++State.VisitId;
									restart = true;
									break;
								}
								else
								{
									bestDistance = distance;
									bestFacet = neighbor;
									cutoff = bestDistance - searchDistance;
								}
								newBest = true;
							}
						}
					}
					if (searchSize++ == 0)
					{
						State.SearchSet!.Elements[0].Value = neighbor;
						SetTruncate(State.SearchSet, 1);
					}
					else
						SetAppend(ref State.SearchSet, neighbor);
				}
			} while (restart);
		} while
			(searchSize != 0 && (facet = (Facet?)SetDeleteLast(State.SearchSet)) != null);
		if (!isCheckMax)
		{
			if (bestFacet == null)
			{
				PhysicsLog.Message($"qh_findbest: point p-1 starting at f{startFacet.Id} bestoutside? {bestOutside} newfacets {newFacets}\n");
				ErrorExit(QhullError.Internal);
			}
			if (isPartition && !State.NewFacetsNotSharp && bestDistance < -State.DistanceRoundoff)
			{
				if (FindBestSharp(point, ref bestFacet, ref bestDistance))
					State.UseFindBestNew = true;
				else
					State.NewFacetsNotSharp = true;
			}
			if (testHorizon)
			{
				facet = (Facet?)SetFirst(bestFacet!.RequiredNeighbors);
				DistanceToPlane(point, facet, ref distance);
				if (distance > bestDistance
					&& (!facet!.UpperDelaunay || (!noUpper && distance >= State.MinOutside)))
				{
					bestDistance = distance;
					bestFacet = facet;
				}
			}
		}
		distance = bestDistance;
		if (wantIsOutside && bestDistance < State.MinOutside)
			isOutside = false;
		return bestFacet;
	}

	public static Facet? FindBestNewFacet(double[] point, Facet? startFacet, ref double distance, bool wantIsOutside, ref bool isOutside)
	{
		double bestDistance = -RealMax, bestUpperDistance = -RealMax;
		Facet? neighbor, bestFacet = null, newFacet, facet;
		int nextNeighborIndex;
		Facet? bestUpperFacet = null;
		int pass;
		double outsideDistance;

		if (startFacet == null)
		{
			ErrorExit(QhullError.Internal);
		}
		if (!wantIsOutside)
			outsideDistance = RealMax;
		else outsideDistance = ClearlyOutsideDistance;
		if (wantIsOutside)
			isOutside = true;

		for (pass = 0, facet = startFacet; pass < 2; pass++, facet = State.NewFacetList)
		{
			if (facet != null) for (; facet != null && facet.Next != null; facet = facet.Next)
			{
				if (facet == startFacet && pass != 0)
					break;
				DistanceToPlane(point, facet, ref distance);
				if (facet.UpperDelaunay)
				{
					if (distance > bestUpperDistance)
					{
						bestUpperDistance = distance;
						bestUpperFacet = facet;
						if (distance >= outsideDistance)
						{
							bestFacet = facet;
							return bestFacet;
						}
					}
				}
				else if (distance > bestDistance)
				{
					bestDistance = distance;
					bestFacet = facet;
					if (distance >= outsideDistance)
						return bestFacet;
				}
			}
		}
		newFacet = bestFacet != null ? bestFacet : bestUpperFacet;
		neighbor = null; if (newFacet!.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)newFacet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			if (!neighbor.NewFacet)
			{
				DistanceToPlane(point, neighbor, ref distance);
				if (neighbor.UpperDelaunay)
				{
					if (distance > bestUpperDistance)
					{
						bestUpperDistance = distance;
						bestUpperFacet = neighbor;
					}
				}
				else if (distance > bestDistance)
				{
					bestDistance = distance;
					bestFacet = neighbor;
				}
			}
		}
		if (bestFacet == null
			|| (wantIsOutside && bestUpperDistance >= State.MinOutside && bestUpperDistance > bestDistance))
		{
			distance = bestUpperDistance;
			bestFacet = bestUpperFacet;
		}
		else
			distance = bestDistance;
		if (wantIsOutside && distance < State.MinOutside)
			isOutside = false;
		return bestFacet;
	}

	internal static int s_randomSeed = 1;

	internal const int RandomMultiplier = 16807;
	internal const int RandomModulus = 2147483647;
	internal const int RandomQuotient = 127773;
	internal const int RandomRemainder = 2836;

	public static double Determinant(double[][] rows, int dimension, ref bool nearZero)
	{
		double determinant = 0;
		int row;
		bool sign = false;

		nearZero = false;
		if (dimension < 2)
		{
			PhysicsLog.Message("qhull internal error (qh_determinate): only implemented for dimension >= 2\n");
			ErrorExit(QhullError.Internal);
		}
		else if (dimension == 2)
		{
			determinant = Determinant2x2(rows[0][0], rows[0][1],
				rows[1][0], rows[1][1]);
			if (Absolute(determinant) < State.NearZero[1])
				nearZero = true;
		}
		else if (dimension == 3)
		{
			determinant = Determinant3x3(rows[0][0], rows[0][1], rows[0][2],
				rows[1][0], rows[1][1], rows[1][2],
				rows[2][0], rows[2][1], rows[2][2]);
			if (Absolute(determinant) < State.NearZero[2])
				nearZero = true;
		}
		else
		{
			GaussianElimination(rows, dimension, dimension, ref sign, ref nearZero);
			determinant = 1.0;
			for (row = dimension; row-- != 0;)
				determinant *= (rows[row])[row];
			if (sign)
				determinant = -determinant;
		}
		return determinant;
	}

	public static void DetermineRoundoff()
	{
		State.MinUnitDenominator = Maximum(1.0 / RealMax, RealMin);
		State.MinDenominator = State.MinUnitDenominator * State.MaxAbsoluteCoordinate;
		State.MinNormalizeUnitDenominator = Math.Sqrt(State.MinUnitDenominator * Dimension);
		State.MinNormalizeDenominator = State.MinNormalizeUnitDenominator * State.MaxAbsoluteCoordinate;
		State.PremergeCentrum += 2 * State.DistanceRoundoff;
		{
			double maxVertexOffset;

			State.SingleMergeDistance = State.DistanceRoundoff;
			maxVertexOffset = Dimension * State.PremergeCentrum + State.DistanceRoundoff;
			if (State.SingleMergeDistance < maxVertexOffset) State.SingleMergeDistance = maxVertexOffset;
		}
		State.NearInsideDistance = State.SingleMergeDistance * NearInsideRatio;
		if (State.JoggleMax < State.DistanceRoundoff)
		{
			PhysicsLog.Message($"qhull error: the joggle for 'QJn', {FormatGeneral(State.JoggleMax, 0, 2)}, is below roundoff for distance computations, {FormatGeneral(State.DistanceRoundoff, 0, 2)}\n");
			ErrorExit(QhullError.Input);
		}
		if (State.MinVisible > RealMax / 2)
		{
			State.MinVisible = State.PremergeCentrum;
			if (State.MinVisible > State.MinOutside)
				State.MinVisible = State.MinOutside;
		}
		if (State.MaxCoplanar > RealMax / 2)
		{
			State.MaxCoplanar = State.MinVisible;
		}
		State.WideFacetSize = State.MinOutside;
		if (State.WideFacetSize < (WideCoplanarFactor * State.MaxCoplanar)) State.WideFacetSize = (WideCoplanarFactor * State.MaxCoplanar);
		if (State.WideFacetSize < (WideCoplanarFactor * State.MinVisible)) State.WideFacetSize = (WideCoplanarFactor * State.MinVisible);
		if (State.MinVisible > State.MinOutside + 3 * RealEpsilon)
			PhysicsLog.Message($"qhull input warning: minimum visibility V{FormatGeneral(State.MinVisible, 0, 2)} is greater than \nminimum outside W{FormatGeneral(State.MinOutside, 0, 2)}.  Flipped facets are likely.\n");
		State.MaxVertexDistance = State.DistanceRoundoff;
		State.MinVertexDistance = -State.DistanceRoundoff;
	}

	public static double SimplexDeterminant(double[] apex, QhullSet? points, int dimension, ref bool nearZero)
	{
		double[]? point;
		int nextPointIndex;
		double[][] rows;
		int axis, row = 0;
		double determinant;

		rows = State.GeometryRows;
		point = null; if (points != null) for (nextPointIndex = 0; (point = ElementAsPoint(points.Elements[nextPointIndex++].Value)) != null;)
		{
			if (row == dimension)
				break;
			double[] matrixRow = rows[row] = State.GeometryMatrix[row];
			row++;
			for (axis = 0; axis < dimension; axis++)
				matrixRow[axis] = point[axis] - apex[axis];
		}
		if (row < dimension)
		{
			PhysicsLog.Message($"qhull internal error (qh_detsimplex): #points {row} < dimension {dimension}\n");
			ErrorExit(QhullError.Internal);
		}
		determinant = Determinant(rows, dimension, ref nearZero);
		return determinant;
	}

	public static double DivideNearZero(double numerator, double denominator, double minDenominator, ref bool dividedByZero)
	{
		double ratio, absoluteNumerator, absoluteDenominator;

		if (numerator < minDenominator && numerator > -minDenominator)
		{
			absoluteNumerator = Absolute(numerator);
			absoluteDenominator = Absolute(denominator);
			if (absoluteNumerator < absoluteDenominator)
			{
				dividedByZero = false;
				return numerator / denominator;
			}
			else
			{
				dividedByZero = true;
				return 0.0;
			}
		}
		ratio = denominator / numerator;
		if (ratio > minDenominator || ratio < -minDenominator)
		{
			dividedByZero = false;
			return numerator / denominator;
		}
		else
		{
			dividedByZero = true;
			return 0.0;
		}
	}

	public static bool FindBestSharp(double[] point, ref Facet? bestFacet, ref double bestDistance)
	{
		Facet? facet;
		double distance = 0;
		bool isSharp = false;
		int[] quadrant;
		int axis;

		quadrant = new int[Dimension];
		if (State.NewFacetList != null) for (facet = State.NewFacetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet == State.NewFacetList)
			{
				for (axis = Dimension; axis-- != 0;)
					quadrant[axis] = (facet.Normal[axis] > 0) ? 1 : 0;
			}
			else if (!isSharp)
			{
				for (axis = Dimension; axis-- != 0;)
				{
					if (quadrant[axis] != ((facet.Normal[axis] > 0) ? 1 : 0))
					{
						isSharp = true;
						break;
					}
				}
			}
			if (facet.VisitId != State.VisitId)
			{
				DistanceToPlane(point, facet, ref distance);
				if (distance > bestDistance)
				{
					if (!facet.UpperDelaunay || distance > State.MinOutside)
					{
						bestDistance = distance;
						bestFacet = facet;
					}
				}
			}
		}
		return isSharp;
	}

	public static void JoggleInput()
	{
		int pointIndex, axis;
		double randomValue, randomScale, randomOffset;

		State.InputPoints = State.Points;
		State.Points = new double[State.PointCount][];
		NextRandom();
		randomScale = 2.0 * State.JoggleMax / RandomMax;
		randomOffset = -State.JoggleMax;
		for (pointIndex = 0; pointIndex < State.PointCount; pointIndex++)
		{
			State.Points[pointIndex] = new double[Dimension];
			for (axis = 0; axis < Dimension; axis++)
			{
				randomValue = NextRandom();
				State.Points[pointIndex][axis] = State.InputPoints[pointIndex][axis] + (randomValue * randomScale + randomOffset);
			}
		}
	}

	public static int IndexOfMaxAbsolute(double[] normal, int dimension)
	{
		double maxAbsolute = -RealMax;
		int maxIndex = -1, axis;
		double absolute;
		int remaining;

		for (remaining = dimension, axis = 0; remaining-- != 0; axis++)
		{
			absolute = Absolute(normal[axis]);
			if (absolute > maxAbsolute)
			{
				maxAbsolute = absolute;
				maxIndex = axis;
			}
		}
		return maxIndex;
	}

	public static QhullSet? ComputeMaxMin(double[][] points, int pointCount, int dimension)
	{
		int axis, pointIndex;
		double maxCoordinate, width;
		double[] minimum, maximum, point;
		QhullSet? set;

		State.MaxOutside = 0.0;
		State.MaxAbsoluteCoordinate = 0.0;
		State.MaxWidth = -RealMax;
		State.MaxCoordinateSum = 0.0;
		State.MinVertexDistance = 0.0;
		State.WasCoplanar = false;
		State.CheckZeroAlwaysSucceeds = true;
		set = SetTemporary(2 * dimension);
		for (axis = 0; axis < dimension; axis++)
		{
			minimum = maximum = points[0];
			for (pointIndex = 0; pointIndex < pointCount; pointIndex++)
			{
				point = points[pointIndex];
				if (maximum[axis] < point[axis])
					maximum = point;
				else if (minimum[axis] > point[axis])
					minimum = point;
			}
			maxCoordinate = Maximum(maximum[axis], -minimum[axis]);
			width = maximum[axis] - minimum[axis];
			if (State.MaxWidth < width) State.MaxWidth = width;
			if (State.MaxAbsoluteCoordinate < maxCoordinate) State.MaxAbsoluteCoordinate = maxCoordinate;
			State.MaxCoordinateSum += maxCoordinate;
			SetAppend(ref set, PointAsElement(maximum));
			SetAppend(ref set, PointAsElement(minimum));
			State.NearZero[axis] = 80 * State.MaxCoordinateSum * RealEpsilon;
		}
		return set;
	}

	public static void FindMaxSimplex(int dimension, QhullSet? maxPoints, double[][] points, int pointCount, ref QhullSet? simplex)
	{
		double[]? point, maxPoint, minXPoint = null, maxXPoint = null;
		int nextPointIndex, pointIndex;
		bool nearZero = false, maxNearZero = false;
		int simplexSize, initialSize;
		double maxDeterminant = -RealMax, determinant, minX = RealMax, maxX = -RealMax;

		initialSize = SetSize(simplex);
		if (initialSize < 2)
		{
			if (SetSize(maxPoints) >= 2)
			{
				point = null; if (maxPoints != null) for (nextPointIndex = 0; (point = ElementAsPoint(maxPoints.Elements[nextPointIndex++].Value)) != null;)
				{
					if (maxX < point[0])
					{
						maxX = point[0];
						maxXPoint = point;
					}
					if (minX > point[0])
					{
						minX = point[0];
						minXPoint = point;
					}
				}
			}
			else
			{
				for (pointIndex = 0; pointIndex < pointCount; pointIndex++)
				{
					point = points[pointIndex];
					if (maxX < point[0])
					{
						maxX = point[0];
						maxXPoint = point;
					}
					if (minX > point[0])
					{
						minX = point[0];
						minXPoint = point;
					}
				}
			}
			SetUnique(ref simplex, PointAsElement(minXPoint));
			if (SetSize(simplex) < 2)
				SetUnique(ref simplex, PointAsElement(maxXPoint));
			initialSize = SetSize(simplex);
			if (initialSize < 2)
			{
				if (State.FacetPlaneCount > Dimension + 1)
				{
					ErrorExit(QhullError.Precision);
				}
				else
				{
					ErrorExit(QhullError.Input);
				}
			}
		}
		for (simplexSize = initialSize; simplexSize < dimension + 1; simplexSize++)
		{
			maxPoint = null;
			maxDeterminant = -RealMax;
			point = null; if (maxPoints != null) for (nextPointIndex = 0; (point = ElementAsPoint(maxPoints.Elements[nextPointIndex++].Value)) != null;)
			{
				if (!SetContains(simplex, PointAsElement(point)))
				{
					determinant = SimplexDeterminant(point, simplex, simplexSize, ref nearZero);
					if ((determinant = Absolute(determinant)) > maxDeterminant)
					{
						maxDeterminant = determinant;
						maxPoint = point;
						maxNearZero = nearZero;
					}
				}
			}
			if (maxPoint == null || maxNearZero)
			{
				for (pointIndex = 0; pointIndex < pointCount; pointIndex++)
				{
					point = points[pointIndex];
					if (!SetContains(simplex, PointAsElement(point)))
					{
						determinant = SimplexDeterminant(point, simplex, simplexSize, ref nearZero);
						if ((determinant = Absolute(determinant)) > maxDeterminant)
						{
							maxDeterminant = determinant;
							maxPoint = point;
							maxNearZero = nearZero;
						}
					}
				}
			}
			if (maxPoint == null)
			{
				PhysicsLog.Message("qhull internal error (qh_maxsimplex): not enough points available\n");
				ErrorExit(QhullError.Internal);
			}
			SetAppend(ref simplex, PointAsElement(maxPoint));
		}
	}

	public static bool OrientOutside(Facet facet)
	{
		int axis;
		double distance = 0;

		DistanceToPlane(State.InteriorPoint, facet, ref distance);
		if (distance > 0)
		{
			for (axis = Dimension; axis-- != 0;)
				facet.Normal[axis] = -facet.Normal[axis];
			facet.Offset = -facet.Offset;
			return true;
		}
		return false;
	}

	public static int NextRandom()
	{
		int remainder, quotient, candidate;
		int seed = s_randomSeed;

		quotient = seed / RandomQuotient;
		remainder = seed % RandomQuotient;
		candidate = unchecked(RandomMultiplier * remainder - RandomRemainder * quotient);
		if (candidate > 0)
			seed = candidate;
		else
			seed = unchecked(candidate + RandomModulus);
		s_randomSeed = seed;
		return seed;
	}

	public static void SeedRandom(int seed)
	{
		if (seed < 1)
			s_randomSeed = 1;
		else if (seed >= RandomModulus)
			s_randomSeed = RandomModulus - 1;
		else
			s_randomSeed = seed;
	}

	public static void FreeBuild(bool freeAllMemory)
	{
		Facet? facet;
		Vertex? vertex;
		Ridge? ridge;
		int nextRidgeIndex;

		if (State.DeletedVertices != null)
			SetTruncate(State.DeletedVertices, 0);
		if (freeAllMemory)
		{
			ClearCenters(QhullCenter.None);
			while ((vertex = State.VertexList) != null)
			{
				if (vertex.Next != null)
					DeleteVertex(vertex);
				else
				{
					State.NewVertexList = State.VertexList = null;
				}
			}
		}
		else if (State.HasVertexNeighbors)
		{
			for (vertex = State.VertexList; vertex != null && vertex.Next != null; vertex = vertex.Next)
				SetFreeLong(ref vertex.Neighbors);
		}
		State.HasVertexNeighbors = false;
		State.ClosestGoodFacet = null;
		if (freeAllMemory)
		{
			for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
			{
				ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
					ridge.Seen = false;
			}
			for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
			{
				if (facet.Visible)
				{
					ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
					{
						if (!(OtherFacet(ridge, facet).Visible))
							ridge.Seen = true;
					}
				}
			}
			while ((facet = State.FacetList) != null)
			{
				ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
				{
					if (ridge.Seen)
					{
						SetFree(ref ridge.Vertices);
					}
					else
						ridge.Seen = true;
				}
				SetFree(ref facet.OutsideSet);
				SetFree(ref facet.CoplanarSet);
				SetFree(ref facet.Neighbors);
				SetFree(ref facet.Ridges);
				SetFree(ref facet.Vertices);
				if (facet.Next != null)
					DeleteFacet(facet);
				else
				{
					State.VisibleList = State.NewFacetList = State.FacetList = null;
				}
			}
		}
		else
		{
			for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
			{
				SetFreeLong(ref facet.OutsideSet);
				SetFreeLong(ref facet.CoplanarSet);
				if (!facet.Simplicial)
				{
					SetFreeLong(ref facet.Neighbors);
					SetFreeLong(ref facet.Ridges);
					SetFreeLong(ref facet.Vertices);
				}
			}
		}
		SetFree(ref State.HashTable);
		State.InteriorPoint = [];
		State.FacetMergeSet = null;
		State.DegenerateMergeSet = null;
		SetTemporaryFreeAll();
	}

	public static void FreeBuffers()
	{
		State.NearZero = [];
		State.GeometryMatrix = [];
		State.GeometryRows = [];
		SetFree(ref State.OtherPoints);
		SetFree(ref State.DeletedVertices);
		SetFree(ref State.SearchSet);
		State.Points = [];
		State.InputPoints = [];
	}

	public static void FreeQhull(bool freeAllMemory)
	{
		FreeBuild(freeAllMemory);
		FreeBuffers();
		CurrentState = new QhullState();
	}

	public static void InitializeWithPoints(double[][] points, int pointCount)
	{
		InitializeGlobals(points, pointCount);
		if (MemoryAllocator.LargestSize == 0)
			InitializeMemorySizes();
		InitializeBuffers();
	}

	public static void InitializeBuffers()
	{
		int row;

		State.TemporarySetSize = (int)(((nuint)MemoryAllocator.LargestSize - (nuint)SizeOfSet) / (nuint)SetElementSize);
		if (State.TemporarySetSize <= 0 || State.TemporarySetSize > MemoryAllocator.LargestSize)
			State.TemporarySetSize = 8;
		State.OtherPoints = NewSet(State.TemporarySetSize);
		State.DeletedVertices = NewSet(State.TemporarySetSize);
		State.SearchSet = NewSet(State.TemporarySetSize);
		State.NearZero = new double[Dimension];
		State.GeometryMatrix = new double[Dimension + 1][];
		for (row = Dimension + 1; row-- != 0;)
			State.GeometryMatrix[row] = new double[Dimension];
		State.GeometryRows = new double[Dimension + 1][];
	}

	public static void InitializeGlobals(double[][] points, int pointCount)
	{
		int pointsNeeded;

		State.Points = points;
		State.PointCount = pointCount;
		State.CheckZeroAlwaysSucceeds = true;
		State.CenterType = QhullCenter.Centrum;
		State.NormalSize = Dimension * sizeof(double);
		pointsNeeded = Dimension + 1;
		if (pointCount < pointsNeeded)
		{
			ErrorExit(QhullError.Input);
		}
	}

	public static void InitializeMemorySizes()
	{
		int sizeCount;
		int size;

		sizeCount = 18;
		InitializeMemoryBuffers(MemoryAlignment, sizeCount,
				MemoryBufferSize, InitialMemoryBufferSize);
		AddMemorySize(SizeOfVertex);
		AddMemorySize(SizeOfRidge);
		AddMemorySize(SizeOfMerge);
		AddMemorySize(SizeOfFacet);
		AddMemorySize(SizeOfHashEntry);
		size = SizeOfSet + (Dimension - 1) * SetElementSize;
		AddMemorySize(size);
		AddMemorySize(State.NormalSize);
		size += SetElementSize;
		AddMemorySize(size);
		SetupMemory();
	}

	public static void BeginInitialization(double joggle)
	{
		CurrentState = new QhullState();
		State.MaxNewVertexDistance = -RealMax;
		State.MaxWidth = -RealMax;
		State.MinVisible = RealMax;
		State.MaxCoplanar = RealMax;
		SeedRandom(1);
		State.JoggleMax = joggle;
		State.PremergeCentrum = -0.0;
		State.MinOutside = 1e-14;
		State.DistanceRoundoff = 1e-18;
	}

	internal static int CompareIntegers(int first, int second)
	{
		return (first - second);
	}

	public static void ResetMemory()
	{
		MemoryAllocator = new QhullMemory();
	}

	public static void InitializeMemoryBuffers(int alignment, int sizeCount, int bufferSize, int initialBufferSize)
	{
		MemoryAllocator.MaxSizeCount = sizeCount;
		MemoryAllocator.BufferSize = bufferSize;
		MemoryAllocator.InitialBufferSize = initialBufferSize;
		MemoryAllocator.AlignmentMask = alignment - 1;
		MemoryAllocator.SizeTable = new int[sizeCount];
	}

	public static void SetupMemory()
	{
		int size, sizeIndex;

		QuickSort(MemoryAllocator.SizeTable.AsSpan(0, MemoryAllocator.SizeCount), Qhull.CompareIntegers);
		MemoryAllocator.LargestSize = MemoryAllocator.SizeTable[MemoryAllocator.SizeCount - 1];
		if (MemoryAllocator.LargestSize >= MemoryAllocator.BufferSize || MemoryAllocator.LargestSize >= MemoryAllocator.InitialBufferSize)
		{
			PhysicsLog.Message($"qhull error (qh_memsetup): largest mem size {MemoryAllocator.LargestSize} is >= buffer size {MemoryAllocator.BufferSize} or initial buffer size {MemoryAllocator.InitialBufferSize}\n");
			ErrorExit(QhullError.Memory);
		}
		MemoryAllocator.IndexTable = new int[MemoryAllocator.LargestSize + 1];
		for (size = MemoryAllocator.LargestSize + 1; size-- != 0;)
			MemoryAllocator.IndexTable[size] = size;
		sizeIndex = 0;
		for (size = 0; size <= MemoryAllocator.LargestSize; size++)
		{
			if (MemoryAllocator.IndexTable[size] <= MemoryAllocator.SizeTable[sizeIndex])
				MemoryAllocator.IndexTable[size] = sizeIndex;
			else
				MemoryAllocator.IndexTable[size] = ++sizeIndex;
		}
	}

	public static void AddMemorySize(int size)
	{
		int tableIndex;

		if (MemoryAllocator.LargestSize != 0)
		{
			PhysicsLog.Message("qhull error (qh_memsize): called after qhmem_setup\n");
			ErrorExit(QhullError.Internal);
		}
		size = (size + MemoryAllocator.AlignmentMask) & ~MemoryAllocator.AlignmentMask;
		for (tableIndex = MemoryAllocator.SizeCount; tableIndex-- != 0;)
		{
			if (MemoryAllocator.SizeTable[tableIndex] == size)
				return;
		}
		if (MemoryAllocator.SizeCount < MemoryAllocator.MaxSizeCount)
			MemoryAllocator.SizeTable[MemoryAllocator.SizeCount++] = size;
		else
			PhysicsLog.Message($"qhull warning (memsize): free list table has room for only {MemoryAllocator.MaxSizeCount} sizes\n");
	}

	public static void AppendFacet(Facet? facet)
	{
		Facet? tail = State.FacetTail;

		if (tail == State.NewFacetList)
			State.NewFacetList = facet;
		if (tail == State.NextFacetToProcess)
			State.NextFacetToProcess = facet;
		Debug.Assert(tail != null && facet != null);
		facet.Previous = tail.Previous;
		facet.Next = tail;
		if (tail.Previous != null)
			tail.Previous.Next = facet;
		else
			State.FacetList = facet;
		tail.Previous = facet;
		State.FacetCount++;
	}

	public static void AppendVertex(Vertex? vertex)
	{
		Vertex? tail = State.VertexTail;

		if (tail == State.NewVertexList)
			State.NewVertexList = vertex;
		Debug.Assert(vertex != null);
		vertex.OnNewList = true;
		Debug.Assert(tail != null);
		vertex.Previous = tail.Previous;
		vertex.Next = tail;
		if (tail.Previous != null)
			tail.Previous.Next = vertex;
		else
			State.VertexList = vertex;
		tail.Previous = vertex;
		State.VertexCount++;
	}

	public static bool CheckFlipped(Facet facet, bool allError)
	{
		double distance = 0;

		if (facet.Flipped)
			return false;
		DistanceToPlane(State.InteriorPoint, facet, ref distance);
		if ((allError && distance > -State.DistanceRoundoff) || (!allError && distance >= 0.0))
		{
			facet.Flipped = true;
			return false;
		}
		return true;
	}

	public static void DeleteFacet(Facet facet)
	{
		if (facet == State.ClosestGoodFacet)
			State.ClosestGoodFacet = null;
		RemoveFacet(facet);
		SetFree(ref facet.Neighbors);
		if (facet.Ridges != null)
			SetFree(ref facet.Ridges);
		SetFree(ref facet.Vertices);
		if (facet.OutsideSet != null)
			SetFree(ref facet.OutsideSet);
		if (facet.CoplanarSet != null)
			SetFree(ref facet.CoplanarSet);
	}

	public static void DeleteVisibleFacets()
	{
		Facet? visible, nextFacet;
		Vertex? vertex;
		int nextVertexIndex;
		int visibleCount = 0;

		for (visible = State.VisibleList; visible != null && visible.Visible;
					visible = nextFacet)
		{
			nextFacet = visible.Next;
			visibleCount++;
			DeleteFacet(visible);
		}
		if (visibleCount != State.VisibleCount)
		{
			PhysicsLog.Message($"qhull internal error (qh_deletevisible): qh num_visible {State.VisibleCount} is not number of visible facets {visibleCount}\n");
			ErrorExit(QhullError.Internal);
		}
		State.VisibleCount = 0;
		vertex = null; if (State.DeletedVertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)State.DeletedVertices.Elements[nextVertexIndex++].Value) != null;)
			DeleteVertex(vertex);
		Debug.Assert(State.DeletedVertices != null);
		SetTruncate(State.DeletedVertices, 0);
	}

	public static QhullSet IntersectFacets(Facet firstFacet, Facet secondFacet, ref int firstSkip, int prependCount)
	{
		QhullSet intersection;
		int dimension = Dimension, firstPosition, secondPosition;
		int firstNeighborCursor, secondNeighborCursor;

		firstNeighborCursor = 0;
		secondNeighborCursor = 0;
		firstPosition = secondPosition = 0;
		if (secondFacet == (Facet?)firstFacet.RequiredNeighbors.Elements[firstNeighborCursor++].Value)
			firstSkip = 0;
		else if (secondFacet == (Facet?)firstFacet.RequiredNeighbors.Elements[firstNeighborCursor++].Value)
			firstSkip = 1;
		else if (secondFacet == (Facet?)firstFacet.RequiredNeighbors.Elements[firstNeighborCursor++].Value)
			firstSkip = 2;
		else
		{
			for (firstPosition = 3; firstPosition < dimension; firstPosition++)
			{
				if (secondFacet == (Facet?)firstFacet.RequiredNeighbors.Elements[firstNeighborCursor++].Value)
				{
					firstSkip = firstPosition;
					break;
				}
			}
		}
		if (firstFacet != (Facet?)secondFacet.RequiredNeighbors.Elements[secondNeighborCursor++].Value
			&& firstFacet != (Facet?)secondFacet.RequiredNeighbors.Elements[secondNeighborCursor++].Value
			&& firstFacet != (Facet?)secondFacet.RequiredNeighbors.Elements[secondNeighborCursor++].Value)
		{
			for (secondPosition = 3; secondPosition < dimension; secondPosition++)
			{
				if (firstFacet == (Facet?)secondFacet.RequiredNeighbors.Elements[secondNeighborCursor++].Value)
				{
					break;
				}
			}
		}
		if (firstPosition >= dimension || secondPosition >= dimension)
		{
			PhysicsLog.Message($"qhull internal error (qh_facetintersect): f{firstFacet.Id} or f{secondFacet.Id} not in others neighbors\n");
			ErrorExit(QhullError.Internal);
		}
		intersection = NewSetDeleteNthSorted(firstFacet.RequiredVertices, Dimension, firstSkip, prependCount);
		return intersection;
	}

	public static uint ComputeHash(int hashSize, QhullSet? set, int size, int startIndex, object? skipElement)
	{
		int elementIndex = startIndex;
		nuint hash = 0, elementKey;
		int shift;

		Debug.Assert(set != null);
		switch (size - startIndex)
		{
			case 1:
				hash = ElementHashKey(set.Elements[elementIndex].Value) - ElementHashKey(skipElement);
				break;
			case 2:
				hash = ElementHashKey(set.Elements[elementIndex].Value) + ElementHashKey(set.Elements[elementIndex + 1].Value) - ElementHashKey(skipElement);
				break;
			case 3:
				hash = ElementHashKey(set.Elements[elementIndex].Value) + ElementHashKey(set.Elements[elementIndex + 1].Value) + ElementHashKey(set.Elements[elementIndex + 2].Value)
					- ElementHashKey(skipElement);
				break;
			case 4:
				hash = ElementHashKey(set.Elements[elementIndex].Value) + ElementHashKey(set.Elements[elementIndex + 1].Value) + ElementHashKey(set.Elements[elementIndex + 2].Value)
					+ ElementHashKey(set.Elements[elementIndex + 3].Value) - ElementHashKey(skipElement);
				break;
			case 5:
				hash = ElementHashKey(set.Elements[elementIndex].Value) + ElementHashKey(set.Elements[elementIndex + 1].Value) + ElementHashKey(set.Elements[elementIndex + 2].Value)
					+ ElementHashKey(set.Elements[elementIndex + 3].Value) + ElementHashKey(set.Elements[elementIndex + 4].Value) - ElementHashKey(skipElement);
				break;
			case 6:
				hash = ElementHashKey(set.Elements[elementIndex].Value) + ElementHashKey(set.Elements[elementIndex + 1].Value) + ElementHashKey(set.Elements[elementIndex + 2].Value)
					+ ElementHashKey(set.Elements[elementIndex + 3].Value) + ElementHashKey(set.Elements[elementIndex + 4].Value) + ElementHashKey(set.Elements[elementIndex + 5].Value)
					- ElementHashKey(skipElement);
				break;
			default:
				hash = 0;
				shift = 3;
				do
				{
					if ((elementKey = ElementHashKey(set.Elements[elementIndex++].Value)) != ElementHashKey(skipElement))
					{
						hash ^= (elementKey << shift) + (elementKey >> (32 - shift));
						shift += 3;
						if (shift >= 32)
							shift -= 32;
					}
				} while (set.Elements[elementIndex].Value != null);
				break;
		}
		hash %= (nuint)hashSize;
		return (uint)hash;
	}

	private static nuint ElementHashKey(object? element) => element == null ? 0 : (nuint)((Vertex)element).Id;

	public static Facet MakeNewFacet(QhullSet? vertices, bool topOrient, Facet horizon)
	{
		Facet newFacet;
		Vertex? vertex;
		int nextVertexIndex;

		vertex = null; if (vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if (!vertex.OnNewList)
			{
				RemoveVertex(vertex);
				AppendVertex(vertex);
			}
		}
		newFacet = NewFacet();
		newFacet.Vertices = vertices;
		newFacet.TopOrient = topOrient;
		SetAppend(ref newFacet.Neighbors, horizon);
		AppendFacet(newFacet);
		return newFacet;
	}

	public static void MakeNewPlanes()
	{
		Facet? newFacet;

		for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
		{
			if (!newFacet.MergeHorizon)
				SetFacetPlane(newFacet);
		}
		if (State.JoggleMax < RealMax / 2)
			if (State.MinVertexDistance > (-State.MaxNewVertexDistance)) State.MinVertexDistance = (-State.MaxNewVertexDistance);
	}

	public static Facet? MakeNewNonSimplicial(Facet visible, Vertex apex)
	{
		Ridge? ridge;
		int nextRidgeIndex;
		Facet? neighbor, newFacet = null, sameCycle;
		QhullSet? vertices;
		bool topOrient;

		ridge = null; if (visible.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)visible.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			neighbor = OtherFacet(ridge, visible);
			Debug.Assert(neighbor != null);
			if (neighbor.Visible)
			{
				if (neighbor.VisitId == State.VisitId)
				{
					SetFree(ref ridge.Vertices);
				}
			}
			else
			{
				topOrient = ridge.Top == visible;
				vertices = NewSet(Dimension);
				SetAppend(ref vertices, apex);
				SetAppendSet(ref vertices, ridge.Vertices);
				newFacet = MakeNewFacet(vertices, topOrient, neighbor);
				if (neighbor.Coplanar)
				{
					newFacet.MergeHorizon = true;
					if (!neighbor.Seen)
					{
						newFacet.Link.SameCycle = newFacet;
						neighbor.Link.NewCycle = newFacet;
					}
					else
					{
						sameCycle = neighbor.Link.NewCycle;
						Debug.Assert(sameCycle != null);
						newFacet.Link.SameCycle = sameCycle.Link.SameCycle;
						sameCycle.Link.SameCycle = newFacet;
					}
				}
				if (neighbor.Seen)
				{
					if (neighbor.Simplicial)
					{
						PhysicsLog.Message($"qhull internal error (qh_makenew_nonsimplicial): simplicial f{neighbor.Id} sharing two ridges with f{visible.Id}\n");
						ErrorExit(QhullError.Internal);
					}
					SetAppend(ref neighbor.Neighbors, newFacet);
				}
				else
					SetReplace(neighbor.RequiredNeighbors, visible, newFacet);
				if (neighbor.Simplicial)
				{
					SetDelete(neighbor.Ridges, ridge);
					SetFree(ref ridge.Vertices);
				}
				else
				{
					SetAppend(ref newFacet.Ridges, ridge);
					if (topOrient)
						ridge.Top = newFacet;
					else
						ridge.Bottom = newFacet;
				}
			}
			neighbor.Seen = true;
		}
		visible.RequiredRidges.Elements[0].Value = null;
		return newFacet;
	}

	public static Facet? MakeNewSimplicial(Facet visible, Vertex apex)
	{
		Facet? neighbor, newFacet = null;
		int nextNeighborIndex;
		QhullSet vertices;
		bool topOrient;
		int horizonSkip = 0;

		neighbor = null; if (visible.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)visible.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			if (!neighbor.Seen && !neighbor.Visible)
			{
				vertices = IntersectFacets(neighbor, visible, ref horizonSkip, 1);
				vertices.Elements[0].Value = apex;
				if (neighbor.TopOrient)
					topOrient = (horizonSkip & 0x1) != 0;
				else
					topOrient = ((horizonSkip & 0x1) ^ 0x1) != 0;
				newFacet = MakeNewFacet(vertices, topOrient, neighbor);
				if (neighbor.Coplanar)
				{
					newFacet.Link.SameCycle = newFacet;
					newFacet.MergeHorizon = true;
				}
				neighbor.RequiredNeighbors.Elements[horizonSkip].Value = newFacet;
			}
		}
		return newFacet;
	}

	public static void MatchNeighbor(Facet newFacet, int newSkip, int hashSize, ref int hashCount)
	{
		bool newFacetInChain = false;
		bool sameOrientation = false, isMatch;
		int hash, slot;
		Facet? facet, matchFacet;
		int skip = 0, matchSkip;

		hash = (int)ComputeHash(hashSize, newFacet.Vertices, Dimension, 1,
						   SetElementAt(newFacet.RequiredVertices, newSkip));
		Debug.Assert(State.HashTable != null);
		for (slot = hash; (facet = (Facet?)State.HashTable.Elements[slot].Value) != null;
			 slot = (++slot >= hashSize ? 0 : slot))
		{
			if (facet == newFacet)
			{
				newFacetInChain = true;
				continue;
			}
			if (MatchVertices(1, newFacet.RequiredVertices, newSkip, facet.RequiredVertices, ref skip, ref sameOrientation))
			{
				if (SetElementAt(newFacet.RequiredVertices, newSkip) ==
					SetElementAt(facet.RequiredVertices, skip))
				{
					PhysicsLog.Message($"qhull precision error: Vertex sets are the same for f{facet.Id} and f{newFacet.Id}.  Can not force output.\n");
					ErrorExit(QhullError.Precision);
				}
				isMatch = sameOrientation == (newFacet.TopOrient ^ facet.TopOrient);
				matchFacet = (Facet?)facet.RequiredNeighbors.Elements[skip].Value;
				if (isMatch && matchFacet == null)
				{
					facet.RequiredNeighbors.Elements[skip].Value = newFacet;
					newFacet.RequiredNeighbors.Elements[newSkip].Value = facet;
					hashCount--;
					return;
				}
				newFacet.RequiredNeighbors.Elements[newSkip].Value = DuplicateRidgeMarker;
				newFacet.DuplicateRidge = true;
				if (!newFacet.HasNormal)
					SetFacetPlane(newFacet);
				AddHash(newFacet, State.HashTable, hashSize, (uint)hash);
				hashCount++;
				if (!facet.HasNormal)
					SetFacetPlane(facet);
				if (matchFacet != DuplicateRidgeMarker)
				{
					facet.RequiredNeighbors.Elements[skip].Value = DuplicateRidgeMarker;
					facet.DuplicateRidge = true;
					if (!facet.HasNormal)
						SetFacetPlane(facet);
					if (matchFacet != null)
					{
						matchSkip = SetIndexOf(matchFacet.Neighbors, facet);
						matchFacet.RequiredNeighbors.Elements[matchSkip].Value = DuplicateRidgeMarker;
						matchFacet.DuplicateRidge = true;
						if (!matchFacet.HasNormal)
							SetFacetPlane(matchFacet);
						AddHash(matchFacet, State.HashTable, hashSize, (uint)hash);
						hashCount += 2;
					}
				}
				return;
			}
		}
		if (!newFacetInChain)
			State.HashTable.Elements[slot].Value = newFacet;
		hashCount++;
	}

	public static void MatchNewFacets()
	{
		int newCount = 0, hashCount = 0, newSkip;
		Facet? newFacet, neighbor;
		int dimension = Dimension, hashSize, neighborIndex, neighborCount;
		QhullSet? neighbors;

		for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
		{
			newCount++;
			neighbors = newFacet.Neighbors;
			Debug.Assert(neighbors != null);
			neighbors.Elements[neighbors.MaxSize].IntegerValue = dimension + 1;
			System.Array.Clear(neighbors.Elements, 1, dimension);
		}
		NewHashTable(newCount * (Dimension - 1));
		hashSize = SetSize(State.HashTable);
		for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
		{
			for (newSkip = 1; newSkip < Dimension; newSkip++)
				MatchNeighbor(newFacet, newSkip, hashSize, ref hashCount);
		}
		if (hashCount != 0)
		{
			for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
			{
				if (newFacet.DuplicateRidge)
				{
					neighbor = null; if (newFacet.Neighbors != null) for (neighborIndex = 0, neighbor = (Facet?)newFacet.Neighbors.Elements[0].Value,
						neighborCount = SetSize(newFacet.Neighbors); neighborIndex < neighborCount; neighbor = (Facet?)newFacet.Neighbors.Elements[++neighborIndex].Value)
					{
						if (neighbor == DuplicateRidgeMarker)
						{
							MatchDuplicates(newFacet, neighborIndex, hashSize, ref hashCount);
						}
					}
				}
			}
		}
		if (hashCount != 0)
		{
			PhysicsLog.Message($"qhull internal error (qh_matchnewfacets): {hashCount} neighbors did not match up\n");
			ErrorExit(QhullError.Internal);
		}
		SetFree(ref State.HashTable);
		for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
		{
			if (newFacet.HasNormal)
				CheckFlipped(newFacet, AllOption);
		}
	}

	public static bool MatchVertices(int startIndex, QhullSet firstVertices, int firstSkip, QhullSet secondVertices, ref int secondSkip, ref bool sameOrientation)
	{
		int firstCursor, secondCursor, secondSkipCursor = -1, firstSkipCursor;

		firstCursor = startIndex;
		secondCursor = startIndex;
		firstSkipCursor = firstSkip;
		do if (firstCursor != firstSkipCursor)
		{
			while (firstVertices.Elements[firstCursor].Value != secondVertices.Elements[secondCursor++].Value)
			{
				if (secondSkipCursor != -1)
					return false;
				secondSkipCursor = secondCursor;
			}
		} while (firstVertices.Elements[++firstCursor].Value != null);
		if (secondSkipCursor == -1)
			secondSkipCursor = ++secondCursor;
		secondSkip = (secondSkipCursor - 1);
		sameOrientation = (((nuint)firstSkip & 0x1) ^ ((nuint)secondSkip & 0x1)) == 0;
		return true;
	}

	public static Facet NewFacet()
	{
		Facet facet;

		facet = new Facet();
		facet.Id = State.NextFacetId++;
		facet.Neighbors = NewSet(Dimension);
		facet.FurthestDistance = 0.0;
		facet.MaxOutside = State.DistanceRoundoff;
		facet.Simplicial = true;
		facet.NewFacet = true;
		return facet;
	}

	public static Ridge NewRidge(Facet top, Facet bottom)
	{
		if (State.NextRidgeId == MaxId)
		{
			PhysicsLog.Message($"qhull warning: more than {MaxId} ridges.  Id field overflows and two ridges\nmay have the same identifier.  Otherwise output ok.\n");
		}
		return new Ridge(State.NextRidgeId++, top, bottom);
	}

	public static void RemoveFacet(Facet? facet)
	{
		Debug.Assert(facet != null);
		Facet? next = facet.Next, previous = facet.Previous;

		if (facet == State.NewFacetList)
			State.NewFacetList = next;
		if (facet == State.NextFacetToProcess)
			State.NextFacetToProcess = next;
		if (facet == State.VisibleList)
			State.VisibleList = next;
		if (previous != null)
		{
			previous.Next = next;
			Debug.Assert(next != null);
			next.Previous = previous;
		}
		else
		{
			State.FacetList = next;
			Debug.Assert(State.FacetList != null);
			State.FacetList.Previous = null;
		}
		State.FacetCount--;
	}

	public static void RemoveVertex(Vertex vertex)
	{
		Vertex? next = vertex.Next, previous = vertex.Previous;

		if (vertex == State.NewVertexList)
			State.NewVertexList = next;
		if (previous != null)
		{
			previous.Next = next;
			Debug.Assert(next != null);
			next.Previous = previous;
		}
		else
		{
			State.VertexList = vertex.Next;
			Debug.Assert(State.VertexList != null);
			State.VertexList.Previous = null;
		}
		State.VertexCount--;
	}

	public static void UpdateVertices()
	{
		Facet? newFacet = null, neighbor, visible;
		int nextNeighborIndex;
		Vertex? vertex;
		int nextVertexIndex;

		if (State.HasVertexNeighbors)
		{
			for (vertex = State.NewVertexList; vertex != null && vertex.Next != null; vertex = vertex.Next)
			{
				neighbor = null; if (vertex.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)vertex.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
				{
					if (neighbor.Visible)
						vertex.Neighbors.Elements[nextNeighborIndex - 1].Value = null;
				}
				SetCompact(vertex.Neighbors);
			}
			for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
			{
				vertex = null; if (newFacet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)newFacet.Vertices.Elements[nextVertexIndex++].Value) != null;)
					SetAppend(ref vertex.Neighbors, newFacet);
			}
			for (visible = State.VisibleList; visible != null && visible.Visible; visible = visible.Next)
			{
				vertex = null; if (visible.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)visible.Vertices.Elements[nextVertexIndex++].Value) != null;)
				{
					if (!vertex.OnNewList && !vertex.Deleted)
					{
						neighbor = null; if (vertex.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)vertex.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
						{
							if (!neighbor.Visible)
								break;
						}
						if (neighbor != null)
							SetDelete(vertex.Neighbors, visible);
						else
						{
							vertex.Deleted = true;
							SetAppend(ref State.DeletedVertices, vertex);
						}
					}
				}
			}
		}
		else
		{
			for (visible = State.VisibleList; visible != null && visible.Visible; visible = visible.Next)
			{
				vertex = null; if (visible.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)visible.Vertices.Elements[nextVertexIndex++].Value) != null;)
				{
					if (!vertex.OnNewList && !vertex.Deleted)
					{
						vertex.Deleted = true;
						SetAppend(ref State.DeletedVertices, vertex);
					}
				}
			}
		}
	}

	public static int GetPointId(double[]? point)
	{
		int id;

		if (point == null)
			id = NullPointId;
		else if (point == State.InteriorPoint)
			id = InteriorPointId;
		else if ((id = Array.IndexOf(State.Points, point, 0, State.PointCount)) >= 0)
		{
		}
		else if ((id = SetIndexOf(State.OtherPoints, PointAsElement(point))) != -1)
			id += State.PointCount;
		else
			id = UnknownPointId;
		return (int)id;
	}
	public static void AddHash(object? newElement, QhullSet hashTable, int hashSize, uint hash)
	{
		int slot;
		object? element;

		for (slot = (int)hash; (element = SetElementAt(hashTable, slot)) != null;
			 slot = (++slot >= hashSize ? 0 : slot))
		{
			if (element == newElement)
				break;
		}
		if (element == null)
			hashTable.Elements[slot].Value = newElement;
	}

	public static void CheckMaxOutside()
	{
		Facet? facet, bestFacet, neighbor;
		int nextNeighborIndex;
		double distance = 0, maxOutside, minVertex;
		bool unusedIsOutside = false;
		double[]? point;
		int pointId, pointCount;
		QhullSet? pointFacets, pointVertices;
		Vertex? vertex;

		maxOutside = minVertex = 0;
		if (State.HasVertexNeighbors)
		{
			pointVertices = GetPointVertices();
			for (vertex = State.VertexList; vertex != null && vertex.Next != null; vertex = vertex.Next)
			{
				neighbor = null; if (vertex.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)vertex.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
				{
					DistanceToPlane(vertex.Point, neighbor, ref distance);
					if (minVertex > distance) minVertex = distance;
				}
			}
			State.MinVertexDistance = minVertex;
			SetTemporaryFree(ref pointVertices);
		}
		pointFacets = GetPointFacets();
		facet = null; if (pointFacets != null) for (pointId = 0, facet = (Facet?)pointFacets.Elements[0].Value,
			pointCount = SetSize(pointFacets); pointId < pointCount; facet = (Facet?)pointFacets.Elements[++pointId].Value)
		{
			if (facet != null)
			{
				point = GetPoint(pointId);
				if (point == null)
					continue;
				bestFacet = FindBestFacet(point, facet, AllOption, false, noUpper: false,
					ref distance, false, ref unusedIsOutside);
				if (bestFacet != null && distance > maxOutside)
				{
					maxOutside = distance;
				}
			}
		}
		SetTemporaryFree(ref pointFacets);
		State.MaxOutside = maxOutside;
		RemoveNearInsidePoints();
		State.MaxOutsideDone = true;
	}

	public static void CheckConvex(Facet? facetList, int fault)
	{
		Facet? facet, neighbor;
		int nextNeighborIndex;
		Vertex? vertex;
		double distance = 0;
		double[] centrum;
		bool wasError = false, allSimplicial;
		int vertexIndex;

		if (facetList != null) for (facet = facetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet.Flipped)
			{
				PhysicsLog.Message($"qhull precision error: f{facet.Id} is flipped (interior point is outside)\n");
				wasError = true;
				continue;
			}
			if ((!facet.Simplicial))
				allSimplicial = false;
			else
			{
				allSimplicial = true;
				vertexIndex = 0;
				neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
				{
					vertex = (Vertex?)facet.RequiredVertices.Elements[vertexIndex++].Value;
					if (!neighbor.Simplicial)
					{
						allSimplicial = false;
						continue;
					}
					Debug.Assert(vertex != null);
					DistanceToPlane(vertex.Point, neighbor, ref distance);
					if (distance > -State.DistanceRoundoff)
					{
						if (fault == DataFault)
						{
							ErrorExit(QhullError.Singular);
						}
						if (distance > State.DistanceRoundoff)
						{
							wasError = true;
						}
						else {
							if (distance > 0)
							{
								wasError = true;
							}
						}
					}
				}
			}
			if (!allSimplicial)
			{
				if (State.CenterType == QhullCenter.Centrum)
				{
					if (!facet.HasCenter)
						facet.Center = GetCentrum(facet);
					centrum = facet.Center;
				}
				else
				{
					centrum = GetCentrum(facet);
				}
				neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
				{
					if (facet.Simplicial && neighbor.Simplicial)
						continue;
					DistanceToPlane(centrum, neighbor, ref distance);
					if (distance > State.DistanceRoundoff)
					{
						wasError = true;
					}
					else if (distance >= 0.0)
					{
						wasError = true;
					}
				}
			}
		}
		if (wasError)
			ErrorExit(QhullError.Precision);
	}

	public static void CheckFacet(Facet facet, bool newMerge, ref bool anyError)
	{
		Facet? neighbor;
		int nextNeighborIndex;
		Ridge? ridge;
		int nextRidgeIndex;
		Vertex? vertex;
		int nextVertexIndex;
		uint previousId = int.MaxValue;
		int neighborCount, vertexCount, ridgeCount = 0, ridgeVertexCount = 0;
		bool wasError = false;
		int facetSkip, neighborSkip;
		QhullSet? intersection;

		if (facet.Visible)
		{
			PhysicsLog.Message($"qhull internal error (qh_checkfacet): facet f{facet.Id} is on the visible_list\n");
			ErrorExit(QhullError.Internal);
		}
		if (!facet.HasNormal)
		{
			wasError = true;
		}
		SetCheck(facet.Vertices, "vertices for f", (int)facet.Id);
		SetCheck(facet.Ridges, "ridges for f", (int)facet.Id);
		SetCheck(facet.OutsideSet, "outsideset for f", (int)facet.Id);
		SetCheck(facet.CoplanarSet, "coplanarset for f", (int)facet.Id);
		SetCheck(facet.Neighbors, "neighbors for f", (int)facet.Id);
		vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
		{
			if (vertex.Deleted)
			{
				PhysicsLog.Message($"qhull internal error (qh_checkfacet): deleted vertex v{vertex.Id} in f{facet.Id}\n");
				wasError = true;
			}
			if (vertex.Id >= previousId)
			{
				PhysicsLog.Message($"qhull internal error (qh_checkfacet): vertices of f{facet.Id} are not in descending id order at v{vertex.Id}\n");
				wasError = true;
				break;
			}
			previousId = vertex.Id;
		}
		neighborCount = SetSize(facet.Neighbors);
		vertexCount = SetSize(facet.Vertices);
		ridgeCount = SetSize(facet.Ridges);
		if (facet.Simplicial)
		{
			if (vertexCount + neighborCount != 2 * Dimension
			&& !facet.Degenerate && !facet.Redundant)
			{
				PhysicsLog.Message($"qhull internal error (qh_checkfacet): for simplicial facet f{facet.Id}, #vertices {vertexCount} + #neighbors {neighborCount} != 2*qh hull_dim\n");
				wasError = true;
			}
		}
		else
		{
			if (!newMerge
			&& (vertexCount < Dimension || neighborCount < Dimension)
			&& !facet.Degenerate && !facet.Redundant)
			{
				PhysicsLog.Message($"qhull internal error (qh_checkfacet): for facet f{facet.Id}, #vertices {vertexCount} or #neighbors {neighborCount} < qh hull_dim\n");
				wasError = true;
			}
			if (ridgeCount < neighborCount
			|| (vertexCount != ridgeCount && !State.HasNewFacets))
			{
				if (!facet.Degenerate && !facet.Redundant)
				{
					PhysicsLog.Message($"qhull internal error (qh_checkfacet): for facet f{facet.Id}, #ridges {ridgeCount} < #neighbors {neighborCount} or (3-d) != #vertices {vertexCount} or (2-d) not all 2\n");
					wasError = true;
				}
			}
		}
		neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			if (neighbor == MergeRidgeMarker || neighbor == DuplicateRidgeMarker)
			{
				PhysicsLog.Message($"qhull internal error (qh_checkfacet): facet f{facet.Id} still has a MERGE or DUP neighbor\n");
				ErrorExit(QhullError.Internal);
			}
			neighbor.Seen = true;
		}
		neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
		{
			if (!SetContains(neighbor.Neighbors, facet))
			{
				PhysicsLog.Message($"qhull internal error (qh_checkfacet): facet f{facet.Id} has neighbor f{neighbor.Id}, but f{neighbor.Id} does not have neighbor f{facet.Id}\n");
				wasError = true;
			}
			if (!neighbor.Seen)
			{
				PhysicsLog.Message($"qhull internal error (qh_checkfacet): facet f{facet.Id} has a duplicate neighbor f{neighbor.Id}\n");
				wasError = true;
			}
			neighbor.Seen = false;
		}
		ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			SetCheck(ridge.Vertices, "vertices for r", (int)ridge.Id);
			ridge.Seen = false;
		}
		ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			if (ridge.Seen)
			{
				PhysicsLog.Message($"qhull internal error (qh_checkfacet): facet f{facet.Id} has a duplicate ridge r{ridge.Id}\n");
				wasError = true;
			}
			ridge.Seen = true;
			ridgeVertexCount = SetSize(ridge.Vertices);
			if (ridgeVertexCount != Dimension - 1)
			{
				PhysicsLog.Message($"qhull internal error (qh_checkfacet): ridge between f{ridge.Top.Id} and f{ridge.Bottom.Id} has {ridgeVertexCount} vertices\n");
				wasError = true;
			}
			neighbor = OtherFacet(ridge, facet);
			Debug.Assert(neighbor != null);
			neighbor.Seen = true;
			if (!SetContains(facet.Neighbors, neighbor))
			{
				PhysicsLog.Message($"qhull internal error (qh_checkfacet): for facet f{facet.Id}, neighbor f{neighbor.Id} of ridge r{ridge.Id} not in facet\n");
				wasError = true;
			}
		}
		if (!facet.Simplicial)
		{
			neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
			{
				if (!neighbor.Seen)
				{
					PhysicsLog.Message($"qhull internal error (qh_checkfacet): facet f{facet.Id} does not have a ridge for neighbor f{neighbor.Id}\n");
					wasError = true;
				}
				intersection = IntersectVertices(facet.Vertices, neighbor.Vertices);
				SetTemporaryPush(intersection);
				vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
				{
					vertex.Seen = false;
				}
				vertex = null; if (intersection != null) for (nextVertexIndex = 0; (vertex = (Vertex?)intersection.Elements[nextVertexIndex++].Value) != null;)
					vertex.Seen = true;
				ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
				{
					if (neighbor != OtherFacet(ridge, facet))
						continue;
					vertex = null; if (ridge.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)ridge.Vertices.Elements[nextVertexIndex++].Value) != null;)
					{
						if (!vertex.Seen)
						{
							PhysicsLog.Message($"qhull internal error (qh_checkfacet): vertex v{vertex.Id} in r{ridge.Id} not in f{facet.Id} intersect f{neighbor.Id}\n");
							ErrorExit(QhullError.Internal);
						}
					}
				}
				SetTemporaryFree(ref intersection);
			}
		}
		else
		{
			neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
			{
				if (neighbor.Simplicial)
				{
					facetSkip = (nextNeighborIndex - 1);
					neighborSkip = SetIndexOf(neighbor.Neighbors, facet);
					if (!SetEqualSkip(facet.RequiredVertices, facetSkip, neighbor.RequiredVertices, neighborSkip))
					{
						PhysicsLog.Message($"qhull internal error (qh_checkfacet): facet f{facet.Id} skip {facetSkip} and neighbor f{neighbor.Id} skip {neighborSkip} do not match \n");
						wasError = true;
					}
				}
			}
		}
		if (wasError)
		{
			anyError = true;
		}
	}

	public static void CheckPolygon(Facet? facetList)
	{
		Facet? facet;
		Vertex? vertex, vertexList;
		int nextVertexIndex;
		int facetCount = 0, vertexCount = 0, ridgeCount = 0;
		int totalVertexNeighbors = 0, totalVertices = 0;
		bool wasError = false, facetNextSeen = false, visibleListSeen = false;

		if (facetList != State.FacetList)
			facetNextSeen = true;
		if (facetList != null) for (facet = facetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet == State.VisibleList)
				visibleListSeen = true;
			if (!facet.Visible)
			{
				if (!facetNextSeen)
				{
					if (facet == State.NextFacetToProcess)
						facetNextSeen = true;
					else if (SetSize(facet.OutsideSet) != 0)
					{
						PhysicsLog.Message($"qhull internal error (qh_checkpolygon): f{facet.Id} has outside set before qh facet_next\n");
						ErrorExit(QhullError.Internal);
					}
				}
				facetCount++;
				CheckFacet(facet, false, ref wasError);
			}
		}
		if (State.VisibleList != null && !visibleListSeen && facetList == State.FacetList)
		{
			PhysicsLog.Message($"qhull internal error (qh_checkpolygon): visible list f{State.VisibleList.Id} no longer on facet list\n");
			ErrorExit(QhullError.Internal);
		}
		if (facetList == State.FacetList)
			vertexList = State.VertexList;
		else if (facetList == State.NewFacetList)
			vertexList = State.NewVertexList;
		else
			vertexList = null;
		for (vertex = vertexList; vertex != null && vertex.Next != null; vertex = vertex.Next)
		{
			vertex.Seen = false;
			vertex.VisitId = 0;
		}
		if (facetList != null) for (facet = facetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet.Visible)
				continue;
			if (facet.Simplicial)
				ridgeCount += Dimension;
			else
				ridgeCount += SetSize(facet.Ridges);
			vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			{
				vertex.VisitId++;
				if (!vertex.Seen)
				{
					vertex.Seen = true;
					vertexCount++;
					if (GetPointId(vertex.Point) == UnknownPointId)
					{
						PhysicsLog.Message($"qhull internal error (qh_checkpolygon): unknown point for vertex v{vertex.Id}\n");
						wasError = true;
					}
				}
			}
		}
		State.VertexVisitId += (uint)facetCount;
		if (facetList == State.FacetList)
		{
			if (facetCount != State.FacetCount - State.VisibleCount)
			{
				PhysicsLog.Message($"qhull internal error (qh_checkpolygon): actual number of facets is {facetCount}, cumulative facet count is {State.FacetCount - State.VisibleCount}\n");
				wasError = true;
			}
			State.VertexVisitId++;
			if (State.HasVertexNeighbors)
			{
				for (vertex = State.VertexList; vertex != null && vertex.Next != null; vertex = vertex.Next)
				{
					SetCheck(vertex.Neighbors, "neighbors for v", (int)vertex.Id);
					if (vertex.Deleted)
						continue;
					totalVertexNeighbors += SetSize(vertex.Neighbors);
				}
				if (facetList != null) for (facet = facetList; facet != null && facet.Next != null; facet = facet.Next)
					totalVertices += SetSize(facet.Vertices);
				if (totalVertexNeighbors != totalVertices)
				{
					PhysicsLog.Message($"qhull internal error (qh_checkpolygon): vertex neighbors inconsistent.  Totvneighbors {totalVertexNeighbors}, totvertices {totalVertices}\n");
					wasError = true;
				}
			}
			if (vertexCount != State.VertexCount - SetSize(State.DeletedVertices))
			{
				PhysicsLog.Message($"qhull internal error (qh_checkpolygon): actual number of vertices is {vertexCount}, cumulative vertex count is {State.VertexCount - SetSize(State.DeletedVertices)}\n");
				wasError = true;
			}
			if (vertexCount + facetCount - ridgeCount / 2 != 2)
			{
				PhysicsLog.Message($"qhull internal error (qh_checkpolygon): #vertices {vertexCount} + #facets {facetCount} - #edges {ridgeCount / 2} != 2\n");
				wasError = true;
			}
		}
		if (wasError)
			ErrorExit(QhullError.Internal);
	}

	public static void ClearCenters(QhullCenter centerType)
	{
		Facet? facet;

		if (State.CenterType != centerType)
		{
			for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
			{
				if (State.CenterType == QhullCenter.Voronoi)
				{
					if (facet.HasCenter)
					{
						facet.ClearCenter();
					}
				}
				else
				{
					if (facet.HasCenter)
					{
						facet.ClearCenter();
					}
				}
			}
			State.CenterType = centerType;
		}
	}

	public static void CreateSimplex(QhullSet? vertices)
	{
		Facet? facet = null, newFacet;
		bool topOrient = true;
		int vertexIndex, vertexCount, neighborIndex;
		QhullSet? newFacets = SetTemporary(Dimension + 1);
		Vertex? vertex;

		State.FacetList = State.NewFacetList = State.FacetTail = NewFacet();
		State.FacetCount = State.VertexCount = 0;
		State.VertexList = State.NewVertexList = State.VertexTail = NewVertex(null);
		vertex = null; if (vertices != null) for (vertexIndex = 0, vertex = (Vertex?)vertices.Elements[0].Value,
			vertexCount = SetSize(vertices); vertexIndex < vertexCount; vertex = (Vertex?)vertices.Elements[++vertexIndex].Value)
		{
			newFacet = NewFacet();
			newFacet.Vertices = NewSetDeleteNthSorted(vertices, vertexCount,
								vertexIndex, 0);
			newFacet.TopOrient = topOrient;
			AppendFacet(newFacet);
			newFacet.NewFacet = true;
			AppendVertex(vertex);
			SetAppend(ref newFacets, newFacet);
			topOrient ^= true;
		}
		for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
		{
			neighborIndex = 0;
			if (State.NewFacetList != null) for (facet = State.NewFacetList; facet != null && facet.Next != null; facet = facet.Next)
			{
				if (facet != newFacet)
					newFacet.RequiredNeighbors.Elements[neighborIndex++].Value = facet;
			}
			SetTruncate(newFacet.RequiredNeighbors, Dimension);
		}
		SetTemporaryFree(ref newFacets);
	}

	public static void DeleteRidge(Ridge ridge)
	{
		SetDelete(ridge.Top.Ridges, ridge);
		SetDelete(ridge.Bottom.Ridges, ridge);
		SetFree(ref ridge.Vertices);
	}

	public static void DeleteVertex(Vertex vertex)
	{
		RemoveVertex(vertex);
		SetFree(ref vertex.Neighbors);
	}

	public static QhullSet? GetFacet3DVertices(Facet facet)
	{
		Ridge? ridge, firstRidge;
		Vertex? vertex = null;
		int vertexCount, projectedCount = 0;
		QhullSet? vertices;

		vertexCount = SetSize(facet.Vertices);
		vertices = SetTemporary(vertexCount);
		if (facet.Simplicial)
		{
			if (vertexCount != 3)
			{
				PhysicsLog.Message($"qhull internal error (qh_facet3vertex): only {vertexCount} vertices for simplicial facet f{facet.Id}\n");
				ErrorExit(QhullError.Internal);
			}
			SetAppend(ref vertices, SetFirst(facet.RequiredVertices));
			if (facet.TopOrient ^ OrientClockwise)
				SetAppend(ref vertices, SetSecond(facet.RequiredVertices));
			else
				SetAddNth(ref vertices, 0, SetSecond(facet.RequiredVertices));
			Debug.Assert(facet.Vertices != null);
			SetAppend(ref vertices, SetElementAt(facet.Vertices, 2));
		}
		else
		{
			ridge = firstRidge = (Ridge?)SetFirst(facet.RequiredRidges);
			while ((ridge = NextRidge3D(ridge, facet, ref vertex)) != null)
			{
				SetAppend(ref vertices, vertex);
				if (++projectedCount > vertexCount || ridge == firstRidge)
					break;
			}
			if (ridge == null || projectedCount != vertexCount)
			{
				PhysicsLog.Message($"qhull internal error (qh_facet3vertex): ridges for facet {facet.Id} don't match up.  got at least {projectedCount}\n");
				ErrorExit(QhullError.Internal);
			}
		}
		return vertices;
	}

	public static void SelectFurthestNext()
	{
		Facet? facet, bestFacet = null;
		double distance, bestDistance = -RealMax;

		for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet.OutsideSet != null)
			{
				distance = facet.FurthestDistance;
				if (distance > bestDistance)
				{
					bestFacet = facet;
					bestDistance = distance;
				}
			}
		}
		if (bestFacet != null)
		{
			RemoveFacet(bestFacet);
			PrependFacet(bestFacet, ref State.NextFacetToProcess);
		}
	}

	public static void MoveFurthestOutsideLast(Facet facet)
	{
		double[]? point, bestPoint = null;
		int nextPointIndex;
		double distance = 0, bestDistance = -RealMax;

		point = null; if (facet.OutsideSet != null) for (nextPointIndex = 0; (point = ElementAsPoint(facet.OutsideSet.Elements[nextPointIndex++].Value)) != null;)
		{
			DistanceToPlane(point, facet, ref distance);
			if (distance > bestDistance)
			{
				bestPoint = point;
				bestDistance = distance;
			}
		}
		if (bestPoint != null)
		{
			SetDelete(facet.OutsideSet, PointAsElement(bestPoint));
			SetAppend(ref facet.OutsideSet, PointAsElement(bestPoint));
			facet.FurthestDistance = bestDistance;
		}
		facet.NotFurthest = false;
	}

	public static void ReportInfiniteLoop()
	{
		PhysicsLog.Message("qhull internal error (qh_infiniteloop): potential infinite loop detected\n");
		ErrorExit(QhullError.Internal);
	}

	public static void InitializeBuild()
	{
		QhullSet? maxPoints, vertices;

		State.NextFacetId = State.NextVertexId = State.NextRidgeId = 0;
		State.VisitId = State.VertexVisitId = 0;
		State.MaxOutsideDone = false;

		maxPoints = ComputeMaxMin(State.Points, State.PointCount, Dimension);
		DetermineRoundoff();
		vertices = CreateInitialVertices(Dimension, State.Points, State.PointCount);
		BuildInitialHull(vertices);
		PartitionAll(vertices, State.Points, State.PointCount);
		ResetLists();
		State.NextFacetToProcess = State.FacetList;
		SelectFurthestNext();
		State.MaxCosine = RealMax;
		State.CentrumRadius = State.PremergeCentrum;
		SetTemporaryFree(ref vertices);
		SetTemporaryFree(ref maxPoints);
	}

	public static void BuildInitialHull(QhullSet? vertices)
	{
		Facet? facet, firstFacet, neighbor;
		int nextNeighborIndex;
		double distance = 0, angle, minAngle = RealMax;

		CreateSimplex(vertices);
		ResetLists();
		State.NextFacetToProcess = State.FacetList;
		State.InteriorPoint = GetCenter(vertices);
		firstFacet = State.FacetList;
		SetFacetPlane(firstFacet);
		DistanceToPlane(State.InteriorPoint, firstFacet, ref distance);
		if (distance > 0)
		{
			for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
				facet.TopOrient ^= true;
		}
		for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
			SetFacetPlane(facet);
		for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (!CheckFlipped(facet, AllOption))
			{
				facet.Flipped = false;
				for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
				{
					facet.TopOrient ^= true;
					OrientOutside(facet);
				}
				break;
			}
		}
		for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (!CheckFlipped(facet, allError: false))
			{
				ErrorExit(QhullError.Singular);
			}
			neighbor = null; if (facet.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)facet.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
			{
				angle = GetAngle(facet.Normal, neighbor.Normal);
				if (minAngle > angle) minAngle = angle;
			}
		}
		if (minAngle < MaxNarrowCosine)
		{
			State.NarrowHull = true;
		}
		CheckPolygon(State.FacetList);
		CheckConvex(State.FacetList, DataFault);
	}

	public static QhullSet? CreateInitialVertices(int dimension, double[][] points, int pointCount)
	{
		double[]? point;
		int nextPointIndex;
		QhullSet? vertices, simplex;

		vertices = SetTemporary(dimension + 1);
		simplex = SetTemporary(dimension + 1);
		FindMaxSimplex(dimension, null, points, pointCount, ref simplex);
		point = null; if (simplex != null) for (nextPointIndex = 0; (point = ElementAsPoint(simplex.Elements[nextPointIndex++].Value)) != null;)
			SetAddNth(ref vertices, 0, NewVertex(point));
		SetTemporaryFree(ref simplex);
		return vertices;
	}

	public static Vertex MakeNewFacets(double[] point)
	{
		Facet? visible, newFacet = null, nonSimplicialNewFacet = null, neighbor;
		int nextNeighborIndex;
		Vertex apex;

		State.NewFacetList = State.FacetTail;
		State.NewVertexList = State.VertexTail;
		apex = NewVertex(point);
		AppendVertex(apex);
		State.VisitId++;
		State.HasNewFacets = true;
		for (visible = State.VisibleList; visible != null && visible.Visible; visible = visible.Next)
		{
			neighbor = null; if (visible.Neighbors != null) for (nextNeighborIndex = 0; (neighbor = (Facet?)visible.Neighbors.Elements[nextNeighborIndex++].Value) != null;)
				neighbor.Seen = false;
			if (visible.Ridges != null)
			{
				visible.VisitId = State.VisitId;
				nonSimplicialNewFacet = MakeNewNonSimplicial(visible, apex);
			}
			if (visible.Simplicial)
				newFacet = MakeNewSimplicial(visible, apex);
			if (nonSimplicialNewFacet != null)
				newFacet = nonSimplicialNewFacet;
			if (newFacet != null)
				visible.Link.Replacement = newFacet;
			visible.RequiredNeighbors.Elements[0].Value = null;
		}
		return apex;
	}

	public static void MatchDuplicates(Facet duplicateFacet, int duplicateSkip, int hashSize, ref int hashCount)
	{
		bool sameOrientation = false, isMatch;
		int hash, slot;
		Facet? facet, newFacet, bestMatch = null, bestMatchPartner = null, nextFacet;
		int skip = 0, newSkip, nextSkip = 0, bestMatchSkip = 0, bestPartnerSkip = 0, pass;
		double maxDistance = -RealMax, minDistance, reverseDistance, low = 0, high = 0;

		hash = (int)ComputeHash(hashSize, duplicateFacet.Vertices, Dimension, 1,
						   SetElementAt(duplicateFacet.RequiredVertices, duplicateSkip));
		for (pass = 0; pass < 2; pass++)
		{
			State.VisitId++;
			for (newFacet = duplicateFacet, newSkip = duplicateSkip; newFacet != null; newFacet = nextFacet, newSkip = nextSkip)
			{
				nextFacet = null;
				newFacet.VisitId = State.VisitId;
				Debug.Assert(State.HashTable != null);
				for (slot = hash; (facet = (Facet?)State.HashTable.Elements[slot].Value) != null;
					 slot = (++slot >= hashSize ? 0 : slot))
				{
					if (!facet.DuplicateRidge || facet.VisitId == State.VisitId)
						continue;
					if (MatchVertices(1, newFacet.RequiredVertices, newSkip, facet.RequiredVertices, ref skip, ref sameOrientation))
					{
						isMatch = sameOrientation == (newFacet.TopOrient ^ facet.TopOrient);
						if ((Facet?)facet.RequiredNeighbors.Elements[skip].Value != DuplicateRidgeMarker)
						{
							if (pass == 0)
							{
								PhysicsLog.Message($"qhull internal error (qh_matchduplicates): missing dupridge at f{facet.Id} skip {skip} for new f{newFacet.Id} skip {newSkip} hash {hash}\n");
								ErrorExit(QhullError.Internal);
							}
						}
						else if (isMatch && pass != 0)
						{
							if ((Facet?)newFacet.RequiredNeighbors.Elements[newSkip].Value == DuplicateRidgeMarker)
							{
								facet.RequiredNeighbors.Elements[skip].Value = newFacet;
								newFacet.RequiredNeighbors.Elements[newSkip].Value = MergeRidgeMarker;
								hashCount -= 2;
							}
						}
						else if (isMatch)
						{
							minDistance = GetDistance(facet, newFacet, ref low, ref high);
							reverseDistance = GetDistance(newFacet, facet, ref low, ref high);
							if (minDistance > reverseDistance) minDistance = reverseDistance;
							if (minDistance > maxDistance)
							{
								maxDistance = minDistance;
								bestMatch = facet;
								bestMatchSkip = skip;
								bestMatchPartner = newFacet;
								bestPartnerSkip = newSkip;
							}
						}
						else
						{
							nextFacet = facet;
							nextSkip = skip;
						}
					}
				}
			}
			if (pass == 0)
			{
				if (bestMatch == null)
				{
					PhysicsLog.Message($"qhull internal error (qh_matchduplicates): no maximum match at duplicate f{duplicateFacet.Id} skip {duplicateSkip} at hash {hash}\n");
					ErrorExit(QhullError.Internal);
				}
				bestMatch.RequiredNeighbors.Elements[bestMatchSkip].Value = bestMatchPartner;
				Debug.Assert(bestMatchPartner != null);
				bestMatchPartner.RequiredNeighbors.Elements[bestPartnerSkip].Value = bestMatch;
				hashCount -= 2;
			}
		}
	}

	public static void RemoveNearInsidePoints()
	{
		Facet? facet;

		for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet.CoplanarSet != null)
				SetFree(ref facet.CoplanarSet);
		}
	}

	public static int NewHashTable(int newSize)
	{
		int size;

		size = ((newSize + 1) * HashFactor) | 0x1;
		while (true)
		{
			if ((size % 3) != 0 && (size % 5) != 0)
				break;
			size += 2;
		}
		State.HashTable = NewSet(size);
		SetZero(State.HashTable, 0, size);
		return size;
	}

	public static Vertex NewVertex(double[]? point)
	{
		Vertex vertex;

		vertex = new Vertex();
		if (State.NextVertexId == MaxId)
		{
			PhysicsLog.Message($"qhull input error: more than {MaxId} vertices.  Id field overflows and two vertices\nmay have the same identifier.  Vertices not sorted correctly.\n");
			ErrorExit(QhullError.Input);
		}
		vertex.Id = State.NextVertexId++;
		if (point != null) vertex.Point = point;
		return vertex;
	}

	public static Ridge? NextRidge3D(Ridge? fromRidge, Facet facet, ref Vertex? nextVertex)
	{
		Vertex? fromVertex, vertex, otherVertex;
		Ridge? ridge;
		int nextRidgeIndex;

		Debug.Assert(fromRidge != null);
		if ((fromRidge.Top == facet) ^ OrientClockwise)
			fromVertex = (Vertex?)SetSecond(fromRidge.RequiredVertices);
		else
			fromVertex = (Vertex?)SetFirst(fromRidge.RequiredVertices);
		ridge = null; if (facet.Ridges != null) for (nextRidgeIndex = 0; (ridge = (Ridge?)facet.Ridges.Elements[nextRidgeIndex++].Value) != null;)
		{
			if (ridge == fromRidge)
				continue;
			if ((ridge.Top == facet) ^ OrientClockwise)
			{
				otherVertex = (Vertex?)SetSecond(ridge.RequiredVertices);
				vertex = (Vertex?)SetFirst(ridge.RequiredVertices);
			}
			else
			{
				vertex = (Vertex?)SetSecond(ridge.RequiredVertices);
				otherVertex = (Vertex?)SetFirst(ridge.RequiredVertices);
			}
			if (vertex == fromVertex)
			{
				nextVertex = otherVertex;
				return ridge;
			}
		}
		return null;
	}

	public static void MoveOutsideToCoplanar()
	{
		double[]? point;
		int nextPointIndex;
		Facet? facet;
		double distance = 0;

		for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			point = null; if (facet.OutsideSet != null) for (nextPointIndex = 0; (point = ElementAsPoint(facet.OutsideSet.Elements[nextPointIndex++].Value)) != null;)
			{
				State.OutsideCount--;
				DistanceToPlane(point, facet, ref distance);
				PartitionCoplanar(point, facet, distance);
			}
			SetFree(ref facet.OutsideSet);
		}
	}

	public static void StoreAtPointId(QhullSet set, double[] point, object? element)
	{
		int id, size;

		size = SetSizeUnchecked(set);
		if ((id = GetPointId(point)) < 0)
			PhysicsLog.Message($"qhull internal warning (point_add): unknown point id {id}\n");
		else if (id >= size)
		{
			PhysicsLog.Message($"qhull internal errror (point_add): point p{id} is out of bounds ({size})\n");
			ErrorExit(QhullError.Internal);
		}
		else
			set.Elements[id].Value = element;
	}

	public static void PrependFacet(Facet facet, ref Facet? facetList)
	{
		Facet? previousFacet, listHead = facetList;

		Debug.Assert(listHead != null);
		previousFacet = listHead.Previous;
		facet.Previous = previousFacet;
		if (previousFacet != null)
			previousFacet.Next = facet;
		listHead.Previous = facet;
		facet.Next = facetList;
		if (State.FacetList == listHead)
			State.FacetList = facet;
		if (State.NextFacetToProcess == listHead)
			State.NextFacetToProcess = facet;
		facetList = facet;
		State.FacetCount++;
	}

	public static void ResetLists()
	{
		Vertex? vertex;
		Facet? newFacet, visible;

		for (vertex = State.NewVertexList; vertex != null && vertex.Next != null; vertex = vertex.Next)
			vertex.OnNewList = false;
		State.NewVertexList = null;
		for (newFacet = State.NewFacetList; newFacet != null && newFacet.Next != null; newFacet = newFacet.Next)
			newFacet.NewFacet = false;
		State.NewFacetList = null;
		for (visible = State.VisibleList; visible != null && visible.Visible; visible = visible.Next)
		{
			visible.Link.Replacement = null;
			visible.Visible = false;
		}
		State.VisibleList = null;
		State.VisibleCount = 0;
		State.HasNewFacets = false;
	}

	public static QhullSet? IntersectVertices(QhullSet? firstVertices, QhullSet? secondVertices)
	{
		QhullSet? intersection = NewSet(Dimension - 1);
		int firstIndex = 0;
		int secondIndex = 0;

		Debug.Assert(firstVertices != null && secondVertices != null);
		while (firstVertices.Elements[firstIndex].Value != null && secondVertices.Elements[secondIndex].Value != null)
		{
			if (firstVertices.Elements[firstIndex].Value == secondVertices.Elements[secondIndex].Value)
			{
				SetAppend(ref intersection, firstVertices.Elements[firstIndex].Value);
				firstIndex++; secondIndex++;
			}
			else
			{
				if (((Vertex)firstVertices.Elements[firstIndex].Value!).Id > ((Vertex)secondVertices.Elements[secondIndex].Value!).Id)
					firstIndex++;
				else
					secondIndex++;
			}
		}
		return intersection;
	}

	public static void ComputeVertexNeighbors()
	{
		Facet? facet;
		Vertex? vertex;
		int nextVertexIndex;

		if (State.HasVertexNeighbors)
			return;
		State.VertexVisitId++;
		for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			if (facet.Visible)
				continue;
			vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			{
				if (vertex.VisitId != State.VertexVisitId)
				{
					vertex.VisitId = State.VertexVisitId;
					vertex.Neighbors = NewSet(Dimension);
				}
				SetAppend(ref vertex.Neighbors, facet);
			}
		}
		State.HasVertexNeighbors = true;
	}

	public static double[]? GetPoint(int id)
	{
		if (id < 0)
			return null;
		if (id < State.PointCount)
			return State.Points[id];
		id -= State.PointCount;
		if (State.OtherPoints is { } otherPoints && id < SetSize(otherPoints))
			return ElementAsPoint(SetElementAt(otherPoints, id));
		return null;
	}

	public static QhullSet GetPointFacets()
	{
		int pointCount = State.PointCount + SetSize(State.OtherPoints);
		QhullSet facets;
		Facet? facet;
		Vertex? vertex;
		int nextVertexIndex;
		double[]? point;
		int nextPointIndex;

		facets = SetTemporary(pointCount);
		SetZero(facets, 0, pointCount);
		State.VertexVisitId++;
		for (facet = State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			vertex = null; if (facet.Vertices != null) for (nextVertexIndex = 0; (vertex = (Vertex?)facet.Vertices.Elements[nextVertexIndex++].Value) != null;)
			{
				if (vertex.VisitId != State.VertexVisitId)
				{
					vertex.VisitId = State.VertexVisitId;
					StoreAtPointId(facets, vertex.Point, facet);
				}
			}
			point = null; if (facet.CoplanarSet != null) for (nextPointIndex = 0; (point = ElementAsPoint(facet.CoplanarSet.Elements[nextPointIndex++].Value)) != null;)
				StoreAtPointId(facets, point, facet);
			point = null; if (facet.OutsideSet != null) for (nextPointIndex = 0; (point = ElementAsPoint(facet.OutsideSet.Elements[nextPointIndex++].Value)) != null;)
				StoreAtPointId(facets, point, facet);
		}
		return facets;
	}

	public static QhullSet GetPointVertices()
	{
		int pointCount = State.PointCount + SetSize(State.OtherPoints);
		QhullSet vertices;
		Vertex? vertex;

		vertices = SetTemporary(pointCount);
		SetZero(vertices, 0, pointCount);
		for (vertex = State.VertexList; vertex != null && vertex.Next != null; vertex = vertex.Next)
			StoreAtPointId(vertices, vertex.Point, vertex);
		return vertices;
	}

	public static void SetAddNth(ref QhullSet? setReference, int position, object? newElement)
	{
		int oldSize, remaining;
		int fromIndex, toIndex;

		if (setReference == null || setReference.Elements[setReference.MaxSize].IntegerValue == 0)
		{
			SetEnlarge(ref setReference);
		}
		QhullSet set = setReference;
		oldSize = set.Elements[set.MaxSize].IntegerValue - 1;
		if (position < 0 || position > oldSize)
		{
			PhysicsLog.Message($"qhull internal error (qh_setaddnth): nth {position} is out-of-bounds for set:\n");
			ErrorExit(QhullError.Internal);
		}
		set.Elements[set.MaxSize].IntegerValue++;
		fromIndex = oldSize;
		toIndex = fromIndex + 1;
		for (remaining = oldSize - position + 1; remaining-- != 0;)
			set.Elements[toIndex--].Value = set.Elements[fromIndex--].Value;
		set.Elements[toIndex].Value = newElement;
	}

	public static void SetAppend(ref QhullSet? setReference, object? newElement)
	{
		int endIndex;

		if (newElement == null)
			return;
		if (setReference == null || setReference.Elements[setReference.MaxSize].IntegerValue == 0)
		{
			SetEnlarge(ref setReference);
		}
		QhullSet set = setReference;
		set.Elements[endIndex = (set.Elements[set.MaxSize].IntegerValue++ - 1)].Value = newElement;
		set.Elements[++endIndex].Value = null;
	}

	public static void SetAppendSet(ref QhullSet? setReference, QhullSet? appendedSet)
	{
		int appendedSize, size;
		QhullSet? oldSet;

		if (appendedSet == null)
			return;
		appendedSize = SetSizeUnchecked(appendedSet);
		if (setReference == null)
			setReference = NewSet(appendedSize);
		if ((size = setReference.Elements[setReference.MaxSize].IntegerValue) == 0)
			size = setReference.MaxSize;
		else
			size--;
		if (size + appendedSize > setReference.MaxSize)
		{
			oldSet = setReference;
			setReference = SetCopy(oldSet, appendedSize);
			SetFree(ref oldSet);
		}
		setReference.Elements[setReference.MaxSize].IntegerValue = size + appendedSize + 1;
		if (appendedSize > 0)
			System.Array.Copy(appendedSet.Elements, 0, setReference.Elements, size, appendedSize + 1);
	}

	public static void SetAppendSecondLast(ref QhullSet? setReference, object? newElement)
	{
		int endIndex, lastIndex;

		if (setReference == null || setReference.Elements[setReference.MaxSize].IntegerValue == 0)
		{
			SetEnlarge(ref setReference);
		}
		QhullSet set = setReference;
		endIndex = set.Elements[set.MaxSize].IntegerValue++ - 1;
		lastIndex = endIndex - 1;
		set.Elements[endIndex++].Value = set.Elements[lastIndex].Value;
		set.Elements[endIndex].Value = null;
		set.Elements[lastIndex].Value = newElement;
	}

	public static void SetCheck(QhullSet? set, string typeName, int id)
	{
		int maxSize, size;
		bool wasError = false;

		if (set == null)
			return;
		size = SetSizeUnchecked(set);
		maxSize = set.MaxSize;
		if (size > maxSize || maxSize == 0)
		{
			PhysicsLog.Message($"qhull internal error (qh_setcheck): actual size {size} of {typeName}{id} is greater than max size {maxSize}\n");
			wasError = true;
		}
		else if (set.Elements[size].Value != null)
		{
			PhysicsLog.Message($"qhull internal error (qh_setcheck): {typeName}{id} (size {maxSize} max {size - 1}) is not null terminated.\n");
			wasError = true;
		}
		if (wasError)
		{
			ErrorExit(QhullError.Internal);
		}
	}

	public static void SetCompact(QhullSet? set)
	{
		int size;
		int destinationIndex, elementIndex, endIndex, firstIndex;

		if (set == null)
			return;
		size = SetSizeUnchecked(set);
		destinationIndex = elementIndex = firstIndex = 0;
		endIndex = destinationIndex + size;
		while (true)
		{
			if ((set.Elements[destinationIndex++].Value = set.Elements[elementIndex++].Value) == null)
			{
				destinationIndex--;
				if (elementIndex > endIndex)
					break;
			}
		}
		SetTruncate(set, destinationIndex - firstIndex);
	}

	public static QhullSet SetCopy(QhullSet set, int extraSlots)
	{
		QhullSet newSet;
		int size;

		if (extraSlots < 0)
			extraSlots = 0;
		size = SetSizeUnchecked(set);
		newSet = NewSet(size + extraSlots);
		newSet.Elements[newSet.MaxSize].IntegerValue = size + 1;
		System.Array.Copy(set.Elements, 0, newSet.Elements, 0, size + 1);
		return newSet;
	}

	public static object? SetDelete(QhullSet? set, object? oldElement)
	{
		int elementIndex, lastIndex;

		if (set == null)
			return null;
		elementIndex = 0;
		while (set.Elements[elementIndex].Value != oldElement && set.Elements[elementIndex].Value != null)
			elementIndex++;
		if (set.Elements[elementIndex].Value != null)
		{
			DecrementActualSize(set);
			lastIndex = set.Elements[set.MaxSize].IntegerValue - 1;
			set.Elements[elementIndex].Value = set.Elements[lastIndex].Value;
			set.Elements[lastIndex].Value = null;
			return oldElement;
		}
		return null;
	}

	private static void DecrementActualSize(QhullSet set)
	{
		if ((set.Elements[set.MaxSize].IntegerValue--) == 0)
			set.Elements[set.MaxSize].IntegerValue = set.MaxSize;
	}

	public static object? SetDeleteLast(QhullSet? set)
	{
		int sizePlusOne;
		int maxSize;
		object? lastElement;

		if (set == null || set.Elements[0].Value == null)
			return null;
		if ((sizePlusOne = set.Elements[set.MaxSize].IntegerValue) != 0)
		{
			lastElement = set.Elements[sizePlusOne - 2].Value;
			set.Elements[sizePlusOne - 2].Value = null;
			set.Elements[set.MaxSize].IntegerValue--;
		}
		else
		{
			maxSize = set.MaxSize;
			lastElement = set.Elements[maxSize - 1].Value;
			set.Elements[maxSize - 1].Value = null;
			set.Elements[set.MaxSize].IntegerValue = maxSize;
		}
		return lastElement;
	}

	public static object? SetDeleteNth(QhullSet set, int position)
	{
		int elementIndex, lastIndex;
		object? element;

		elementIndex = position;
		DecrementActualSize(set);
		if (position < 0 || position >= set.Elements[set.MaxSize].IntegerValue)
		{
			PhysicsLog.Message($"qhull internal error (qh_setaddnth): nth {position} is out-of-bounds for set:\n");
			ErrorExit(QhullError.Internal);
		}
		lastIndex = set.Elements[set.MaxSize].IntegerValue - 1;
		element = set.Elements[elementIndex].Value;
		set.Elements[elementIndex].Value = set.Elements[lastIndex].Value;
		set.Elements[lastIndex].Value = null;
		return element;
	}

	public static object? SetDeleteNthSorted(QhullSet set, int position)
	{
		int toIndex, fromIndex;
		object? element;

		if (position < 0 || (set.Elements[set.MaxSize].IntegerValue != 0 && position >= set.Elements[set.MaxSize].IntegerValue - 1) || position >= set.MaxSize)
		{
			PhysicsLog.Message($"qhull internal error (qh_setaddnth): nth {position} is out-of-bounds for set:\n");
			ErrorExit(QhullError.Internal);
		}
		toIndex = position;
		element = set.Elements[toIndex].Value;
		fromIndex = toIndex + 1;
		while ((set.Elements[toIndex++].Value = set.Elements[fromIndex++].Value) != null)
			;
		DecrementActualSize(set);
		return element;
	}

	public static object? SetDeleteSorted(QhullSet? set, object? oldElement)
	{
		int toIndex, fromIndex;

		if (set == null)
			return null;
		toIndex = 0;
		while (set.Elements[toIndex].Value != oldElement && set.Elements[toIndex].Value != null)
			toIndex++;
		if (set.Elements[toIndex].Value != null)
		{
			fromIndex = toIndex + 1;
			while ((set.Elements[toIndex++].Value = set.Elements[fromIndex++].Value) != null)
				;
			DecrementActualSize(set);
			return oldElement;
		}
		return null;
	}

	public static bool SetEqualExcept(QhullSet firstSet, object? firstSkipElement, QhullSet secondSet, object? secondSkipElement)
	{
		int firstIndex, secondIndex;
		int skipCount = 0;

		firstIndex = 0;
		secondIndex = 0;
		while (true)
		{
			if (firstSet.Elements[firstIndex].Value == firstSkipElement)
			{
				skipCount++;
				firstIndex++;
			}
			if (secondSkipElement != null)
			{
				if (secondSet.Elements[secondIndex].Value == secondSkipElement)
				{
					skipCount++;
					secondIndex++;
				}
			}
			else if (firstSet.Elements[firstIndex].Value != secondSet.Elements[secondIndex].Value)
			{
				skipCount++;
				if ((secondSkipElement = secondSet.Elements[secondIndex++].Value) == null)
					return false;
			}
			if (firstSet.Elements[firstIndex].Value == null)
				break;
			if (firstSet.Elements[firstIndex++].Value != secondSet.Elements[secondIndex++].Value)
				return false;
		}
		if (skipCount != 2 || secondSet.Elements[secondIndex].Value != null)
			return false;
		return true;
	}

	public static bool SetEqualSkip(QhullSet firstSet, int firstSkip, QhullSet secondSet, int secondSkip)
	{
		int firstIndex, secondIndex, firstSkipIndex, secondSkipIndex;

		firstIndex = 0;
		secondIndex = 0;
		firstSkipIndex = firstSkip;
		secondSkipIndex = secondSkip;
		while (true)
		{
			if (firstIndex == firstSkipIndex)
				firstIndex++;
			if (secondIndex == secondSkipIndex)
				secondIndex++;
			if (firstSet.Elements[firstIndex].Value == null)
				break;
			if (firstSet.Elements[firstIndex++].Value != secondSet.Elements[secondIndex++].Value)
				return false;
		}
		if (secondSet.Elements[secondIndex].Value != null)
			return false;
		return true;
	}

	public static void SetFree(ref QhullSet? setReference)
	{
		if (setReference != null)
		{
			setReference = null;
		}
	}

	public static void SetFreeLong(ref QhullSet? setReference)
	{
		int byteSize;

		if (setReference != null)
		{
			byteSize = SizeOfSet + (setReference.MaxSize * SetElementSize);
			if (byteSize > MemoryAllocator.LargestSize)
			{
				setReference = null;
			}
		}
	}

	public static bool SetContains(QhullSet? set, object? wanted)
	{
		object? element;
		int nextElementIndex;

		element = null; if (set != null) for (nextElementIndex = 0; (element = set.Elements[nextElementIndex++].Value) != null;)
		{
			if (element == wanted)
				return true;
		}
		return false;
	}

	public static int SetIndexOf(QhullSet? set, object? wanted)
	{
		int elementIndex;
		int size, position;

		if (set == null)
			return -1;
		size = SetSizeUnchecked(set);
		if (size > set.MaxSize)
			return -1;
		elementIndex = 0;
		for (position = 0; position < size; position++)
		{
			if (set.Elements[elementIndex++].Value == wanted)
				return position;
		}
		return -1;
	}

	public static void SetEnlarge([NotNull] ref QhullSet? setReference)
	{
		int size = 1;
		QhullSet newSet;
		QhullSet? stackedSet, oldSet;
		int nextStackIndex;

		if (setReference != null)
		{
			oldSet = setReference;
			size = SetSizeUnchecked(oldSet);
			newSet = NewSet(2 * size);
			System.Array.Copy(oldSet.Elements, 0, newSet.Elements, 0, size + 1);
			newSet.Elements[newSet.MaxSize].IntegerValue = size + 1;
			stackedSet = null; if (MemoryAllocator.TemporaryStack != null) for (nextStackIndex = 0; (stackedSet = (QhullSet?)MemoryAllocator.TemporaryStack.Elements[nextStackIndex++].Value) != null;)
			{
				if (stackedSet == oldSet)
					MemoryAllocator.TemporaryStack.Elements[nextStackIndex - 1].Value = newSet;
			}
			SetFree(ref setReference);
		}
		else
			newSet = NewSet(3);
		setReference = newSet;
	}

	public static object? SetLast(QhullSet? set)
	{
		int size;

		if (set != null)
		{
			size = set.Elements[set.MaxSize].IntegerValue;
			if (size == 0)
				return SetElementAt(set, set.MaxSize - 1);
			else if (size > 1)
				return SetElementAt(set, size - 2);
		}
		return null;
	}

	public static QhullSet NewSet(int setSize)
	{
		QhullSet set;
		int sizeReceived;
		int byteSize;

		if (setSize == 0)
			setSize++;
		byteSize = SizeOfSet + setSize * SetElementSize;
		if ((uint)byteSize <= (uint)MemoryAllocator.LargestSize)
		{
			sizeReceived = MemoryAllocator.SizeTable[MemoryAllocator.IndexTable[byteSize]];
			if (sizeReceived > byteSize)
				setSize += (sizeReceived - byteSize) / SetElementSize;
		}
		set = new QhullSet(setSize);
		set.MaxSize = setSize;
		set.Elements[setSize].IntegerValue = 1;
		set.Elements[0].Value = null;
		return set;
	}

	public static QhullSet NewSetDeleteNthSorted(QhullSet set, int size, int position, int prependCount)
	{
		QhullSet newSet;
		int fromIndex, toIndex;
		int tailSize = size - position - 1, newSize;

		if (tailSize < 0)
		{
			PhysicsLog.Message($"qhull internal error (qh_setaddnth): nth {position} is out-of-bounds for set:\n");
			ErrorExit(QhullError.Internal);
		}
		newSize = size - 1 + prependCount;
		newSet = NewSet(newSize);
		newSet.Elements[newSet.MaxSize].IntegerValue = newSize + 1;
		fromIndex = 0;
		toIndex = prependCount;
		switch (position)
		{
			case 0:
				break;
			case 1:
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				break;
			case 2:
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				break;
			case 3:
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				break;
			case 4:
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				break;
			default:
				System.Array.Copy(set.Elements, fromIndex, newSet.Elements, toIndex, position);
				toIndex += position;
				fromIndex += position;
				break;
		}
		fromIndex++;
		switch (tailSize)
		{
			case 0:
				break;
			case 1:
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				break;
			case 2:
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				break;
			case 3:
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				break;
			case 4:
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				newSet.Elements[toIndex++].Value = set.Elements[fromIndex++].Value;
				break;
			default:
				System.Array.Copy(set.Elements, fromIndex, newSet.Elements, toIndex, tailSize);
				toIndex += tailSize;
				break;
		}
		newSet.Elements[toIndex].Value = null;
		return newSet;
	}

	public static void SetReplace(QhullSet set, object? oldElement, object? newElement)
	{
		int elementIndex;

		elementIndex = 0;
		while (set.Elements[elementIndex].Value != oldElement && set.Elements[elementIndex].Value != null)
			elementIndex++;
		if (set.Elements[elementIndex].Value != null)
			set.Elements[elementIndex].Value = newElement;
		else
		{
			PhysicsLog.Message($"qhull internal error (qh_setreplace): elem {oldElement} not found in set\n");
			ErrorExit(QhullError.Internal);
		}
	}

	public static int SetSize(QhullSet? set)
	{
		int size;

		if (set == null)
			return 0;
		if ((size = set.Elements[set.MaxSize].IntegerValue) != 0)
		{
			size--;
			if (size > set.MaxSize)
			{
				PhysicsLog.Message($"qhull internal error (qh_setsize): current set size {size} is greater than maximum size {set.MaxSize}\n");
				ErrorExit(QhullError.Internal);
			}
		}
		else
			size = set.MaxSize;
		return size;
	}

	public static QhullSet SetTemporary(int setSize)
	{
		QhullSet newSet;

		newSet = NewSet(setSize);
		SetAppend(ref MemoryAllocator.TemporaryStack, newSet);
		return newSet;
	}

	public static void SetTemporaryFree(ref QhullSet? set)
	{
		QhullSet stackedSet;

		if (set == null)
			return;
		stackedSet = SetTemporaryPop();
		if (stackedSet != set)
		{
			SetTemporaryPush(stackedSet);
			PhysicsLog.Message($"qhull internal error (qh_settempfree): set {set} (size {SetSize(set)}) was not last temporary allocated (depth {SetSize(MemoryAllocator.TemporaryStack) + 1}, set {stackedSet}, size {SetSize(stackedSet)})\n");
			ErrorExit(QhullError.Internal);
		}
		SetFree(ref set);
	}

	public static void SetTemporaryFreeAll()
	{
		QhullSet? set;
		int nextStackIndex;

		set = null; if (MemoryAllocator.TemporaryStack != null) for (nextStackIndex = 0; (set = (QhullSet?)MemoryAllocator.TemporaryStack.Elements[nextStackIndex++].Value) != null;)
			SetFree(ref set);
		SetFree(ref MemoryAllocator.TemporaryStack);
	}

	public static QhullSet SetTemporaryPop()
	{
		QhullSet? stackedSet;

		stackedSet = (QhullSet?)SetDeleteLast(MemoryAllocator.TemporaryStack);
		if (stackedSet == null)
		{
			PhysicsLog.Message("qhull internal error (qh_settemppop): pop from empty temporary stack\n");
			ErrorExit(QhullError.Internal);
		}
		return stackedSet;
	}

	public static void SetTemporaryPush(QhullSet? set)
	{
		SetAppend(ref MemoryAllocator.TemporaryStack, set);
	}

	public static void SetTruncate(QhullSet set, int size)
	{
		if (size < 0 || size > set.MaxSize)
		{
			PhysicsLog.Message($"qhull internal error (qh_settruncate): size {size} out of bounds for set:\n");
			ErrorExit(QhullError.Internal);
		}
		set.Elements[set.MaxSize].IntegerValue = size + 1;
		set.Elements[size].Value = null;
	}

	public static bool SetUnique(ref QhullSet? set, object? element)
	{
		if (!SetContains(set, element))
		{
			SetAppend(ref set, element);
			return true;
		}
		return false;
	}

	public static void SetZero(QhullSet set, int index, int size)
	{
		int count;

		if (index < 0 || index >= size || size > set.MaxSize)
		{
			PhysicsLog.Message($"qhull internal error (qh_setzero): index {index} or size {size} out of bounds for set:\n");
			ErrorExit(QhullError.Internal);
		}
		set.Elements[set.MaxSize].IntegerValue = size + 1;
		count = size - index + 1;
		System.Array.Clear(set.Elements, index, count);
	}

	private static bool s_newQhullFirstCall = true;

	public static double RoundJoggle(double epsilon) =>
		double.Parse(FormatGeneral(epsilon, 0, -1, true), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture);

	public static QhullError NewQhull(int pointCount, double[][] points, double joggle)
	{
		QhullError exitCode;

		if (s_newQhullFirstCall)
		{
			ResetMemory();
			s_newQhullFirstCall = false;
		}
		BeginInitialization(joggle);
		exitCode = QhullError.None;
		try
		{
			InitializeWithPoints(points, pointCount);
			ComputeHull();
		}
		catch (QhullLongJump jump) when (jump.Target == State.ErrorExit)
		{
			exitCode = (QhullError)jump.Value;
		}
		return exitCode;
	}

	[DoesNotReturn]
	public static void ErrorExit(QhullError exitCode)
	{
		LongJump(State.ErrorExit, (int)exitCode);
	}
}
