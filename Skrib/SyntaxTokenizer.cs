using System;
using System.Collections.Generic;

namespace Skrib;

/// <summary>Kinds of text the syntax highlighter colors.</summary>
public enum SyntaxKind
{
    Keyword,
    String,
    Comment,
    Number,
    Type,
    Function,
    Operator,
    Literal,
    Property,
}

/// <summary>One colored span inside the document text. Positions are UTF-16 offsets.</summary>
public readonly record struct SyntaxToken(SyntaxKind Kind, int Start, int Length);

/// <summary>
/// Single-pass, allocation-light tokenizer for the supported languages. It never modifies the
/// text: it only returns colored spans, so the document content stays plain text. Deliberately
/// free of any WinUI dependency so the rules stay verifiable headlessly.
/// </summary>
public static class SyntaxTokenizer
{
    public static List<SyntaxToken> Tokenize(string text, SyntaxLanguage language)
    {
        var tokens = new List<SyntaxToken>();
        if (string.IsNullOrEmpty(text) || language == SyntaxLanguage.None) return tokens;
        try
        {
            switch (language)
            {
                case SyntaxLanguage.Xml:
                    TokenizeMarkup(text, tokens, html: false);
                    break;
                case SyntaxLanguage.Html:
                    TokenizeMarkup(text, tokens, html: true);
                    break;
                case SyntaxLanguage.Markdown:
                    TokenizeMarkdown(text, tokens);
                    break;
                case SyntaxLanguage.Css:
                    TokenizeCss(text, tokens);
                    break;
                case SyntaxLanguage.Json:
                    TokenizeJson(text, tokens);
                    break;
                case SyntaxLanguage.Yaml:
                    TokenizeYamlIni(text, tokens, yaml: true);
                    break;
                case SyntaxLanguage.Ini:
                    TokenizeYamlIni(text, tokens, yaml: false);
                    break;
                default:
                    TokenizeCode(text, 0, text.Length, tokens, RulesOf(language));
                    break;
            }
        }
        catch (Exception)
        {
            // Highlighting is cosmetic: a tokenizer edge case must never break editing.
            tokens.Clear();
        }
        return tokens;
    }

    #region Language rules

    private sealed class Rules
    {
        public string[] LineComments = Array.Empty<string>();
        public (string Open, string Close)[] BlockComments = Array.Empty<(string, string)>();
        public bool SingleQuotes;
        public bool Backticks;
        public bool TripleQuotes;
        public bool BackslashEscapes;
        public bool DoubledQuoteEscapes;
        public bool VerbatimStrings;
        public bool NumericSuffix;
        public bool HashPreprocessor;
        public bool UppercaseTypes;
        public HashSet<string> Keywords = new(StringComparer.Ordinal);
        public HashSet<string> Literals = new(StringComparer.Ordinal);
        public HashSet<string> Types = new(StringComparer.Ordinal);
    }

    private static HashSet<string> Set(string words, bool ignoreCase = false)
    {
        var set = new HashSet<string>(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var word in words.Split(' ', StringSplitOptions.RemoveEmptyEntries)) set.Add(word);
        return set;
    }

    private static readonly Dictionary<SyntaxLanguage, Rules> RuleTable = BuildRules();

