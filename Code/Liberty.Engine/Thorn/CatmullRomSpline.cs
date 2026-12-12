using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal sealed class CatmullRomSpline
{
    private const uint Samples = 16;

    private const float SampleStep = 1.0f / 16;

    private readonly Vector[] _points = [];
    private readonly Quaternion[] _orientations = [];
    private readonly float[] _lengths = [];
    private readonly float[][] _tables = [];
    private readonly uint _pointCount;
    private readonly uint _first;
    private float _length;
    private uint _last;
    private bool _hasOrientations;
    private bool _closed;

    public CatmullRomSpline(IReadOnlyList<Vector> controlPoints)
    {
        uint count = (uint)controlPoints.Count;
        if (count == 0)
        {
            return;
        }

        _last = count;
        _first = 1;
        count += 3;
        _points = new Vector[count];
        _lengths = new float[count];
        _tables = new float[count][];
        _orientations = new Quaternion[count];
        for (int pointIndex = 0; pointIndex < count; pointIndex++)
        {
            _tables[pointIndex] = [];
        }

        for (uint pointIndex = _first; pointIndex <= _last; pointIndex++)
        {
            _points[pointIndex] = controlPoints[(int)pointIndex - 1];
        }

        _points[0] = Position(_points[1], _points[1], _points[2], _points[2], 0.1f);
        _points[0] = _points[1] - (_points[0] - _points[1]);

        _points[_last + 1] = Position(_points[_last - 1], _points[_last - 1], _points[_last], _points[_last], 0.9f);
        _points[_last + 1] = _points[_last] + (_points[_last] - _points[_last + 1]);

        _pointCount = count;

        CalculateLength();
        Normalize();
    }

    public uint PointCount => _last;

    public void SetClosed(bool closed)
    {
        _closed = closed;
        if (_points.Length == 0)
        {
            return;
        }

        if (closed)
        {
            _last = _pointCount - 2;
            _points[_last] = _points[_first];
            _points[_last + 1] = _points[_first + 1];
            _points[0] = _points[_last - 1];
        }
        else
        {
            _last = _pointCount - 3;
            _points[0] = _points[_first];
            _points[_last + 1] = _points[_last];
        }

        CalculateLength();
        Normalize();
    }

    public void SetPointOrientation(uint index, in Quaternion orientation)
    {
        if (!_hasOrientations)
        {
            return;
        }

        uint pointIndex = index + 1;
        if (pointIndex >= _pointCount)
        {
            return;
        }

        if (_closed)
        {
            if (pointIndex == _last)
            {
                pointIndex = _first;
            }
            _orientations[pointIndex] = orientation;
            _orientations[_last] = _orientations[_first];
            _orientations[_last + 1] = _orientations[_first + 1];
            _orientations[0] = _orientations[_last - 1];
        }
        else
        {
            _orientations[pointIndex] = orientation;
            _orientations[0] = _orientations[1];
            _orientations[_last + 1] = _orientations[_last];
        }
    }

    public void EnableOrientations()
    {
        uint count = PointCount;
        if (count != 0)
        {
            _hasOrientations = true;
            for (uint pointIndex = 0; pointIndex < count; pointIndex++)
            {
                SetPointOrientation(pointIndex, Quaternion.Identity);
            }
        }
    }

    public void GetTangent(float progress, ref Vector tangent) => TangentAt(Math.Max(FindPoint(progress) - _first, 1u), progress, ref tangent);

    public void GetPosition(float progress, ref Vector position)
    {
        if (_points.Length == 0)
        {
            return;
        }
        if (0.0f >= progress)
        {
            position = _points[_first];
            return;
        }
        if (1.0f <= progress)
        {
            position = _points[_last];
            return;
        }
        PositionAt(FindPoint(progress) - _first, progress, ref position);
    }

    public void GetOrientation(float progress, ref Quaternion orientation)
    {
        if (!_hasOrientations)
        {
            return;
        }
        if (0.0f >= progress)
        {
            orientation = _orientations[_first];
        }
        else if (1.0f <= progress)
        {
            orientation = _orientations[_last];
        }
        else
        {
            OrientationAt(FindPoint(progress) - _first, progress, ref orientation);
        }
    }

    private static Vector Position(in Vector point0, in Vector point1, in Vector point2, in Vector point3, float fraction)
    {
        float fractionSquared = fraction * fraction;
        float fractionCubed = fractionSquared * fraction;

        return ((fractionCubed * (-point0 + (point1 * 3) - (point2 * 3) + point3)) +
            (fractionSquared * ((point0 * 2) - (point1 * 5) + (point2 * 4) - point3)) +
            (fraction * (-point0 + point2)) +
            (point1 * 2)) * 0.5f;
    }

    private static Vector Tangent(in Vector point0, in Vector point1, in Vector point2, in Vector point3, float fraction)
    {
        float fractionSquared = fraction * fraction;

        Vector tangent = 0.5f * ((3 * fractionSquared * (-point0 + (point1 * 3) - (point2 * 3) + point3)) +
            (2 * fraction * ((point0 * 2) - (point1 * 5) + (point2 * 4) - point3)) +
            (-point0 + point2));
        tangent.Normalize();
        return tangent;
    }

    private float CalculateSegment(uint segment, in Vector point0, in Vector point1, in Vector point2, in Vector point3, float start)
    {
        float[] table = new float[Samples + 1];
        _tables[segment] = table;

        float segmentLength = 0;
        Vector previous = Position(point0, point1, point2, point3, 0);
        table[0] = start;

        for (uint sample = 0; sample < Samples; sample++)
        {
            Vector position = Position(point0, point1, point2, point3, (sample + 1) * SampleStep);
            Vector step = position - previous;
            previous = position;

            segmentLength += step.Magnitude();
            table[sample + 1] = segmentLength + start;
        }
        return segmentLength;
    }

    private void Normalize()
    {
        for (uint pointIndex = 0; pointIndex < _pointCount; pointIndex++)
        {
            _lengths[pointIndex] /= _length;
        }
    }

    private void CalculateLength()
    {
        _length = 0;
        uint segment = 1;

        for (uint pointIndex = _first; pointIndex < _last; pointIndex++)
        {
            float segmentLength = CalculateSegment(segment, _points[pointIndex - 1], _points[pointIndex], _points[pointIndex + 1], _points[pointIndex + 2], _length);
            segment++;

            _length += segmentLength;
            _lengths[pointIndex + 1] = _length;
        }

        for (uint segmentIndex = 1; segmentIndex < segment; segmentIndex++)
        {
            float[] table = _tables[segmentIndex];
            for (int sample = 0; sample < table.Length; sample++)
            {
                table[sample] = 1.0f / _length * table[sample];
            }
        }

        _lengths[1] = 0;
        _lengths[0] = 0;
        _lengths[_last + 1] = 0;
    }

    private uint FindPoint(float progress)
    {
        uint pointIndex;
        for (pointIndex = _first; pointIndex < _last; pointIndex++)
        {
            if (_lengths[pointIndex] > progress)
            {
                break;
            }
        }
        return pointIndex;
    }

    private bool HasSegment(uint segment) => segment >= 1 && segment + 2 < _points.Length && _tables[segment].Length != 0;

    private uint FindSample(uint segment, float progress, out float fraction)
    {
        float[] table = _tables[segment];

        int sample = 0;
        int position = table.Length / 2;
        int step = position / 2;

        while (position != sample)
        {
            sample = position;
            if (table[position] > progress)
            {
                position -= step;
            }
            else
            {
                position += step;
            }
            step = Math.Abs(sample - position) / 2;
        }

        float sampleLength = table[sample];
        if (sampleLength < progress)
        {
            fraction = (progress - sampleLength) / (table[sample + 1] - sampleLength);
        }
        else
        {
            sample--;
            float previousLength = table[sample];
            fraction = (progress - previousLength) / (sampleLength - previousLength);
        }
        return (uint)sample;
    }

    private void PositionAt(uint segment, float progress, ref Vector position)
    {
        if (!HasSegment(segment))
        {
            return;
        }

        uint sample = FindSample(segment, progress, out float fraction);

        Vector samplePosition = Position(_points[segment - 1], _points[segment], _points[segment + 1], _points[segment + 2], sample * SampleStep);
        Vector nextSamplePosition = Position(_points[segment - 1], _points[segment], _points[segment + 1], _points[segment + 2], (sample + 1) * SampleStep);

        position = samplePosition + (nextSamplePosition - samplePosition) * fraction;
    }

    private void TangentAt(uint segment, float progress, ref Vector tangent)
    {
        if (!HasSegment(segment))
        {
            return;
        }

        uint sample = FindSample(segment, progress, out float fraction);

        Vector sampleTangent = Tangent(_points[segment - 1], _points[segment], _points[segment + 1], _points[segment + 2], sample * SampleStep);
        Vector nextSampleTangent = Tangent(_points[segment - 1], _points[segment], _points[segment + 1], _points[segment + 2], (sample + 1) * SampleStep);

        tangent = sampleTangent + (nextSampleTangent - sampleTangent) * fraction;
    }

    private void OrientationAt(uint segment, float progress, ref Quaternion orientation)
    {
        if (!_hasOrientations || !HasSegment(segment))
        {
            return;
        }

        uint sample = FindSample(segment, progress, out float fraction);

        Quaternion sampleOrientation = Quaternion.SplineSquad(_orientations[segment - 1], _orientations[segment], _orientations[segment + 1],
            _orientations[segment + 2], sample * SampleStep);
        Quaternion nextSampleOrientation = Quaternion.SplineSquad(_orientations[segment - 1], _orientations[segment], _orientations[segment + 1],
            _orientations[segment + 2], (sample + 1) * SampleStep);

        orientation = Quaternion.Slerp(sampleOrientation, nextSampleOrientation, fraction);
    }
}
