namespace Porthole.Engine.Definitions;

/// <summary>
/// A definition file that could not be loaded, as the Admin lists it.
/// </summary>
/// <param name="File">
/// The file's full path.
/// </param>
/// <param name="Line">
/// The one-based line, or 0 when it is not known.
/// </param>
/// <param name="Message">
/// What is wrong.
/// </param>
public sealed record DefinitionError(String File, Int32 Line, String Message);
