using System.Globalization;

namespace Porthole.Engine.Expressions;

/// <summary>
/// Reads an expression's text and turns it into a delegate that evaluates it, by recursive descent: the conditional,
/// then <c>??</c>, <c>or</c>, <c>and</c>, <c>not</c>, comparisons, sums, products, signs and paths.
/// </summary>
internal sealed class Parser {
	private readonly String text;
	private Token current;

	public Parser(String text, Int32 start) {
		this.text = text;
		this.current = this.Read(start);
	}

	/// <summary>
	/// Where the next unread token starts; a template reads its format from here.
	/// </summary>
	public Int32 Position {
		get {
			return this.current.Start;
		}
	}

	/// <summary>
	/// The symbol the next unread token is, or an empty string for anything else.
	/// </summary>
	public String NextSymbol {
		get {
			return this.current.Kind == TokenKind.Symbol ? this.current.Text : String.Empty;
		}
	}

	public Func<Scope, Object?> ParseExpression() {
		var condition = this.ParseCoalesce();
		if (!this.Accept("?")) {
			return condition;
		}
		var then = this.ParseExpression();
		this.Expect(":");
		var otherwise = this.ParseExpression();
		return (scope) => {
			return Values.Truth(condition(scope)) ? then(scope) : otherwise(scope);
		};
	}

	public void ExpectEnd() {
		if (this.current.Kind != TokenKind.End) {
			throw new ExpressionException($"Unexpected '{this.current.Text}'.", this.current.Start);
		}
	}

	private Func<Scope, Object?> ParseCoalesce() {
		var left = this.ParseOr();
		while (this.Accept("??")) {
			var first = left;
			var fallback = this.ParseOr();
			left = (scope) => {
				return first(scope) ?? fallback(scope);
			};
		}
		return left;
	}

	private Func<Scope, Object?> ParseOr() {
		var left = this.ParseAnd();
		while (this.AcceptWord("or")) {
			var first = left;
			var second = this.ParseAnd();
			left = (scope) => {
				return Values.Truth(first(scope)) || Values.Truth(second(scope));
			};
		}
		return left;
	}

	private Func<Scope, Object?> ParseAnd() {
		var left = this.ParseNot();
		while (this.AcceptWord("and")) {
			var first = left;
			var second = this.ParseNot();
			left = (scope) => {
				return Values.Truth(first(scope)) && Values.Truth(second(scope));
			};
		}
		return left;
	}

	private Func<Scope, Object?> ParseNot() {
		if (this.AcceptWord("not")) {
			var operand = this.ParseNot();
			return (scope) => {
				return !Values.Truth(operand(scope));
			};
		}
		return this.ParseComparison();
	}

	private Func<Scope, Object?> ParseComparison() {
		var left = this.ParseSum();
		var symbol = this.NextSymbol;
		if (symbol is not ("==" or "!=" or "<" or "<=" or ">" or ">=")) {
			return left;
		}
		this.Advance();
		var right = this.ParseSum();
		switch (symbol) {
			case "==":
				return (scope) => {
					return Values.Same(left(scope), right(scope));
				};
			case "!=":
				return (scope) => {
					return !Values.Same(left(scope), right(scope));
				};
			default:
				return (scope) => {
					var a = Values.Number(left(scope));
					var b = Values.Number(right(scope));
					if (a is null || b is null) {
						return false;
					}
					return symbol switch {
						"<" => a.Value < b.Value,
						"<=" => a.Value <= b.Value,
						">" => a.Value > b.Value,
						_ => a.Value >= b.Value,
					};
				};
		}
	}

	private Func<Scope, Object?> ParseSum() {
		var left = this.ParseProduct();
		while (this.NextSymbol is "+" or "-") {
			var symbol = this.NextSymbol;
			this.Advance();
			left = Parser.Arithmetic(symbol, left, this.ParseProduct());
		}
		return left;
	}

	private Func<Scope, Object?> ParseProduct() {
		var left = this.ParseSign();
		while (this.NextSymbol is "*" or "/") {
			var symbol = this.NextSymbol;
			this.Advance();
			left = Parser.Arithmetic(symbol, left, this.ParseSign());
		}
		return left;
	}

	private Func<Scope, Object?> ParseSign() {
		if (this.Accept("-")) {
			var operand = this.ParseSign();
			return (scope) => {
				return -Values.Number(operand(scope));
			};
		}
		return this.ParsePath();
	}

	private Func<Scope, Object?> ParsePath() {
		var target = this.ParsePrimary();
		while (true) {
			if (this.Accept(".")) {
				var name = this.ExpectName();
				var owner = target;
				target = (scope) => {
					return owner(scope) is IReadOnlyDictionary<String, Object?> record && record.TryGetValue(name, out var found) ? found : null;
				};
			} else if (this.Accept("[")) {
				var index = this.ParseExpression();
				this.Expect("]");
				var owner = target;
				target = (scope) => {
					return Parser.Item(owner(scope), index(scope));
				};
			} else {
				return target;
			}
		}
	}

