namespace Porthole.Engine.Definitions;

/// <summary>
/// A definition file that cannot be loaded, with the file and line where the problem is.
/// </summary>
public sealed class DefinitionException : Exception {

	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="message">
	/// What is wrong.
	/// </param>
	/// <param name="file">
	/// The definition file.
	/// </param>
	/// <param name="line">
	/// The one-based line, or 0 when it is not known.
	/// </param>
	public DefinitionException(String message, String file, Int32 line) : base($"{file}({line}): {message}") {
		this.File = file;
		this.Line = line;
	}

	/// <summary>
	/// The definition file.
	/// </summary>
	public String File { get; }

	/// <summary>
	/// The one-based line, or 0 when it is not known.
	/// </summary>
	public Int32 Line { get; }
}
