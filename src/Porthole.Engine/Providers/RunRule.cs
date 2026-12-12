namespace Porthole.Engine.Providers;

/// <summary>
/// How an implementation runs one action: a request on its connection, or a command. Arguments appear in the path
/// or the command's arguments as <c>{name}</c>.
/// </summary>
/// <param name="Action">
/// The action it runs.
/// </param>
/// <param name="Method">
/// The request's method, or null for a command.
/// </param>
/// <param name="Path">
/// The request's path.
/// </param>
/// <param name="Program">
/// The command's program, or null for a request.
/// </param>
/// <param name="Arguments">
/// The command's arguments.
/// </param>
public sealed record RunRule(String Action, String? Method, String Path, String? Program, String[] Arguments);
