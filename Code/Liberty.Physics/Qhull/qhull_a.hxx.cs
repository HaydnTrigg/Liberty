global using static Liberty.Physics.qhull_a;

using System;
using System.Globalization;

namespace Liberty.Physics;

public static unsafe partial class qhull_a
{

	public static bool isspace(byte c) => c == ' ' || (c >= '\t' && c <= '\r');
	public static bool isdigit(byte c) => c >= '0' && c <= '9';

	public static void qsort<T>(Span<T> @base, Func<T, T, int> comp) => Liberty.Platform.CSort.QuickSort(@base, comp);

	public static void qsort(setT set, int num, Func<object?, object?, int> comp)
	{
		qsort<setelemT>(set.e.AsSpan(0, num), (a, b) => comp(a.p, b.p));
	}

	public static double strtod(byte* s, byte** endp)
	{
		byte* p = s;
		while (isspace(*p))
			p++;
		byte* start = p;
		if (*p == '+' || *p == '-')
			p++;
		int digits = 0;
		while (isdigit(*p)) { p++; digits++; }
		if (*p == '.')
		{
			p++;
			while (isdigit(*p)) { p++; digits++; }
		}
		if (digits == 0)
		{
			if (endp != null)
				*endp = s;
			return 0.0;
		}
		if (*p == 'e' || *p == 'E')
		{
			byte* e = p + 1;
			if (*e == '+' || *e == '-')
				e++;
			if (isdigit(*e))
			{
				while (isdigit(*e))
					e++;
				p = e;
			}
		}
		if (endp != null)
			*endp = p;
		string text = new string((sbyte*)start, 0, (int)(p - start));
		return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
	}

	public static int strtol(byte* s, byte** endp, int @base)
	{
		byte* p = s;
		while (isspace(*p))
			p++;
		bool negative = false;
		if (*p == '+' || *p == '-')
			negative = *p++ == '-';
		if (!isdigit(*p))
		{
			if (endp != null)
				*endp = s;
			return 0;
		}
		long value = 0;
		while (isdigit(*p))
		{
			if (value <= (long)int.MaxValue + 1)
				value = value * 10 + (*p - '0');
			p++;
		}
		if (endp != null)
			*endp = p;
		if (negative)
			value = -value;
		return value > int.MaxValue ? int.MaxValue : value < int.MinValue ? int.MinValue : (int)value;
	}

	public static string qh_printf_g(double value, int width, int precision, bool upper = false)
	{
		string text;
		if (double.IsNaN(value))
			text = upper ? "NAN" : "nan";
		else if (double.IsInfinity(value))
			text = value < 0 ? (upper ? "-INF" : "-inf") : (upper ? "INF" : "inf");
		else
		{
			int P = precision < 0 ? 6 : precision == 0 ? 1 : precision;
			string e = value.ToString("E" + (P - 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
			int ePos = e.IndexOf('E');
			int X = int.Parse(e.AsSpan(ePos + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
			if (value == 0)
				X = 0;
			string mantissa;
			string exponent = "";
			if (P > X && X >= -4)
				mantissa = value.ToString("F" + (P - 1 - X).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
			else
			{
				mantissa = e.Substring(0, ePos);
				exponent = (upper ? "E" : "e") + (X < 0 ? "-" : "+") + Math.Abs(X).ToString("00", CultureInfo.InvariantCulture);
			}
			if (mantissa.Contains('.'))
				mantissa = mantissa.TrimEnd('0').TrimEnd('.');
			text = mantissa + exponent;
			if (value == 0 && double.IsNegative(value) && !text.StartsWith('-'))
				text = "-" + text;
		}
		return text.PadLeft(width);
	}
}
