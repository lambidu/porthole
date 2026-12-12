using System.Globalization;

namespace Porthole.Engine.Expressions;

/// <summary>
/// The functions an expression may call. Anything not listed here is refused when the expression is parsed.
/// </summary>
internal static class Functions {
	private static readonly String[] ByteUnits = ["B", "KiB", "MiB", "GiB", "TiB"];

	public static Func<Scope, Object?> Call(String name, List<Func<Scope, Object?>> arguments, Int32 position) {
		switch (name) {
			case "rate":
				Functions.Count(name, arguments, 1, 1, position);
				return Functions.Rate(arguments[0]);
			case "round":
				Functions.Count(name, arguments, 1, 2, position);
				return (scope) => {
					var value = Values.Number(arguments[0](scope));
					var digits = arguments.Count > 1 ? Values.Number(arguments[1](scope)) ?? 0 : 0;
					return value is null ? null : Math.Round(value.Value, (Int32)digits, MidpointRounding.AwayFromZero);
				};
			case "min":
				Functions.Count(name, arguments, 1, Int32.MaxValue, position);
				return (scope) => {
					return Functions.Numbers(scope, arguments)?.Min();
				};
			case "max":
				Functions.Count(name, arguments, 1, Int32.MaxValue, position);
				return (scope) => {
					return Functions.Numbers(scope, arguments)?.Max();
				};
			case "clamp":
				Functions.Count(name, arguments, 3, 3, position);
				return (scope) => {
					var numbers = Functions.Numbers(scope, arguments);
					return numbers is null ? null : Math.Clamp(numbers[0], numbers[1], numbers[2]);
				};
			case "percent":
				Functions.Count(name, arguments, 2, 2, position);
				return (scope) => {
					var numbers = Functions.Numbers(scope, arguments);
					return numbers is null || numbers[1] == 0 ? null : 100 * numbers[0] / numbers[1];
				};
			case "bytes":
				Functions.Count(name, arguments, 1, 1, position);
				return (scope) => {
					var value = Values.Number(arguments[0](scope));
					return value is null ? null : Functions.Bytes(value.Value);
				};
			case "duration":
				Functions.Count(name, arguments, 1, 1, position);
				return (scope) => {
					var value = Values.Number(arguments[0](scope));
					return value is null ? null : Functions.Duration(TimeSpan.FromSeconds(value.Value));
				};
			case "ago":
				Functions.Count(name, arguments, 1, 1, position);
				return (scope) => {
					var time = Functions.Time(arguments[0](scope));
					return time is null ? null : Functions.Ago(scope.Now - time.Value);
				};
			case "trim":
				Functions.Count(name, arguments, 2, 2, position);
				return (scope) => {
					var text = arguments[0](scope);
					return text is null ? null : Values.Text(text, null).Trim(Values.Text(arguments[1](scope), null).ToCharArray());
				};
			case "concat":
				Functions.Count(name, arguments, 1, Int32.MaxValue, position);
				return (scope) => {
					return String.Concat(arguments.Select((argument) => {
						var value = argument(scope);
						return value is null ? String.Empty : Values.Text(value, null);
					}));
				};
			case "count":
				Functions.Count(name, arguments, 1, 3, position);
				if (arguments.Count == 2) {
					throw new ExpressionException("count takes a list, or a list, a field and a value.", position);
				}
				return (scope) => {
					if (arguments[0](scope) is not IEnumerable<Object?> rows) {
						return 0.0;
					}
					if (arguments.Count == 1) {
						return (Double)rows.Count();
					}
					var field = Values.Text(arguments[1](scope), null);
					var value = arguments[2](scope);
					return (Double)rows.Count((row) => {
						return row is IReadOnlyDictionary<String, Object?> fields && Values.Same(fields.GetValueOrDefault(field), value);
					});
				};
			default:
				throw new ExpressionException($"'{name}' is not a function expressions may call.", position);
		}
	}

	private static Func<Scope, Object?> Rate(Func<Scope, Object?> argument) {
		var site = new Object();
		return (scope) => {
			var value = Values.Number(argument(scope));
			if (value is null) {
				return null;
			}
			var previous = scope.Samples.Swap(site, value.Value, scope.Now);
			if (previous is null || value.Value < previous.Value.Value) {
				return null;
			}
			var seconds = (scope.Now - previous.Value.At).TotalSeconds;
			return seconds <= 0 ? null : (value.Value - previous.Value.Value) / seconds;
		};
	}

	private static void Count(String name, List<Func<Scope, Object?>> arguments, Int32 least, Int32 most, Int32 position) {
		if (arguments.Count < least || arguments.Count > most) {
			throw new ExpressionException($"'{name}' was given {arguments.Count} arguments.", position);
		}
	}

	private static Double[]? Numbers(Scope scope, List<Func<Scope, Object?>> arguments) {
		var numbers = new Double[arguments.Count];
		for (var i = 0; i < arguments.Count; i++) {
			var number = Values.Number(arguments[i](scope));
			if (number is null) {
				return null;
			}
			numbers[i] = number.Value;
		}
		return numbers;
	}

	private static String Bytes(Double value) {
		var unit = 0;
		while (Math.Abs(value) >= 1024 && unit < Functions.ByteUnits.Length - 1) {
			value /= 1024;
			unit++;
		}
		var number = unit == 0 ? value.ToString("0", CultureInfo.InvariantCulture) : value.ToString("0.0", CultureInfo.InvariantCulture);
		return $"{number} {Functions.ByteUnits[unit]}";
	}

	private static String Duration(TimeSpan span) {
		if (span.TotalDays >= 1) {
			return $"{(Int32)span.TotalDays}d {span.Hours}h";
		}
		if (span.TotalHours >= 1) {
			return $"{(Int32)span.TotalHours}h {span.Minutes}m";
		}
		if (span.TotalMinutes >= 1) {
			return $"{(Int32)span.TotalMinutes}m {span.Seconds}s";
		}
		return $"{(Int32)span.TotalSeconds}s";
	}

	private static String Ago(TimeSpan span) {
		if (span.TotalMinutes < 1) {
			return "just now";
		}
		if (span.TotalHours < 1) {
			return $"{(Int32)span.TotalMinutes} min ago";
		}
		if (span.TotalDays < 1) {
			return $"{(Int32)span.TotalHours} h ago";
		}
		return $"{(Int32)span.TotalDays} d ago";
	}

	private static DateTimeOffset? Time(Object? value) {
		switch (value) {
			case DateTimeOffset time:
				return time;
			case DateTime time:
				return new DateTimeOffset(time);
			case String text when DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed):
				return parsed;
			default:
				return null;
		}
	}
}
