using System.Text;
using System.Text.RegularExpressions;
using Porthole.Engine.Expressions;

namespace Porthole.Engine.Providers;

/// <summary>
/// An action a placement binds to a widget, such as <c>docker.restart(container: row.id)</c>, with the expressions
/// that give its arguments.
/// </summary>
public sealed partial class ActionCall {

	/// <summary>
	/// The provider that declares the action.
	/// </summary>
	public String Provider { get; private init; } = String.Empty;

	/// <summary>
	/// The action's name.
	/// </summary>
	public String Action { get; private init; } = String.Empty;

	/// <summary>
	/// Each argument's expression, by param name, read over the tapped element's data context.
	/// </summary>
	public IReadOnlyDictionary<String, Expression> Arguments { get; private init; } = new Dictionary<String, Expression>();

	/// <summary>
	/// Reads an action call.
	/// </summary>
	/// <param name="text">
	/// The call, as <c>provider.action(name: value, …)</c>.
	/// </param>
	/// <returns>
	/// The call.
	/// </returns>
	/// <exception cref="ExpressionException">
	/// The text is not such a call, or an argument is not an expression.
	/// </exception>
	public static ActionCall Parse(String text) {
		ArgumentNullException.ThrowIfNull(text);

		var call = ActionCall.CallShape().Match(text);
		if (!call.Success) {
			throw new ExpressionException($"'{text}' is not an action call such as docker.restart(container: row.id).", 0);
		}
		var arguments = new Dictionary<String, Expression>();
		// Commas inside quotes or parentheses belong to an argument's expression.
		var parts = new List<String>();
		var part = new StringBuilder();
		var depth = 0;
		var quote = default(Char);
		foreach (var character in call.Groups["arguments"].Value) {
			if (quote != default(Char)) {
				quote = character == quote ? default(Char) : quote;
			} else if (character is '\'' or '"') {
				quote = character;
			} else if (character == '(') {
				depth++;
			} else if (character == ')') {
				depth--;
			} else if (character == ',' && depth == 0) {
				parts.Add(part.ToString());
				part.Clear();
				continue;
			}
			part.Append(character);
		}
		parts.Add(part.ToString());
		foreach (var argument in parts.Where((candidate) => {
			return candidate.Trim().Length > 0;
		})) {
			var named = ActionCall.ArgumentShape().Match(argument);
			if (!named.Success) {
				throw new ExpressionException($"'{argument.Trim()}' is not a named argument such as container: row.id.", 0);
			}
			arguments[named.Groups["name"].Value] = Expression.Parse(named.Groups["value"].Value);
		}
		return new ActionCall {
			Provider = call.Groups["provider"].Value,
			Action = call.Groups["action"].Value,
			Arguments = arguments,
		};
	}

	[GeneratedRegex(@"^\s*(?<provider>[A-Za-z][\w-]*)\.(?<action>[A-Za-z][\w-]*)\s*\((?<arguments>.*)\)\s*$", RegexOptions.Singleline)]
	private static partial Regex CallShape();

	[GeneratedRegex(@"^\s*(?<name>[A-Za-z]\w*)\s*:(?<value>.+)$", RegexOptions.Singleline)]
	private static partial Regex ArgumentShape();
}
