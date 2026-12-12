namespace Porthole.Engine.Providers;

/// <summary>
/// An action a provider's contract declares.
/// </summary>
/// <param name="Name">
/// The action's name.
/// </param>
/// <param name="Params">
/// The names of the arguments it takes.
/// </param>
/// <param name="Destructive">
/// Whether it asks for a second tap before it runs.
/// </param>
public sealed record ProviderAction(String Name, String[] Params, Boolean Destructive);