	private Func<Scope, Object?> ParsePrimary() {
		var token = this.current;
		switch (token.Kind) {
			case TokenKind.Number:
				this.Advance();
				var number = Double.Parse(token.Text, CultureInfo.InvariantCulture);
				return (scope) => {
					return number;
				};
			case TokenKind.Text:
				this.Advance();
				var text = token.Text;
				return (scope) => {
					return text;
				};
			case TokenKind.Name:
				this.Advance();
				if (this.Accept("(")) {
					return Functions.Call(token.Text, this.ParseArguments(), token.Start);
				}
				return Parser.Name(token.Text);
			default:
				if (this.Accept("(")) {
					var inner = this.ParseExpression();
					this.Expect(")");
					return inner;
				}
				throw new ExpressionException(token.Kind == TokenKind.End ? "The expression ends too soon." : $"Unexpected '{token.Text}'.", token.Start);
		}
	}

	private List<Func<Scope, Object?>> ParseArguments() {
		var arguments = new List<Func<Scope, Object?>>();
		if (this.Accept(")")) {
			return arguments;
		}
		do {
			arguments.Add(this.ParseExpression());
		} while (this.Accept(","));
		this.Expect(")");
		return arguments;
	}

	private static Func<Scope, Object?> Name(String name) {
		switch (name) {
			case "true":
				return (scope) => {
					return true;
				};
			case "false":
				return (scope) => {
					return false;
				};
			case "null":
				return (scope) => {
					return null;
				};
			default:
				return (scope) => {
					return scope.Values.TryGetValue(name, out var found) ? found : (name == "now" ? scope.Now : null);
				};
		}
	}

	private static Func<Scope, Object?> Arithmetic(String symbol, Func<Scope, Object?> left, Func<Scope, Object?> right) {
		return (scope) => {
			var a = Values.Number(left(scope));
			var b = Values.Number(right(scope));
			if (a is null || b is null) {
				return null;
			}
			return symbol switch {
				"+" => a.Value + b.Value,
				"-" => a.Value - b.Value,
				"*" => a.Value * b.Value,
				_ => b.Value == 0 ? null : a.Value / b.Value,
			};
		};
	}

	private static Object? Item(Object? owner, Object? index) {
		if (owner is IReadOnlyDictionary<String, Object?> record && index is String key) {
			return record.TryGetValue(key, out var found) ? found : null;
		}
		if (owner is IReadOnlyList<Object?> list && Values.Number(index) is Double number) {
			var position = (Int32)number;
			return position >= 0 && position < list.Count ? list[position] : null;
		}
		return null;
	}

	private Boolean Accept(String symbol) {
		if (this.current.Kind == TokenKind.Symbol && this.current.Text == symbol) {
			this.Advance();
			return true;
		}
		return false;
	}

	private Boolean AcceptWord(String word) {
		if (this.current.Kind == TokenKind.Name && this.current.Text == word) {
			this.Advance();
			return true;
		}
		return false;
	}

	private void Expect(String symbol) {
		if (!this.Accept(symbol)) {
			throw new ExpressionException(this.current.Kind == TokenKind.End ? $"Expected '{symbol}' before the end." : $"Expected '{symbol}', found '{this.current.Text}'.", this.current.Start);
		}
	}

	private String ExpectName() {
		var token = this.current;
		if (token.Kind != TokenKind.Name) {
			throw new ExpressionException("Expected a name after '.'.", token.Start);
		}
		this.Advance();
		return token.Text;
	}

	private void Advance() {
		this.current = this.Read(this.current.End);
	}

	private Token Read(Int32 position) {
		while (position < this.text.Length && Char.IsWhiteSpace(this.text[position])) {
			position++;
		}
		if (position >= this.text.Length) {
			return new Token(TokenKind.End, String.Empty, position, position);
		}

		var first = this.text[position];
		if (Char.IsDigit(first)) {
			var end = position;
			while (end < this.text.Length && (Char.IsDigit(this.text[end]) || this.text[end] == '.')) {
				end++;
			}
			return new Token(TokenKind.Number, this.text[position..end], position, end);
		}
		if (Char.IsLetter(first) || first == '_') {
			var end = position;
			while (end < this.text.Length && (Char.IsLetterOrDigit(this.text[end]) || this.text[end] == '_')) {
				end++;
			}
			return new Token(TokenKind.Name, this.text[position..end], position, end);
		}
		if (first is '\'' or '"') {
			var close = this.text.IndexOf(first, position + 1);
			if (close < 0) {
				throw new ExpressionException("The text is never closed.", position);
			}
			return new Token(TokenKind.Text, this.text[(position + 1)..close], position, close + 1);
		}
		foreach (var symbol in Parser.Symbols) {
			if (String.CompareOrdinal(this.text, position, symbol, 0, symbol.Length) == 0) {
				return new Token(TokenKind.Symbol, symbol, position, position + symbol.Length);
			}
		}
		throw new ExpressionException($"Unexpected '{first}'.", position);
	}

	private static readonly String[] Symbols = ["??", "==", "!=", "<=", ">=", "<", ">", "+", "-", "*", "/", "(", ")", "[", "]", ".", ",", "?", ":", "}"];

	private enum TokenKind {
		Number,
		Text,
		Name,
		Symbol,
		End,
	}

	private readonly record struct Token(TokenKind Kind, String Text, Int32 Start, Int32 End);
}