    private static Dictionary<SyntaxLanguage, Rules> BuildRules()
    {
        var table = new Dictionary<SyntaxLanguage, Rules>();

        table[SyntaxLanguage.JavaScript] = new Rules
        {
            LineComments = new[] { "//" },
            BlockComments = new[] { ("/*", "*/") },
            SingleQuotes = true,
            Backticks = true,
            BackslashEscapes = true,
            UppercaseTypes = true,
            Keywords = Set("break case catch class const continue debugger default delete do else export extends finally for function if import in instanceof let new return super switch this throw try typeof var void while with yield async await of static get set as from constructor interface type enum implements private protected public readonly declare namespace abstract keyof infer is asserts module require"),
            Literals = Set("true false null undefined NaN Infinity"),
            Types = Set("Array Object String Number Boolean Promise Map Set Date RegExp Error Function Record Partial"),
        };

        table[SyntaxLanguage.TypeScript] = new Rules
        {
            LineComments = new[] { "//" },
            BlockComments = new[] { ("/*", "*/") },
            SingleQuotes = true,
            Backticks = true,
            BackslashEscapes = true,
            UppercaseTypes = true,
            Keywords = Set("break case catch class const continue debugger default delete do else export extends finally for function if import in instanceof let new return super switch this throw try typeof var void while with yield async await of static get set as from constructor interface type enum implements private protected public readonly declare namespace abstract keyof infer is asserts module require"),
            Literals = Set("true false null undefined NaN Infinity"),
            Types = Set("string number boolean any unknown never object symbol bigint Array Object String Number Boolean Promise Map Set Date RegExp Error Function Record Partial Readonly"),
        };

        table[SyntaxLanguage.CSharp] = new Rules
        {
            LineComments = new[] { "//" },
            BlockComments = new[] { ("/*", "*/") },
            SingleQuotes = true,
            BackslashEscapes = true,
            VerbatimStrings = true,
            NumericSuffix = true,
            HashPreprocessor = true,
            UppercaseTypes = true,
            Keywords = Set("abstract as async await base break case catch checked class const continue default delegate do else enum event explicit extern finally fixed for foreach goto if implicit in interface internal is lock namespace new operator out override params private protected public readonly ref return sealed sizeof stackalloc static struct switch this throw try typeof unchecked unsafe using virtual volatile while var yield partial record with when where get set init global nameof dynamic"),
            Literals = Set("true false null"),
            Types = Set("bool byte char decimal double float int long object sbyte short string uint ulong ushort void dynamic"),
        };

        table[SyntaxLanguage.Cpp] = new Rules
        {
            LineComments = new[] { "//" },
            BlockComments = new[] { ("/*", "*/") },
            SingleQuotes = true,
            BackslashEscapes = true,
            NumericSuffix = true,
            HashPreprocessor = true,
            UppercaseTypes = true,
            Keywords = Set("alignas alignof auto break case catch class const constexpr continue decltype default delete do dynamic_cast else enum explicit export extern for friend goto if inline mutable namespace new noexcept operator private protected public register reinterpret_cast return sizeof static static_assert static_cast struct switch template this thread_local throw try typedef typeid typename union using virtual volatile while define include ifdef ifndef endif pragma undef elif defined"),
            Literals = Set("true false nullptr NULL"),
            Types = Set("bool char char8_t char16_t char32_t double float int long short signed unsigned void wchar_t size_t string vector auto int8_t int16_t int32_t int64_t uint8_t uint16_t uint32_t uint64_t FILE"),
        };

        table[SyntaxLanguage.Python] = new Rules
        {
            LineComments = new[] { "#" },
            SingleQuotes = true,
            TripleQuotes = true,
            BackslashEscapes = true,
            UppercaseTypes = true,
            Keywords = Set("and as assert async await break class continue def del elif else except finally for from global if import in is lambda nonlocal not or pass raise return try while with yield match case self"),
            Literals = Set("True False None"),
            Types = Set("int float complex str bool list dict tuple set frozenset bytes bytearray object type Exception ValueError TypeError"),
        };

        table[SyntaxLanguage.Sql] = new Rules
        {
            LineComments = new[] { "--" },
            BlockComments = new[] { ("/*", "*/") },
            SingleQuotes = true,
            DoubledQuoteEscapes = true,
            UppercaseTypes = true,
            Keywords = Set("SELECT FROM WHERE INSERT INTO VALUES UPDATE SET DELETE CREATE TABLE ALTER DROP INDEX VIEW PRIMARY KEY FOREIGN REFERENCES NOT NULL UNIQUE JOIN INNER LEFT RIGHT OUTER FULL ON AS GROUP BY ORDER HAVING LIMIT OFFSET DISTINCT UNION ALL AND OR IN IS LIKE BETWEEN EXISTS CASE WHEN THEN ELSE END BEGIN COMMIT ROLLBACK TRANSACTION PROCEDURE FUNCTION TRIGGER DEFAULT CONSTRAINT CHECK ADD COLUMN RENAME TO ASC DESC IF TOP WITH RECURSIVE GRANT REVOKE", ignoreCase: true),
            Literals = Set("NULL TRUE FALSE", ignoreCase: true),
            Types = Set("INT INTEGER BIGINT SMALLINT TINYINT VARCHAR NVARCHAR CHAR NCHAR TEXT DATE TIME DATETIME TIMESTAMP DECIMAL NUMERIC FLOAT REAL DOUBLE BOOLEAN BIT BLOB CLOB", ignoreCase: true),
        };

        return table;
    }

    private static Rules RulesOf(SyntaxLanguage language)
    {
        return RuleTable.TryGetValue(language, out var rules) ? rules : new Rules();
    }

    #endregion

    #region Code tokenizer

