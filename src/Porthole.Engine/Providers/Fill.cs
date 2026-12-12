using Porthole.Engine.Expressions;

namespace Porthole.Engine.Providers;

/// <summary>
/// How an implementation fills one output from its raw data: a regex whose named groups, or CSV whose fields, become
/// values, then an expression over them.
/// </summary>
/// <param name="Output">
/// The output it fills.
/// </param>
/// <param name="Pattern">
/// A regex matched against the raw data, or null.
/// </param>
/// <param name="LastMatch">
/// Whether the regex's last match is used rather than its first.
/// </param>
/// <param name="Csv">
/// Whether the raw data's first line is read as CSV, into <c>csv</c>.
/// </param>
/// <param name="Value">
/// The expression that computes a Metric's value, or null for a Table.
/// </param>
/// <param name="Max">
/// The expression that computes a Metric's maximum, or null.
/// </param>
public sealed record Fill(String Output, String? Pattern, Boolean LastMatch, Boolean Csv, Expression? Value, Expression? Max) {

	/// <summary>
	/// The path an <see cref="ProviderType.Http" /> implementation requests for this output, or null.
	/// </summary>
	public String? Get { get; init; }

	/// <summary>
	/// Where a Table's rows are in the JSON response, or null when the output is not a Table.
	/// </summary>
	public JsonPath? Rows { get; init; }

	/// <summary>
	/// How each of a Table's columns is read from a row.
	/// </summary>
	public Column[] Columns { get; init; } = [];
}
