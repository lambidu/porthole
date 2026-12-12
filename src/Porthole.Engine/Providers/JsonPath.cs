using System.Globalization;
using System.Text.Json;

namespace Porthole.Engine.Providers;

/// <summary>
/// The part of JSONPath extraction rules use: <c>$</c>, then <c>.name</c>, <c>['name']</c>, <c>[0]</c> and
/// <c>[*]</c> steps.
/// </summary>
public sealed class JsonPath {
	private readonly (String? Name, Int32? Index)[] steps;

	private JsonPath((String? Name, Int32? Index)[] steps) {
		this.steps = steps;
	}

	/// <summary>
	/// Reads a path.
	/// </summary>
	/// <param name="text">
	/// The path, starting with <c>$</c>.
	/// </param>
	/// <returns>
	/// The path.
	/// </returns>
	/// <exception cref="FormatException">
	/// The path is not one this subset reads.
	/// </exception>
	public static JsonPath Parse(String text) {
		ArgumentNullException.ThrowIfNull(text);

		if (!text.StartsWith('$')) {
			throw new FormatException($"The path '{text}' does not start with $.");
		}
		var steps = new List<(String?, Int32?)>();
		var at = 1;
		while (at < text.Length) {
			if (text[at] == '.') {
				var end = text.IndexOfAny(['.', '['], at + 1);
				end = end < 0 ? text.Length : end;
				steps.Add((text[(at + 1)..end], null));
				at = end;
			} else if (text.AsSpan(at).StartsWith("['")) {
				var end = text.IndexOf("']", at, StringComparison.Ordinal);
				if (end < 0) {
					throw new FormatException($"The path '{text}' has an unclosed ['.");
				}
				steps.Add((text[(at + 2)..end], null));
				at = end + 2;
			} else if (text[at] == '[') {
				var end = text.IndexOf(']', at);
				var inside = end < 0 ? String.Empty : text[(at + 1)..end];
				if (inside == "*") {
					steps.Add((null, null));
				} else if (Int32.TryParse(inside, NumberStyles.None, CultureInfo.InvariantCulture, out var index)) {
					steps.Add((null, index));
				} else {
					throw new FormatException($"The path '{text}' has a step it cannot read at {at}.");
				}
				at = end + 1;
			} else {
				throw new FormatException($"The path '{text}' has a step it cannot read at {at}.");
			}
		}
		return new JsonPath([.. steps]);
	}

	/// <summary>
	/// Every element the path reaches from a starting element.
	/// </summary>
	/// <param name="root">
	/// The element <c>$</c> stands for.
	/// </param>
	/// <returns>
	/// The elements found, in document order.
	/// </returns>
	public IEnumerable<JsonElement> Select(JsonElement root) {
		IEnumerable<JsonElement> current = [root];
		foreach (var (name, index) in this.steps) {
			current = current.SelectMany<JsonElement, JsonElement>((element) => {
				if (name is not null) {
					return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var property) ? [property] : Array.Empty<JsonElement>();
				}
				if (element.ValueKind != JsonValueKind.Array) {
					return [];
				}
				if (index is null) {
					return element.EnumerateArray();
				}
				return index.Value < element.GetArrayLength() ? [element[index.Value]] : Array.Empty<JsonElement>();
			});
		}
		return current;
	}
}
