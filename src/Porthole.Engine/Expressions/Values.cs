using System.Globalization;

namespace Porthole.Engine.Expressions;

/// <summary>
/// How the language treats the values it meets: numbers, text that holds a number, truth and equality.
/// </summary>
internal static class Values {

	public static Double? Number(Object? value) {
		switch (value) {
			case Double number:
				return number;
			case Int32 number:
				return number;
			case Int64 number:
				return number;
			case Single number:
				return number;
			case Decimal number:
				return (Double)number;
			case String text when Double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed):
				return parsed;
			default:
				return null;
		}
	}

	public static Boolean Truth(Object? value) {
		switch (value) {
			case null:
				return false;
			case Boolean truth:
				return truth;
			case String text:
				return text.Length > 0;
			default:
				var number = Values.Number(value);
				return number is null || number.Value != 0;
		}
	}

	public static Boolean Same(Object? left, Object? right) {
		if (left is null || right is null) {
			return left is null && right is null;
		}
		if (left is Boolean || right is Boolean) {
			return Values.Truth(left) == Values.Truth(right);
		}
		var leftNumber = Values.Number(left);
		var rightNumber = Values.Number(right);
		if (leftNumber is not null && rightNumber is not null) {
			return leftNumber.Value == rightNumber.Value;
		}
		return String.Equals(Values.Text(left, null), Values.Text(right, null), StringComparison.Ordinal);
	}

	public static String Text(Object? value, String? format) {
		switch (value) {
			case null:
				return String.Empty;
			case String text when format is not null && Values.Number(text) is Double number:
				return number.ToString(format, CultureInfo.InvariantCulture);
			case String text:
				return text;
			case Boolean truth:
				return truth ? "true" : "false";
			case DateTimeOffset time:
				return time.ToString(format, CultureInfo.InvariantCulture);
			case DateTime time:
				return time.ToString(format, CultureInfo.InvariantCulture);
			case IFormattable formattable:
				return formattable.ToString(format, CultureInfo.InvariantCulture);
			default:
				return value.ToString() ?? String.Empty;
		}
	}
}
