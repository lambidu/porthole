using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Porthole.Engine.Expressions;

namespace Porthole.Engine.Definitions;

/// <summary>
/// Reads one definition file's XML, turning every problem into a <see cref="DefinitionException" /> that names the
/// file and line.
/// </summary>
internal sealed class Reader {

	/// <summary>
	/// The namespace of engine elements, bound to the prefix <c>p</c> in every file without being declared.
	/// </summary>
	public static readonly XNamespace Engine = "urn:porthole";

	private readonly String file;

	public Reader(String file) {
		this.file = file;
	}

	public XElement Root(String xml, String name) {
		XDocument document;
		try {
			var names = new XmlNamespaceManager(new NameTable());
			names.AddNamespace("p", Reader.Engine.NamespaceName);
			using (var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings(), new XmlParserContext(null, names, null, XmlSpace.None))) {
				document = XDocument.Load(reader, LoadOptions.SetLineInfo);
			}
		} catch (XmlException error) {
			throw new DefinitionException(error.Message, this.file, error.LineNumber);
		}
		var root = document.Root!;
		if (root.Name.LocalName != name) {
			throw this.Error(root, $"Expected <{name}>, found <{root.Name.LocalName}>.");
		}
		return root;
	}

	public String Required(XElement element, String attribute) {
		var value = (String?)element.Attribute(attribute);
		if (String.IsNullOrWhiteSpace(value)) {
			throw this.Error(element, $"<{element.Name.LocalName}> needs a {attribute}.");
		}
		return value;
	}

	public String? Optional(XElement element, String attribute) {
		return (String?)element.Attribute(attribute);
	}

	public String[] List(XElement element, String attribute) {
		var value = (String?)element.Attribute(attribute) ?? String.Empty;
		return value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
	}

	public Double? Number(XElement element, String attribute) {
		var value = (String?)element.Attribute(attribute);
		if (value is null) {
			return null;
		}
		if (!Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) {
			throw this.Error(element, $"{attribute} '{value}' is not a number.");
		}
		return number;
	}

	public Int32 Integer(XElement element, String attribute) {
		var value = this.Required(element, attribute);
		if (!Int32.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)) {
			throw this.Error(element, $"{attribute} '{value}' is not a whole number.");
		}
		return number;
	}

	public TEnum Enum<TEnum>(XElement element, String attribute) where TEnum : struct, System.Enum {
		var value = this.Required(element, attribute);
		if (!System.Enum.TryParse<TEnum>(value, true, out var parsed) || !System.Enum.IsDefined(parsed)) {
			throw this.Error(element, $"{attribute} '{value}' is not one of {String.Join(", ", System.Enum.GetNames<TEnum>())}.");
		}
		return parsed;
	}

	public TimeSpan Duration(XElement element, String attribute, TimeSpan fallback) {
		var value = (String?)element.Attribute(attribute);
		if (value is null) {
			return fallback;
		}
		var (digits, unit) = value.EndsWith("ms", StringComparison.Ordinal) ? (value[..^2], 0.001)
			: value.EndsWith('s') ? (value[..^1], 1.0)
			: value.EndsWith('m') ? (value[..^1], 60.0)
			: value.EndsWith('h') ? (value[..^1], 3600.0)
			: (value, 0.0);
		if (unit == 0 || !Double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || number <= 0) {
			throw this.Error(element, $"{attribute} '{value}' is not a duration such as 500ms, 2s, 1m or 1h.");
		}
		return TimeSpan.FromSeconds(number * unit);
	}

	public Expression Expression(XElement element) {
		try {
			return Expressions.Expression.Parse(element.Value);
		} catch (ExpressionException error) {
			throw this.Error(element, error.Message);
		}
	}

	public Expression Expression(XElement element, String attribute) {
		try {
			return Expressions.Expression.Parse(this.Required(element, attribute));
		} catch (ExpressionException error) {
			throw this.Error(element, error.Message);
		}
	}

	public Template Template(XObject node, String text) {
		try {
			return Expressions.Template.Parse(text);
		} catch (ExpressionException error) {
			throw this.Error(node, error.Message);
		}
	}

	public DefinitionException Error(XObject node, String message) {
		var line = node is IXmlLineInfo info && info.HasLineInfo() ? info.LineNumber : 0;
		return new DefinitionException(message, this.file, line);
	}
}
