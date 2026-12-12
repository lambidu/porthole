namespace Porthole.Engine.Expressions;

/// <summary>
/// Text with <c>{expression}</c> or <c>{expression:format}</c> bindings, as widgets write their labels and
/// attributes.
/// </summary>
public sealed class Template {
	private readonly List<Part> parts;

	private Template(List<Part> parts) {
		this.parts = parts;
	}

	/// <summary>
	/// Whether the text has no bindings, so it gives the same result every time.
	/// </summary>
	public Boolean IsConstant {
		get {
			return this.parts.All(static (part) => {
				return part.Binding is null;
			});
		}
	}

	/// <summary>
	/// Parses text with bindings.
	/// </summary>
	/// <param name="text">
	/// The text, such as <c>{value:0.0} {unit}</c>.
	/// </param>
	/// <returns>
	/// The parsed template.
	/// </returns>
	/// <exception cref="ExpressionException">
	/// A binding is malformed or never closed.
	/// </exception>
	public static Template Parse(String text) {
		ArgumentNullException.ThrowIfNull(text);

		var parts = new List<Part>();
		var position = 0;
		while (position < text.Length) {
			var open = text.IndexOf('{', position);
			if (open < 0) {
				parts.Add(new Part(text[position..], null, null));
				break;
			}
			if (open > position) {
				parts.Add(new Part(text[position..open], null, null));
			}

			var parser = new Parser(text, open + 1);
			var binding = parser.ParseExpression();
			String? format = null;
			var close = parser.Position;
			if (parser.NextSymbol == ":") {
				close = text.IndexOf('}', parser.Position);
				if (close < 0) {
					throw new ExpressionException("The binding is never closed.", open);
				}
				format = text[(parser.Position + 1)..close];
			} else if (parser.NextSymbol != "}") {
				throw new ExpressionException("Expected '}' to close the binding.", parser.Position);
			}
			parts.Add(new Part(String.Empty, binding, format));
			position = close + 1;
		}
		return new Template(parts);
	}

	/// <summary>
	/// Renders the template as text. A missing value renders as nothing.
	/// </summary>
	/// <param name="scope">
	/// What the bindings read.
	/// </param>
	/// <returns>
	/// The text.
	/// </returns>
	public String Render(Scope scope) {
		ArgumentNullException.ThrowIfNull(scope);

		return String.Concat(this.parts.Select((part) => {
			return part.Binding is null ? part.Text : Values.Text(part.Binding(scope), part.Format);
		}));
	}

	/// <summary>
	/// Evaluates the template. A template that is a single binding without a format keeps its value's type, so a
	/// number reaches a component as a number; anything else is rendered as text.
	/// </summary>
	/// <param name="scope">
	/// What the bindings read.
	/// </param>
	/// <returns>
	/// The value, or the rendered text.
	/// </returns>
	public Object? Evaluate(Scope scope) {
		ArgumentNullException.ThrowIfNull(scope);

		if (this.parts.Count == 1 && this.parts[0].Binding is not null && this.parts[0].Format is null) {
			return this.parts[0].Binding!(scope);
		}
		return this.Render(scope);
	}

	private sealed record Part(String Text, Func<Scope, Object?>? Binding, String? Format);
}
