using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Porthole.Engine.Definitions;

namespace Porthole.Engine.Providers;

/// <summary>
/// A provider definition: a contract of outputs, written once, and the implementations that can fulfil it.
/// </summary>
public sealed class Provider {

	private Provider(String name, Output[] outputs, Implementation[] implementations, ProviderAction[] actions, String file, String hash) {
		this.File = file;
		this.Hash = hash;
		this.Actions = actions;
		this.Name = name;
		this.Outputs = outputs;
		this.Implementations = implementations;
	}

	/// <summary>
	/// The provider's name, the first half of every output's address.
	/// </summary>
	public String Name { get; }

	/// <summary>
	/// The outputs its contract promises.
	/// </summary>
	public IReadOnlyList<Output> Outputs { get; }

	/// <summary>
	/// The actions its contract declares.
	/// </summary>
	public IReadOnlyList<ProviderAction> Actions { get; }

	/// <summary>
	/// The ways of fulfilling the contract, in the order they are tried.
	/// </summary>
	public IReadOnlyList<Implementation> Implementations { get; }

	/// <summary>
	/// The name of the file it was read from, such as <c>gpu.xml</c>.
	/// </summary>
	public String File { get; }

	/// <summary>
	/// A SHA-256 of the file's content, in hex, which an approval is tied to.
	/// </summary>
	public String Hash { get; }

	/// <summary>
	/// Whether it runs a command or declares an action, and so may not run until the owner approves it.
	/// </summary>
	public Boolean NeedsApproval {
		get {
			return this.Actions.Count > 0 || this.Implementations.Any((implementation) => {
				return implementation.Type == ProviderType.Command;
			});
		}
	}

	/// <summary>
	/// Reads a provider definition.
	/// </summary>
	/// <param name="xml">
	/// The file's content.
	/// </param>
	/// <param name="file">
	/// The file's name, for errors.
	/// </param>
	/// <returns>
	/// The provider.
	/// </returns>
	/// <exception cref="DefinitionException">
	/// The file is malformed or contradicts itself.
	/// </exception>
	public static Provider Parse(String xml, String file) {
		ArgumentNullException.ThrowIfNull(xml);
		ArgumentNullException.ThrowIfNull(file);

		var reader = new Reader(file);
		var root = reader.Root(xml, "Provider");
		var name = reader.Required(root, "name");

		var outputs = root.Elements("Output").Select((element) => {
			return new Output(reader.Required(element, "name"), reader.Enum<Shape>(element, "shape"), reader.Optional(element, "unit") ?? String.Empty, reader.Number(element, "max"), reader.List(element, "columns"));
		}).ToArray();

		var actions = root.Element("Actions")?.Elements("Action").Select((element) => {
			return new ProviderAction(reader.Required(element, "name"), reader.List(element, "params"), reader.Optional(element, "destructive") == "true");
		}).ToArray() ?? [];

		var implementations = root.Elements("Implementation").Select((element) => {
			return Provider.ParseImplementation(reader, element, outputs, actions);
		}).ToArray();

		return new Provider(name, outputs, implementations, actions, System.IO.Path.GetFileName(file), Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(xml))));
	}

	/// <summary>
	/// Picks the first implementation whose OS and required tools fit this machine.
	/// </summary>
	/// <param name="os">
	/// This machine's OS: <c>linux</c>, <c>windows</c> or <c>macos</c>.
	/// </param>
	/// <param name="tools">
	/// Where required tools are looked for.
	/// </param>
	/// <returns>
	/// The implementation, or null when none fits.
	/// </returns>
	public Implementation? Pick(String os, ToolPath tools) {
		ArgumentNullException.ThrowIfNull(tools);

		return this.Implementations.FirstOrDefault((implementation) => {
			var osFits = implementation.Os.Length == 0 || implementation.Os.Contains(os, StringComparer.OrdinalIgnoreCase);
			return osFits && implementation.Requires.All((tool) => {
				return tools.Find(tool) is not null;
			});
		});
	}

	private static JsonPath Path(Reader reader, XElement element) {
		try {
			return JsonPath.Parse(reader.Required(element, "path"));
		} catch (FormatException error) {
			throw reader.Error(element, error.Message);
		}
	}

	private static Implementation ParseImplementation(Reader reader, XElement element, Output[] outputs, ProviderAction[] actions) {
		var type = reader.Enum<ProviderType>(element, "type");
		var file = element.Element("File");
		var command = element.Element("Command");
		var http = element.Element("Http");
		if (type == ProviderType.File && file is null) {
			throw reader.Error(element, "A file implementation needs a <File path=\"...\" />.");
		}
		if (type == ProviderType.Command && command is null) {
			throw reader.Error(element, "A command implementation needs a <Command program=\"...\" />.");
		}
		if (type == ProviderType.Http && http is null) {
			throw reader.Error(element, "An http implementation needs an <Http socket=\"...\" />.");
		}

		var fills = element.Elements("Fill").Select((fill) => {
			var output = reader.Required(fill, "output");
			var declared = outputs.FirstOrDefault((candidate) => {
				return candidate.Name == output;
			});
			if (declared is null) {
				throw reader.Error(fill, $"There is no output '{output}' in the contract.");
			}
			var rows = fill.Element("Rows");
			if (rows is not null) {
				return new Fill(output, null, false, false, null, null) {
					Get = reader.Required(fill.Element("Get") ?? throw reader.Error(fill, "A <Fill> with <Rows> needs a <Get path=\"...\" />."), "path"),
					Rows = Provider.Path(reader, rows),
					Columns = [.. rows.Elements("Column").Select((column) => {
						var name = reader.Required(column, "name");
						if (!declared.Columns.Contains(name)) {
							throw reader.Error(column, $"'{output}' declares no column '{name}'.");
						}
						return new Column(name, Provider.Path(reader, column), reader.Optional(column, "value") is null ? null : reader.Expression(column, "value"));
					})],
				};
			}
			var value = fill.Element("Value") ?? throw reader.Error(fill, "A <Fill> needs a <Value>.");
			var regex = fill.Element("Regex");
			var max = fill.Element("Max");
			return new Fill(
				output,
				regex is null ? null : reader.Required(regex, "pattern"),
				regex is not null && reader.Optional(regex, "match") == "last",
				fill.Element("Csv") is not null,
				reader.Expression(value),
				max is null ? null : reader.Expression(max)
			);
		}).ToArray();

		return new Implementation {
			Os = reader.List(element, "os"),
			Requires = reader.List(element, "requires"),
			Type = type,
			Interval = reader.Duration(element, "interval", TimeSpan.FromSeconds(5)),
			Timeout = reader.Duration(element, "timeout", TimeSpan.FromSeconds(10)),
			Path = file is null ? String.Empty : reader.Required(file, "path"),
			Socket = http is null ? String.Empty : reader.Required(http, "socket"),
			Program = command is null ? String.Empty : reader.Required(command, "program"),
			Arguments = command is null ? [] : [.. command.Elements("Arg").Select((argument) => {
				return argument.Value;
			})],
			Fills = fills,
			Runs = [.. element.Elements("Run").Select((run) => {
				var action = reader.Required(run, "action");
				if (!actions.Any((candidate) => {
					return candidate.Name == action;
				})) {
					throw reader.Error(run, $"There is no action '{action}' in the contract.");
				}
				var program = reader.Optional(run, "program");
				return new RunRule(
					action,
					program is null ? reader.Required(run, "method") : null,
					program is null ? reader.Required(run, "path") : String.Empty,
					program,
					[.. run.Elements("Arg").Select((argument) => {
						return argument.Value;
					})]
				);
			})],
		};
	}
}
