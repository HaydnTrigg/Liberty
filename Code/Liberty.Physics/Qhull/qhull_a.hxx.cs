global using static Liberty.Physics.qhull_a;

using System;
using System.Globalization;

namespace Liberty.Physics;

public static unsafe partial class qhull_a
{

	public static void qsort<T>(Span<T> @base, Func<T, T, int> comp) => Liberty.Platform.CSort.QuickSort(@base, comp);

	public static void qsort(setT set, int num, Func<object?, object?, int> comp)
	{
		qsort<setelemT>(set.e.AsSpan(0, num), (a, b) => comp(a.p, b.p));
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