    private static void TokenizeCode(string text, int start, int end, List<SyntaxToken> tokens, Rules rules)
    {
        int i = start;
        while (i < end)
        {
            char c = text[i];
            if (c == ' ' || c == '\t' || c == '\r' || c == '\n') { i++; continue; }

            // C/C# preprocessor directive: the '#' and the directive word are keywords.
            if (rules.HashPreprocessor && c == '#' && IsLineStart(text, start, i))
            {
                int j = i + 1;
                while (j < end && IsIdentPart(text[j])) j++;
                if (j > i + 1) tokens.Add(new SyntaxToken(SyntaxKind.Keyword, i, j - i));
                i = j;
                continue;
            }

            // Line comments.
            if (rules.LineComments.Length > 0)
            {
                bool matched = false;
                foreach (string prefix in rules.LineComments)
                {
                    if (!MatchesAt(text, i, end, prefix)) continue;
                    int e = i;
                    while (e < end && text[e] != '\r' && text[e] != '\n') e++;
                    tokens.Add(new SyntaxToken(SyntaxKind.Comment, i, e - i));
                    i = e;
                    matched = true;
                    break;
                }
                if (matched) continue;
            }

            // Block comments.
            if (rules.BlockComments.Length > 0)
            {
                bool matched = false;
                foreach (var (open, close) in rules.BlockComments)
                {
                    if (!MatchesAt(text, i, end, open)) continue;
                    int closeAt = text.IndexOf(close, i + open.Length, end - (i + open.Length), StringComparison.Ordinal);
                    int e = closeAt < 0 ? end : closeAt + close.Length;
                    tokens.Add(new SyntaxToken(SyntaxKind.Comment, i, e - i));
                    i = e;
                    matched = true;
                    break;
                }
                if (matched) continue;
            }

            // C# verbatim string: @"..." where "" is an escaped quote.
            if (rules.VerbatimStrings && c == '@' && i + 1 < end && text[i + 1] == '"')
            {
                int j = i + 2;
                while (j < end)
                {
                    if (text[j] == '"')
                    {
                        if (j + 1 < end && text[j + 1] == '"') { j += 2; continue; }
                        j++;
                        break;
                    }
                    j++;
                }
                tokens.Add(new SyntaxToken(SyntaxKind.String, i, j - i));
                i = j;
                continue;
            }

            // Python triple-quoted strings may span lines.
            if (rules.TripleQuotes && (c == '"' || c == '\'') && i + 2 < end && text[i + 1] == c && text[i + 2] == c)
            {
                string triple = new string(c, 3);
                int closeAt = text.IndexOf(triple, i + 3, end - (i + 3), StringComparison.Ordinal);
                int e = closeAt < 0 ? end : closeAt + 3;
                tokens.Add(new SyntaxToken(SyntaxKind.String, i, e - i));
                i = e;
                continue;
            }

            // Strings.
            if (c == '"' || (c == '\'' && rules.SingleQuotes) || (c == '`' && rules.Backticks))
            {
                bool multiline = c == '`' && rules.Backticks;
                int j = i + 1;
                while (j < end)
                {
                    char d = text[j];
                    if (d == '\\' && rules.BackslashEscapes && j + 1 < end) { j += 2; continue; }
                    if (d == c)
                    {
                        if (rules.DoubledQuoteEscapes && j + 1 < end && text[j + 1] == c) { j += 2; continue; }
                        j++;
                        break;
                    }
                    if ((d == '\r' || d == '\n') && !multiline) break;
                    j++;
                }
                tokens.Add(new SyntaxToken(SyntaxKind.String, i, j - i));
                i = j;
                continue;
            }

            // Numbers.
            if (char.IsDigit(c) || (c == '.' && i + 1 < end && char.IsDigit(text[i + 1])))
            {
                int j = ScanNumber(text, i, end, rules.NumericSuffix);
                if (j > i)
                {
                    tokens.Add(new SyntaxToken(SyntaxKind.Number, i, j - i));
                    i = j;
                    continue;
                }
            }

            // Identifiers: keyword, literal, type, or function call.
            if (IsIdentStart(c))
            {
                int j = i + 1;
                while (j < end && IsIdentPart(text[j])) j++;
                string word = text.Substring(i, j - i);
                SyntaxKind? kind = null;
                if (rules.Keywords.Contains(word)) kind = SyntaxKind.Keyword;
                else if (rules.Literals.Contains(word)) kind = SyntaxKind.Literal;
                else if (rules.Types.Contains(word)) kind = SyntaxKind.Type;
                else if (NextNonSpaceIsOpenParen(text, j, end)) kind = SyntaxKind.Function;
                else if (rules.UppercaseTypes && char.IsUpper(word[0])) kind = SyntaxKind.Type;
                if (kind.HasValue) tokens.Add(new SyntaxToken(kind.Value, i, j - i));
                i = j;
                continue;
            }

            // Operators.
            if (IsOperatorChar(c))
            {
                int j = i + 1;
                while (j < end && IsOperatorChar(text[j])) j++;
                tokens.Add(new SyntaxToken(SyntaxKind.Operator, i, j - i));
                i = j;
                continue;
            }

            i++;
        }
    }

    private static int ScanNumber(string text, int start, int end, bool suffix)
    {
        int i = start;
        if (text[i] == '0' && i + 1 < end && "xXbBoO".IndexOf(text[i + 1]) >= 0)
        {
            i += 2;
            while (i < end && (char.IsAsciiHexDigit(text[i]) || text[i] == '_')) i++;
        }
        else
        {
            while (i < end && (char.IsDigit(text[i]) || text[i] == '_')) i++;
            if (i < end && text[i] == '.' && !(i + 1 < end && text[i + 1] == '.'))
            {
                i++;
                while (i < end && (char.IsDigit(text[i]) || text[i] == '_')) i++;
            }
            if (i < end && (text[i] == 'e' || text[i] == 'E'))
            {
                int save = i;
                i++;
                if (i < end && (text[i] == '+' || text[i] == '-')) i++;
                if (i < end && char.IsDigit(text[i]))
                {
                    while (i < end && char.IsDigit(text[i])) i++;
                }
                else i = save;
            }
            if (suffix)
            {
                while (i < end && "uUlLfFdDmM".IndexOf(text[i]) >= 0) i++;
            }
        }
        return i;
    }

    #endregion

    #region JSON

    private static void TokenizeJson(string text, List<SyntaxToken> tokens)
    {
        int n = text.Length, i = 0;
        while (i < n)
        {
            char c = text[i];
            if (c == '"')
            {
                int j = i + 1;
                while (j < n)
                {
                    if (text[j] == '\\' && j + 1 < n) { j += 2; continue; }
                    if (text[j] == '"') { j++; break; }
                    if (text[j] == '\r' || text[j] == '\n') break;
                    j++;
                }
                int k = j;
                while (k < n && (text[k] == ' ' || text[k] == '\t')) k++;
                SyntaxKind kind = k < n && text[k] == ':' ? SyntaxKind.Property : SyntaxKind.String;
                tokens.Add(new SyntaxToken(kind, i, j - i));
                i = j;
                continue;
            }
            if (c == '-' || char.IsDigit(c))
            {
                int j = i;
                if (text[j] == '-') j++;
                bool digits = false;
                while (j < n && (char.IsDigit(text[j]) || text[j] == '.' || text[j] == 'e' || text[j] == 'E' || text[j] == '+' || text[j] == '-'))
                {
                    if (char.IsDigit(text[j])) digits = true;
                    j++;
                }
                if (digits)
                {
                    tokens.Add(new SyntaxToken(SyntaxKind.Number, i, j - i));
                    i = j;
                    continue;
                }
            }
            if (char.IsLetter(c))
            {
                int j = i + 1;
                while (j < n && char.IsLetter(text[j])) j++;
                string word = text.Substring(i, j - i);
                if (word == "true" || word == "false" || word == "null")
                    tokens.Add(new SyntaxToken(SyntaxKind.Literal, i, j - i));
                i = j;
                continue;
            }
            i++;
        }
    }

