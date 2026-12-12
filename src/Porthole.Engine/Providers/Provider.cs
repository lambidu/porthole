using System.Xml.Linq;
using Porthole.Engine.Definitions;

namespace Porthole.Engine.Providers;

/// <summary>
/// A provider definition: a contract of outputs, written once, and the implementations that can fulfil it.
/// </summary>
public sealed class Provider {

	private Provider(String name, Output[] outputs, Implementation[] implementations) {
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
	/// The ways of fulfilling the contract, in the order they are tried.
	/// </summary>
	public IReadOnlyList<Implementation> Implementations { get; }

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
			return new Output(reader.Required(element, "name"), reader.Enum<Shape>(element, "shape"), reader.Optional(element, "unit") ?? String.Empty, reader.Number(element, "max"));
		}).ToArray();

		var implementations = root.Elements("Implementation").Select((element) => {
			return Provider.ParseImplementation(reader, element, outputs);
		}).ToArray();

		return new Provider(name, outputs, implementations);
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

	private static Implementation ParseImplementation(Reader reader, XElement element, Output[] outputs) {
		var type = reader.Enum<ProviderType>(element, "type");
		var file = element.Element("File");
		var command = element.Element("Command");
		if (type == ProviderType.File && file is null) {
			throw reader.Error(element, "A file implementation needs a <File path=\"...\" />.");
		}
		if (type == ProviderType.Command && command is null) {
			throw reader.Error(element, "A command implementation needs a <Command program=\"...\" />.");
		}

		var fills = element.Elements("Fill").Select((fill) => {
			var output = reader.Required(fill, "output");
			if (!outputs.Any((candidate) => {
				return candidate.Name == output;
			})) {
				throw reader.Error(fill, $"There is no output '{output}' in the contract.");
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
			Program = command is null ? String.Empty : reader.Required(command, "program"),
			Arguments = command is null ? [] : [.. command.Elements("Arg").Select((argument) => {
				return argument.Value;
			})],
			Fills = fills,
		};
	}
}
