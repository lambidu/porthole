namespace Porthole.Engine.Providers;

/// <summary>
/// What is known about one output right now. Each change replaces the whole state, so a reader always sees one
/// consistent moment.
/// </summary>
/// <param name="Output">
/// The output in the contract.
/// </param>
/// <param name="Freshness">
/// Whether its value can be trusted.
/// </param>
/// <param name="Latest">
/// Its latest value, or null while waiting.
/// </param>
/// <param name="Error">
/// Why the last fetch failed, or null.
/// </param>
/// <param name="History">
/// Its recent values, oldest first.
/// </param>
/// <param name="Rows">
/// A Table's latest rows, each a value per column, or null before the first fetch.
/// </param>
/// <param name="Raw">
/// The text the latest value or error was read from, or null before the first fetch or when the fetch itself failed.
/// </param>
public sealed record OutputState(Output Output, Freshness Freshness, Metric? Latest, String? Error, IReadOnlyList<Metric> History, IReadOnlyList<IReadOnlyDictionary<String, Object?>>? Rows = null, String? Raw = null);