    #endregion

    #region CSS

    private static readonly HashSet<string> CssValueKeywords = Set("auto none block inline flex grid inline-block inline-flex absolute relative fixed sticky static solid dashed dotted double bold normal italic inherit initial unset revert transparent currentColor center left right top bottom middle repeat no-repeat cover contain pointer hidden visible scroll ease linear important", ignoreCase: true);

    private static void TokenizeCss(string text, List<SyntaxToken> tokens)
    {
        int n = text.Length, i = 0;
        var blockStack = new List<bool>();
        bool declarations = false;
        bool atStatementStart = false;
        bool atRulePrelude = false;
        bool atRuleNested = false;

        while (i < n)
        {
            char c = text[i];
            if (c == '/' && i + 1 < n && text[i + 1] == '*')
            {
                int closeAt = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                int e = closeAt < 0 ? n : closeAt + 2;
                tokens.Add(new SyntaxToken(SyntaxKind.Comment, i, e - i));
                i = e;
                continue;
            }
            if (c == '"' || c == '\'')
            {
                int j = i + 1;
                while (j < n)
                {
                    if (text[j] == '\\' && j + 1 < n) { j += 2; continue; }
                    if (text[j] == c) { j++; break; }
                    if (text[j] == '\r' || text[j] == '\n') break;
                    j++;
                }
                tokens.Add(new SyntaxToken(SyntaxKind.String, i, j - i));
                i = j;
                continue;
            }
            if (c == '@')
            {
                int j = i + 1;
                while (j < n && IsIdentPart(text[j])) j++;
                tokens.Add(new SyntaxToken(SyntaxKind.Keyword, i, j - i));
                if (!declarations || atStatementStart)
                {
                    atRulePrelude = true;
                    string name = text.Substring(i, j - i).ToLowerInvariant();
                    atRuleNested = name == "@media" || name == "@supports" || name == "@keyframes" || name == "@-webkit-keyframes"
                        || name == "@layer" || name == "@container" || name == "@scope" || name == "@document";
                }
                i = j;
                continue;
            }
            if (c == '{')
            {
                bool nested = atRulePrelude && atRuleNested;
                blockStack.Add(!nested);
                declarations = !nested;
                atStatementStart = declarations;
                atRulePrelude = false;
                atRuleNested = false;
                tokens.Add(new SyntaxToken(SyntaxKind.Operator, i, 1));
                i++;
                continue;
            }
            if (c == '}')
            {
                if (blockStack.Count > 0) blockStack.RemoveAt(blockStack.Count - 1);
                declarations = blockStack.Count > 0 && blockStack[blockStack.Count - 1];
                atStatementStart = false;
                tokens.Add(new SyntaxToken(SyntaxKind.Operator, i, 1));
                i++;
                continue;
            }
            if (c == ' ' || c == '\t' || c == '\r' || c == '\n') { i++; continue; }

            if (declarations)
            {
                if (atStatementStart && IsIdentStart(c))
                {
                    int j = i + 1;
                    while (j < n && IsIdentPart(text[j])) j++;
                    int k = j;
                    while (k < n && (text[k] == ' ' || text[k] == '\t')) k++;
                    if (k < n && text[k] == ':')
                    {
                        tokens.Add(new SyntaxToken(SyntaxKind.Property, i, j - i));
                        atStatementStart = false;
                        i = j;
                        continue;
                    }
                    atStatementStart = false;
                    EmitCssWord(text, tokens, i, j);
                    i = j;
                    continue;
                }
                if (IsIdentStart(c))
                {
                    int j = i + 1;
                    while (j < n && IsIdentPart(text[j])) j++;
                    EmitCssWord(text, tokens, i, j);
                    i = j;
                    continue;
                }
                if (c == '#')
                {
                    int j = i + 1;
                    while (j < n && char.IsAsciiHexDigit(text[j])) j++;
                    if (j > i + 1)
                    {
                        tokens.Add(new SyntaxToken(SyntaxKind.Number, i, j - i));
                        i = j;
                        continue;
                    }
                }
                if (char.IsDigit(c) || (c == '.' && i + 1 < n && char.IsDigit(text[i + 1])))
                {
                    int j = ScanNumber(text, i, n, suffix: false);
                    if (j < n && text[j] == '%') j++;
                    tokens.Add(new SyntaxToken(SyntaxKind.Number, i, j - i));
                    i = j;
                    continue;
                }
                if (c == ';')
                {
                    tokens.Add(new SyntaxToken(SyntaxKind.Operator, i, 1));
                    atStatementStart = true;
                    i++;
                    continue;
                }
                if (IsOperatorChar(c) || c == ',' || c == '!' || c == '(' || c == ')' || c == '[' || c == ']')
                {
                    tokens.Add(new SyntaxToken(SyntaxKind.Operator, i, 1));
                    i++;
                    continue;
                }
                i++;
                continue;
            }

            // Selector or at-rule prelude.
            if (IsIdentStart(c))
            {
                int j = i + 1;
                while (j < n && IsIdentPart(text[j])) j++;
                tokens.Add(new SyntaxToken(SyntaxKind.Type, i, j - i));
                i = j;
                continue;
            }
            if (char.IsDigit(c))
            {
                int j = ScanNumber(text, i, n, suffix: false);
                if (j < n && text[j] == '%') j++;
                tokens.Add(new SyntaxToken(SyntaxKind.Number, i, j - i));
                i = j;
                continue;
            }
            if (IsOperatorChar(c) || c == ',' || c == '[' || c == ']' || c == '#' || c == '(' || c == ')')
            {
                tokens.Add(new SyntaxToken(SyntaxKind.Operator, i, 1));
                i++;
                continue;
            }
            i++;
        }
    }

