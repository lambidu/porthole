namespace Porthole.Engine.Expressions;

/// <summary>
/// A parsed expression: paths, literals, operators, the conditional and allowlisted functions. It reaches only what
/// its <see cref="Scope" /> holds, never .NET types, files or the network.
/// </summary>
public sealed class Expression {
	private readonly Func<Scope, Object?> evaluate;

	internal Expression(Func<Scope, Object?> evaluate) {
		this.evaluate = evaluate;
	}

	/// <summary>
	/// Parses an expression.
	/// </summary>
	/// <param name="text">
	/// The expression, such as <c>row.state == 'running' ? 'Success' : 'Secondary'</c>.
	/// </param>
	/// <returns>
	/// The parsed expression.
	/// </returns>
	/// <exception cref="ExpressionException">
	/// The text is malformed or calls a function that is not allowed.
	/// </exception>
	public static Expression Parse(String text) {
		ArgumentNullException.ThrowIfNull(text);

		var parser = new Parser(text, 0);
		var evaluate = parser.ParseExpression();
		parser.ExpectEnd();
		return new Expression(evaluate);
	}

	/// <summary>
	/// Evaluates the expression.
	/// </summary>
	/// <param name="scope">
	/// The values, time and samples it reads.
	/// </param>
	/// <returns>
	/// A number as <see cref="Double" />, text, a Boolean, a time, a record, a list, or null when a value is
	/// missing.
	/// </returns>
	public Object? Evaluate(Scope scope) {
		ArgumentNullException.ThrowIfNull(scope);

		return this.evaluate(scope);
	}
}
