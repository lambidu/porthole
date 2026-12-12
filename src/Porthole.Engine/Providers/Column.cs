using Porthole.Engine.Expressions;

namespace Porthole.Engine.Providers;

/// <summary>
/// How a Table's column is read from each row's JSON.
/// </summary>
/// <param name="Name">
/// The column's name, one the output declares.
/// </param>
/// <param name="Path">
/// Where the value is, from the row.
/// </param>
/// <param name="Value">
/// An expression that reworks the value found, read as <c>it</c>, or null to keep it.
/// </param>
public sealed record Column(String Name, JsonPath Path, Expression? Value);