    private static void EmitCssWord(string text, List<SyntaxToken> tokens, int start, int end)
    {
        int k = end;
        while (k < text.Length && (text[k] == ' ' || text[k] == '\t')) k++;
        string word = text.Substring(start, end - start);
        if (k < text.Length && text[k] == '(') tokens.Add(new SyntaxToken(SyntaxKind.Function, start, end - start));
        else if (CssValueKeywords.Contains(word)) tokens.Add(new SyntaxToken(SyntaxKind.Keyword, start, end - start));
    }

    #endregion

    #region Markup (XML / HTML)

    private static void TokenizeMarkup(string text, List<SyntaxToken> tokens, bool html)
    {
        int n = text.Length, i = 0;
        while (i < n)
        {
            char c = text[i];
            if (c == '<')
            {
                if (MatchesAt(text, i, n, "<!--"))
                {
                    int closeAt = text.IndexOf("-->", i + 4, StringComparison.Ordinal);
                    int e = closeAt < 0 ? n : closeAt + 3;
                    tokens.Add(new SyntaxToken(SyntaxKind.Comment, i, e - i));
                    i = e;
                    continue;
                }
                if (MatchesAt(text, i, n, "<![CDATA["))
                {
                    int closeAt = text.IndexOf("]]>", i + 9, StringComparison.Ordinal);
                    int e = closeAt < 0 ? n : closeAt + 3;
                    tokens.Add(new SyntaxToken(SyntaxKind.String, i, e - i));
                    i = e;
                    continue;
                }
                if (MatchesAt(text, i, n, "<!") || MatchesAt(text, i, n, "<?"))
                {
                    string close = text[i + 1] == '?' ? "?>" : ">";
                    int closeAt = text.IndexOf(close, i + 2, StringComparison.Ordinal);
                    int e = closeAt < 0 ? n : closeAt + close.Length;
                    tokens.Add(new SyntaxToken(SyntaxKind.Keyword, i, e - i));
                    i = e;
                    continue;
                }
                if (i + 1 < n && text[i + 1] == '/')
                {
                    int j = i + 2;
                    if (j < n && IsTagNameStart(text[j]))
                    {
                        tokens.Add(new SyntaxToken(SyntaxKind.Operator, i, 2));
                        int nameStart = j;
                        while (j < n && IsTagNameChar(text[j])) j++;
                        tokens.Add(new SyntaxToken(SyntaxKind.Type, nameStart, j - nameStart));
                        i = j;
                        continue;
                    }
                    tokens.Add(new SyntaxToken(SyntaxKind.Operator, i, 1));
                    i++;
                    continue;
                }
                if (i + 1 < n && IsTagNameStart(text[i + 1]))
                {
                    tokens.Add(new SyntaxToken(SyntaxKind.Operator, i, 1));
                    int nameStart = i + 1;
                    int j = nameStart + 1;
                    while (j < n && IsTagNameChar(text[j])) j++;
                    string tagName = text.Substring(nameStart, j - nameStart);
                    tokens.Add(new SyntaxToken(SyntaxKind.Type, nameStart, j - nameStart));
                    bool selfClosing = false;
                    while (j < n)
                    {
                        char d = text[j];
                        if (char.IsWhiteSpace(d)) { j++; continue; }
                        if (d == '/' && j + 1 < n && text[j + 1] == '>')
                        {
                            tokens.Add(new SyntaxToken(SyntaxKind.Operator, j, 2));
                            j += 2;
                            selfClosing = true;
                            break;
                        }
                        if (d == '>')
                        {
                            tokens.Add(new SyntaxToken(SyntaxKind.Operator, j, 1));
                            j++;
                            break;
                        }
                        if (d == '=' || d == '/')
                        {
                            tokens.Add(new SyntaxToken(SyntaxKind.Operator, j, 1));
                            j++;
                            continue;
                        }
                        if (d == '"' || d == '\'')
                        {
                            int e = j + 1;
                            while (e < n && text[e] != d) e++;
                            if (e < n) e++;
                            tokens.Add(new SyntaxToken(SyntaxKind.String, j, e - j));
                            j = e;
                            continue;
                        }
                        if (d == '<') break;
                        if (IsAttrNameChar(d))
                        {
                            int e = j + 1;
                            while (e < n && IsAttrNameChar(text[e])) e++;
                            tokens.Add(new SyntaxToken(SyntaxKind.Property, j, e - j));
                            j = e;
                            continue;
                        }
                        j++;
                    }
                    i = j;
                    if (html && !selfClosing &&
                        (tagName.Equals("script", StringComparison.OrdinalIgnoreCase) || tagName.Equals("style", StringComparison.OrdinalIgnoreCase)))
                    {
                        string closeTag = "</" + tagName;
                        int closeAt = text.IndexOf(closeTag, i, StringComparison.OrdinalIgnoreCase);
                        if (closeAt < 0) closeAt = n;
                        if (closeAt > i)
                        {
                            var embedded = Tokenize(text.Substring(i, closeAt - i),
                                tagName.Equals("script", StringComparison.OrdinalIgnoreCase) ? SyntaxLanguage.JavaScript : SyntaxLanguage.Css);
                            foreach (var token in embedded)
                            {
                                tokens.Add(new SyntaxToken(token.Kind, token.Start + i, token.Length));
                            }
                        }
                        i = closeAt;
                    }
                    continue;
                }
                tokens.Add(new SyntaxToken(SyntaxKind.Operator, i, 1));
                i++;
                continue;
            }
            if (c == '&')
            {
                int j = i + 1;
                while (j < n && j - i <= 12 && (char.IsLetterOrDigit(text[j]) || text[j] == '#')) j++;
                if (j > i + 1 && j < n && text[j] == ';')
                {
                    tokens.Add(new SyntaxToken(SyntaxKind.Literal, i, j + 1 - i));
                    i = j + 1;
                    continue;
                }
            }
            i++;
        }
    }

