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
/// The expression that computes the value.
/// </param>
/// <param name="Max">
/// The expression that computes a Metric's maximum, or null.
/// </param>
public sealed record Fill(String Output, String? Pattern, Boolean LastMatch, Boolean Csv, Expression Value, Expression? Max);
