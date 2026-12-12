namespace Porthole.Engine.Expressions;

/// <summary>
/// An expression that cannot be parsed or evaluated, with where in its text the problem is.
/// </summary>
public sealed class ExpressionException : Exception {

	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="message">
	/// What went wrong.
	/// </param>
	/// <param name="position">
	/// The zero-based index in the expression's text where it went wrong.
	/// </param>
	public ExpressionException(String message, Int32 position) : base(message) {
		this.Position = position;
	}

	/// <summary>
	/// The zero-based index in the expression's text where it went wrong.
	/// </summary>
	public Int32 Position { get; }
}