    #endregion

    #region YAML / INI

    private static void TokenizeYamlIni(string text, List<SyntaxToken> tokens, bool yaml)
    {
        int n = text.Length, i = 0;
        while (i < n)
        {
            int lineEnd = i;
            while (lineEnd < n && text[lineEnd] != '\r' && text[lineEnd] != '\n') lineEnd++;
            ScanYamlIniLine(text, tokens, i, lineEnd, yaml);
            i = lineEnd;
            while (i < n && (text[i] == '\r' || text[i] == '\n')) i++;
        }
    }

    private static void ScanYamlIniLine(string text, List<SyntaxToken> tokens, int lineStart, int lineEnd, bool yaml)
    {
        int p = lineStart;
        while (p < lineEnd && (text[p] == ' ' || text[p] == '\t')) p++;
        if (p >= lineEnd) return;
        char c = text[p];

        if (c == ';' || c == '#')
        {
            tokens.Add(new SyntaxToken(SyntaxKind.Comment, p, lineEnd - p));
            return;
        }
        if (!yaml && c == '[')
        {
            int closeAt = text.IndexOf(']', p, lineEnd - p);
            if (closeAt >= 0)
            {
                tokens.Add(new SyntaxToken(SyntaxKind.Type, p, closeAt + 1 - p));
                return;
            }
        }

        if (yaml)
        {
            int trimmedEnd = lineEnd;
            while (trimmedEnd > p && (text[trimmedEnd - 1] == ' ' || text[trimmedEnd - 1] == '\t')) trimmedEnd--;
            int len = trimmedEnd - p;
            if (len == 3 && (string.CompareOrdinal(text, p, "---", 0, 3) == 0 || string.CompareOrdinal(text, p, "...", 0, 3) == 0))
            {
                tokens.Add(new SyntaxToken(SyntaxKind.Keyword, p, 3));
                return;
            }
            if (c == '-' && (p + 1 == lineEnd || text[p + 1] == ' ' || text[p + 1] == '\t'))
            {
                tokens.Add(new SyntaxToken(SyntaxKind.Operator, p, 1));
                p++;
                while (p < lineEnd && (text[p] == ' ' || text[p] == '\t')) p++;
                if (p >= lineEnd) return;
            }
            int colon = FindYamlKeyColon(text, p, lineEnd);
            if (colon > p)
            {
                int keyEnd = colon;
                while (keyEnd > p && (text[keyEnd - 1] == ' ' || text[keyEnd - 1] == '\t')) keyEnd--;
                tokens.Add(new SyntaxToken(SyntaxKind.Property, p, keyEnd - p));
                ScanYamlValue(text, tokens, colon + 1, lineEnd);
                return;
            }
            ScanYamlValue(text, tokens, p, lineEnd);
            return;
        }

        // INI: key = value.
        int eq = -1;
        for (int j = p; j < lineEnd; j++)
        {
            if (text[j] == '=') { eq = j; break; }
        }
        if (eq > p)
        {
            int keyEnd = eq;
            while (keyEnd > p && (text[keyEnd - 1] == ' ' || text[keyEnd - 1] == '\t')) keyEnd--;
            tokens.Add(new SyntaxToken(SyntaxKind.Property, p, keyEnd - p));
            ScanIniValue(text, tokens, eq + 1, lineEnd);
        }
    }

    private static int FindYamlKeyColon(string text, int start, int end)
    {
        int j = start;
        if (text[j] == '"' || text[j] == '\'')
        {
            char quote = text[j++];
            while (j < end && text[j] != quote) j++;
            if (j >= end) return -1;
            j++;
            while (j < end && (text[j] == ' ' || text[j] == '\t')) j++;
            return j < end && text[j] == ':' ? j : -1;
        }
        for (; j < end; j++)
        {
            char d = text[j];
            if (d == '#' && (j == start || text[j - 1] == ' ' || text[j - 1] == '\t')) return -1;
            if (d == ':' && (j + 1 == end || text[j + 1] == ' ' || text[j + 1] == '\t')) return j;
        }
        return -1;
    }

    private static void ScanYamlValue(string text, List<SyntaxToken> tokens, int start, int end)
    {
        int j = start;
        while (j < end)
        {
            char c = text[j];
            if (c == ' ' || c == '\t') { j++; continue; }
            if (c == '#' && (j == start || text[j - 1] == ' ' || text[j - 1] == '\t'))
            {
                tokens.Add(new SyntaxToken(SyntaxKind.Comment, j, end - j));
                return;
            }
            if (c == '|' || c == '>')
            {
                tokens.Add(new SyntaxToken(SyntaxKind.Operator, j, 1));
                return;
            }
            if (c == '&' || c == '*' || c == '!')
            {
                int e = j + 1;
                while (e < end && !char.IsWhiteSpace(text[e])) e++;
                tokens.Add(new SyntaxToken(SyntaxKind.Operator, j, e - j));
                j = e;
                continue;
            }
            if (c == '"' || c == '\'')
            {
                char quote = c;
                int e = j + 1;
                while (e < end)
                {
                    if (text[e] == '\\' && quote == '"' && e + 1 < end) { e += 2; continue; }
                    if (text[e] == quote)
                    {
                        if (quote == '\'' && e + 1 < end && text[e + 1] == '\'') { e += 2; continue; }
                        e++;
                        break;
                    }
                    e++;
                }
                tokens.Add(new SyntaxToken(SyntaxKind.String, j, e - j));
                j = e;
                continue;
            }
            if (char.IsDigit(c) || (c == '-' && j + 1 < end && char.IsDigit(text[j + 1])))
            {
                int e = j;
                if (text[e] == '-') e++;
                while (e < end && (char.IsDigit(text[e]) || text[e] == '.' || text[e] == '_')) e++;
                tokens.Add(new SyntaxToken(SyntaxKind.Number, j, e - j));
                j = e;
                continue;
            }
            if (IsIdentStart(c))
            {
                int e = j + 1;
                while (e < end && IsIdentPart(text[e])) e++;
                string word = text.Substring(j, e - j);
                if (word.Equals("true", StringComparison.OrdinalIgnoreCase) || word.Equals("false", StringComparison.OrdinalIgnoreCase)
                    || word.Equals("null", StringComparison.OrdinalIgnoreCase) || word.Equals("yes", StringComparison.OrdinalIgnoreCase)
                    || word.Equals("no", StringComparison.OrdinalIgnoreCase) || word.Equals("on", StringComparison.OrdinalIgnoreCase)
                    || word.Equals("off", StringComparison.OrdinalIgnoreCase))
                    tokens.Add(new SyntaxToken(SyntaxKind.Literal, j, e - j));
                j = e;
                continue;
            }
            j++;
        }
    }

    private static void ScanIniValue(string text, List<SyntaxToken> tokens, int start, int end)
    {
        int j = start;
        while (j < end)
        {
            char c = text[j];
            if (c == ' ' || c == '\t') { j++; continue; }
            if (c == '"' || c == '\'')
            {
                int e = j + 1;
                while (e < end && text[e] != c) e++;
                if (e < end) e++;
                tokens.Add(new SyntaxToken(SyntaxKind.String, j, e - j));
                j = e;
                continue;
            }
            if (char.IsDigit(c) || (c == '-' && j + 1 < end && char.IsDigit(text[j + 1])))
            {
                int e = j;
                if (text[e] == '-') e++;
                while (e < end && (char.IsDigit(text[e]) || text[e] == '.')) e++;
                tokens.Add(new SyntaxToken(SyntaxKind.Number, j, e - j));
                j = e;
                continue;
            }
            if (IsIdentStart(c))
            {
                int e = j + 1;
                while (e < end && IsIdentPart(text[e])) e++;
                string word = text.Substring(j, e - j);
                if (word.Equals("true", StringComparison.OrdinalIgnoreCase) || word.Equals("false", StringComparison.OrdinalIgnoreCase)
                    || word.Equals("yes", StringComparison.OrdinalIgnoreCase) || word.Equals("no", StringComparison.OrdinalIgnoreCase)
                    || word.Equals("on", StringComparison.OrdinalIgnoreCase) || word.Equals("off", StringComparison.OrdinalIgnoreCase))
                    tokens.Add(new SyntaxToken(SyntaxKind.Literal, j, e - j));
                j = e;
                continue;
            }
            j++;
        }
    }

    #endregion

    #region Markdown

    private static void TokenizeMarkdown(string text, List<SyntaxToken> tokens)
    {
        int n = text.Length, i = 0;
        bool inFence = false;
        char fenceChar = '\0';
        int fenceLength = 0;
        while (i < n)
        {
            int lineEnd = i;
            while (lineEnd < n && text[lineEnd] != '\r' && text[lineEnd] != '\n') lineEnd++;
            int p = i;
            while (p < lineEnd && (text[p] == ' ' || text[p] == '\t')) p++;
            int trimEnd = lineEnd;
            while (trimEnd > p && (text[trimEnd - 1] == ' ' || text[trimEnd - 1] == '\t')) trimEnd--;

            if (inFence)
            {
                if (IsMarkdownFence(text, p, trimEnd, out char closeChar, out int closeLength) && closeChar == fenceChar && closeLength >= fenceLength)
                {
                    tokens.Add(new SyntaxToken(SyntaxKind.Comment, p, trimEnd - p));
                    inFence = false;
                }
                else if (trimEnd > p)
                {
                    tokens.Add(new SyntaxToken(SyntaxKind.String, p, trimEnd - p));
                }
            }
            else if (IsMarkdownFence(text, p, trimEnd, out char fence, out int length))
            {
                tokens.Add(new SyntaxToken(SyntaxKind.Comment, p, trimEnd - p));
                inFence = true;
                fenceChar = fence;
                fenceLength = length;
            }
            else if (p < trimEnd && text[p] == '#')
            {
                int h = p;
                while (h < trimEnd && text[h] == '#') h++;
                int count = h - p;
                if (count >= 1 && count <= 6 && (h == trimEnd || text[h] == ' ' || text[h] == '\t'))
                    tokens.Add(new SyntaxToken(SyntaxKind.Keyword, p, trimEnd - p));
                else
                    ScanMarkdownInline(text, tokens, p, trimEnd);
            }
            else if (p < trimEnd && text[p] == '>')
            {
                tokens.Add(new SyntaxToken(SyntaxKind.Comment, p, trimEnd - p));
            }
            else if (p < trimEnd && IsHorizontalRule(text, p, trimEnd))
            {
                tokens.Add(new SyntaxToken(SyntaxKind.Operator, p, trimEnd - p));
            }
            else if (p + 1 < trimEnd && (text[p] == '-' || text[p] == '*' || text[p] == '+') && (text[p + 1] == ' ' || text[p + 1] == '\t'))
            {
                tokens.Add(new SyntaxToken(SyntaxKind.Operator, p, 1));
                ScanMarkdownInline(text, tokens, p + 1, trimEnd);
            }
            else if (p < trimEnd && char.IsDigit(text[p]))
            {
                int d = p;
                while (d < trimEnd && char.IsDigit(text[d])) d++;
                if (d + 1 < trimEnd && (text[d] == '.' || text[d] == ')') && (text[d + 1] == ' ' || text[d + 1] == '\t'))
                {
                    tokens.Add(new SyntaxToken(SyntaxKind.Operator, p, d + 1 - p));
                    ScanMarkdownInline(text, tokens, d + 1, trimEnd);
                }
                else
                {
                    ScanMarkdownInline(text, tokens, p, trimEnd);
                }
            }
            else if (p < trimEnd)
            {
                ScanMarkdownInline(text, tokens, p, trimEnd);
            }

            i = lineEnd;
            while (i < n && (text[i] == '\r' || text[i] == '\n')) i++;
        }
    }

    private static bool IsMarkdownFence(string text, int start, int end, out char fenceChar, out int length)
    {
        fenceChar = '\0';
        length = 0;
        if (end - start < 3) return false;
        char c = text[start];
        if (c != '`' && c != '~') return false;
        int i = start;
        while (i < end && text[i] == c) i++;
        length = i - start;
        if (length < 3) return false;
        fenceChar = c;
        // A backtick opening fence may carry an info string after a space; a tilde fence
        // line holds only tildes.
        if (i < end && c == '~') return false;
        return true;
    }

    private static bool IsHorizontalRule(string text, int start, int end)
    {
        char marker = '\0';
        int count = 0;
        for (int i = start; i < end; i++)
        {
            char c = text[i];
            if (c == ' ' || c == '\t') continue;
            if (c != '-' && c != '*' && c != '_') return false;
            if (marker == '\0') marker = c;
            else if (c != marker) return false;
            count++;
        }
        return count >= 3;
    }

    private static void ScanMarkdownInline(string text, List<SyntaxToken> tokens, int start, int end)
    {
        int j = start;
        while (j < end)
        {
            char c = text[j];
            if (c == '`')
            {
                int k = text.IndexOf('`', j + 1, end - (j + 1));
                if (k > j)
                {
                    tokens.Add(new SyntaxToken(SyntaxKind.String, j, k + 1 - j));
                    j = k + 1;
                    continue;
                }
                j++;
                continue;
            }
            if (c == '*' || c == '_')
            {
                bool doubled = j + 1 < end && text[j + 1] == c;
                int markerLength = doubled ? 2 : 1;
                if (j + markerLength < end && text[j + markerLength] != ' ' && text[j + markerLength] != c)
                {
                    string marker = doubled ? new string(c, 2) : c.ToString();
                    int closeAt = text.IndexOf(marker, j + markerLength, end - (j + markerLength), StringComparison.Ordinal);
                    if (closeAt > j + markerLength)
                    {
                        tokens.Add(new SyntaxToken(doubled ? SyntaxKind.Keyword : SyntaxKind.Type, j, closeAt + markerLength - j));
                        j = closeAt + markerLength;
                        continue;
                    }
                }
                j++;
                continue;
            }
            if (c == '[' || (c == '!' && j + 1 < end && text[j + 1] == '['))
            {
                int open = c == '!' ? j + 1 : j;
                int closeBracket = open + 1 < end ? text.IndexOf(']', open + 1, end - (open + 1)) : -1;
                if (closeBracket > open + 1 && closeBracket + 1 < end && text[closeBracket + 1] == '(')
                {
                    int closeParen = closeBracket + 2 < end ? text.IndexOf(')', closeBracket + 2, end - (closeBracket + 2)) : -1;
                    if (closeParen > closeBracket + 1)
                    {
                        tokens.Add(new SyntaxToken(SyntaxKind.Keyword, open + 1, closeBracket - open - 1));
                        tokens.Add(new SyntaxToken(SyntaxKind.String, closeBracket + 2, closeParen - closeBracket - 2));
                        j = closeParen + 1;
                        continue;
                    }
                }
                j++;
                continue;
            }
            j++;
        }
    }

    #endregion

    #region Character helpers

    private static bool IsIdentStart(char c) => char.IsLetter(c) || c == '_';

    private static bool IsIdentPart(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static bool IsTagNameStart(char c) => char.IsLetter(c) || c == '_';

    private static bool IsTagNameChar(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ':' || c == '.';

    private static bool IsAttrNameChar(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ':' || c == '@' || c == '.';

    private static bool IsOperatorChar(char c) => "+-*/%=!<>&|^~?:.".IndexOf(c) >= 0;

    private static bool MatchesAt(string text, int index, int end, string value)
    {
        if (index + value.Length > end) return false;
        return string.CompareOrdinal(text, index, value, 0, value.Length) == 0;
    }

    private static bool IsLineStart(string text, int scanStart, int index)
    {
        for (int k = index - 1; k >= scanStart; k--)
        {
            if (text[k] == '\r' || text[k] == '\n') return true;
            if (text[k] != ' ' && text[k] != '\t') return false;
        }
        return true;
    }

    private static bool NextNonSpaceIsOpenParen(string text, int index, int end)
    {
        int k = index;
        while (k < end && (text[k] == ' ' || text[k] == '\t')) k++;
        return k < end && text[k] == '(';
    }

    #endregion
}
