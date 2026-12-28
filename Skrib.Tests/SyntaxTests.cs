namespace Skrib.Tests;

public class SyntaxLanguageTests
{
    [Theory]
    [InlineData("a.json", SyntaxLanguage.Json)]
    [InlineData("a.xml", SyntaxLanguage.Xml)]
    [InlineData("a.html", SyntaxLanguage.Html)]
    [InlineData("a.htm", SyntaxLanguage.Html)]
    [InlineData("a.css", SyntaxLanguage.Css)]
    [InlineData("a.js", SyntaxLanguage.JavaScript)]
    [InlineData("a.ts", SyntaxLanguage.TypeScript)]
    [InlineData("a.cs", SyntaxLanguage.CSharp)]
    [InlineData("a.cpp", SyntaxLanguage.Cpp)]
    [InlineData("a.h", SyntaxLanguage.Cpp)]
    [InlineData("a.py", SyntaxLanguage.Python)]
    [InlineData("a.sql", SyntaxLanguage.Sql)]
    [InlineData("a.yml", SyntaxLanguage.Yaml)]
    [InlineData("a.md", SyntaxLanguage.Markdown)]
    [InlineData("a.ini", SyntaxLanguage.Ini)]
    [InlineData("A.JSON", SyntaxLanguage.Json)]
    [InlineData("a.txt", SyntaxLanguage.None)]
    [InlineData("noext", SyntaxLanguage.None)]
    [InlineData(null, SyntaxLanguage.None)]
    public void Detect_UsesTheFileExtension(string? path, SyntaxLanguage expected)
    {
        Assert.Equal(expected, SyntaxLanguages.Detect(path));
    }

    [Fact]
    public void Keys_RoundTrip_ForEveryLanguage()
    {
        foreach (var language in SyntaxLanguages.All)
        {
            string key = SyntaxLanguages.Key(language);
            Assert.Equal(language, SyntaxLanguages.FromKey(key));
            Assert.NotEqual(SyntaxLanguages.NoneKey, key);
        }
        Assert.Equal(SyntaxLanguage.None, SyntaxLanguages.FromKey(SyntaxLanguages.NoneKey));
        Assert.Equal(SyntaxLanguage.None, SyntaxLanguages.FromKey("bogus"));
    }

    [Fact]
    public void LanguageNames_ExistInUiStrings()
    {
        var known = UiStrings.All.Select(e => e.Id).ToHashSet();
        Assert.Contains(SyntaxLanguages.NameId(SyntaxLanguage.None), known);
        foreach (var language in SyntaxLanguages.All)
        {
            Assert.Contains(SyntaxLanguages.NameId(language), known);
        }
    }

    [Fact]
    public void ParseIgnored_NormalizesExtensions()
    {
        Assert.Equal(new[] { ".txt", ".log" }, SyntaxLanguages.ParseIgnored(" TXT , .log; .TXT "));
        Assert.Empty(SyntaxLanguages.ParseIgnored(null));
        Assert.Empty(SyntaxLanguages.ParseIgnored("  , ; "));
    }

    [Fact]
    public void IsIgnored_MatchesFileExtension()
    {
        Assert.True(SyntaxLanguages.IsIgnored(@"C:\notes\a.TXT", ".txt, .log"));
        Assert.True(SyntaxLanguages.IsIgnored("data.log", "log"));
        Assert.False(SyntaxLanguages.IsIgnored("main.cs", ".txt, .log"));
        Assert.False(SyntaxLanguages.IsIgnored("main.cs", null));
        Assert.False(SyntaxLanguages.IsIgnored(null, ".txt"));
    }
}

public class SyntaxThemeTests
{
    [Fact]
    public void NormalizeKey_FallsBackToDefault()
    {
        Assert.Equal(SyntaxThemes.SoftKey, SyntaxThemes.NormalizeKey("unknown"));
        Assert.Equal(SyntaxThemes.SoftKey, SyntaxThemes.NormalizeKey(null));
        Assert.Equal(SyntaxThemes.VividKey, SyntaxThemes.NormalizeKey("vivid"));
    }

    [Fact]
    public void ThemeNames_ExistInUiStrings()
    {
        var known = UiStrings.All.Select(e => e.Id).ToHashSet();
        foreach (string key in SyntaxThemes.Keys)
        {
            Assert.Contains(SyntaxThemes.NameId(key), known);
        }
    }

    [Fact]
    public void ColoredThemes_MeetContrastOnTheirBackground()
    {
        var problems = new List<string>();
        foreach (string key in new[] { SyntaxThemes.SoftKey, SyntaxThemes.VividKey })
        {
            foreach (bool dark in new[] { false, true })
            {
                var palette = SyntaxThemes.Get(key, dark);
                var background = SyntaxThemes.EditorBackground(dark);
                foreach (SyntaxKind kind in Enum.GetValues<SyntaxKind>())
                {
                    double ratio = SyntaxThemes.ContrastRatio(palette.For(kind), background);
                    if (ratio < SyntaxThemes.MinContrast)
                    {
                        problems.Add($"{key}/{(dark ? "dark" : "light")}/{kind}: {ratio:F2}");
                    }
                }
            }
        }
        Assert.True(problems.Count == 0, "Contraste insuffisant : " + string.Join(", ", problems));
    }

    [Fact]
    public void MonochromeTheme_UsesOneColorAndStyle()
    {
        foreach (bool dark in new[] { false, true })
        {
            var mono = SyntaxThemes.Get(SyntaxThemes.MonoKey, dark);
            Assert.True(mono.KeywordsBold);
            foreach (SyntaxKind kind in Enum.GetValues<SyntaxKind>())
            {
                Assert.Equal(mono.Text, mono.For(kind));
            }
            Assert.True(SyntaxThemes.ContrastRatio(mono.Text, SyntaxThemes.EditorBackground(dark)) >= 12);
        }
    }

    [Fact]
    public void ContrastRatio_MatchesKnownValues()
    {
        Assert.Equal(21, SyntaxThemes.ContrastRatio(new SyntaxRgb(0, 0, 0), new SyntaxRgb(255, 255, 255)), 3);
        Assert.Equal(1, SyntaxThemes.ContrastRatio(new SyntaxRgb(32, 32, 32), new SyntaxRgb(32, 32, 32)), 3);
    }
}

public class SyntaxTokenizerTests
{
    private static SyntaxKind? KindAt(string text, SyntaxLanguage language, int index)
    {
        foreach (var token in SyntaxTokenizer.Tokenize(text, language))
        {
            if (index >= token.Start && index < token.Start + token.Length) return token.Kind;
        }
        return null;
    }

    private static SyntaxKind KindOf(string word, string snippet, SyntaxLanguage language)
    {
        int index = snippet.IndexOf(word, StringComparison.Ordinal);
        Assert.True(index >= 0, $"'{word}' absent de l'exemple");
        return KindAt(snippet, language, index) ?? throw new Xunit.Sdk.XunitException($"'{word}' n'est pas coloré");
    }

    private static void AssertValidTokens(string text, SyntaxLanguage language)
    {
        var tokens = SyntaxTokenizer.Tokenize(text, language);
        int previousEnd = 0;
        foreach (var token in tokens)
        {
            Assert.True(token.Start >= previousEnd, $"Jeton qui chevauche ou hors ordre à {token.Start} ({token.Kind})");
            Assert.True(token.Length > 0, $"Jeton vide à {token.Start} ({token.Kind})");
            Assert.True(token.Start + token.Length <= text.Length, $"Jeton hors du texte à {token.Start} ({token.Kind})");
            previousEnd = token.Start + token.Length;
        }
    }

    [Fact]
    public void EmptyOrNone_ReturnsNoToken()
    {
        Assert.Empty(SyntaxTokenizer.Tokenize("", SyntaxLanguage.CSharp));
        Assert.Empty(SyntaxTokenizer.Tokenize("class A {}", SyntaxLanguage.None));
    }

    [Fact]
    public void CSharp_ColorsKeywordsStringsCommentsNumbersAndTypes()
    {
        const string text = "public class Foo {\n    string s = \"hi\"; // note\n    return 42;\n}";
        Assert.Equal(SyntaxKind.Keyword, KindOf("public", text, SyntaxLanguage.CSharp));
        Assert.Equal(SyntaxKind.Keyword, KindOf("class", text, SyntaxLanguage.CSharp));
        Assert.Equal(SyntaxKind.Type, KindOf("Foo", text, SyntaxLanguage.CSharp));
        Assert.Equal(SyntaxKind.Type, KindOf("string", text, SyntaxLanguage.CSharp));
        Assert.Equal(SyntaxKind.String, KindOf("\"hi\"", text, SyntaxLanguage.CSharp));
        Assert.Equal(SyntaxKind.Comment, KindOf("// note", text, SyntaxLanguage.CSharp));
        Assert.Equal(SyntaxKind.Number, KindOf("42", text, SyntaxLanguage.CSharp));
        Assert.Equal(SyntaxKind.Keyword, KindOf("return", text, SyntaxLanguage.CSharp));
        Assert.Equal(SyntaxKind.Operator, KindOf("=", text, SyntaxLanguage.CSharp));
        AssertValidTokens(text, SyntaxLanguage.CSharp);
    }

    [Fact]
    public void CSharp_HandlesVerbatimAndInterpolatedStringsAndPreprocessor()
    {
        const string text = "#region Test\nvar p = @\"C:\\a\"\"b\";\nvar q = $\"x{y}\";\n#endregion";
        Assert.Equal(SyntaxKind.Keyword, KindOf("#region", text, SyntaxLanguage.CSharp));
        Assert.Equal(SyntaxKind.String, KindOf("@\"C:\\a\"\"b\"", text, SyntaxLanguage.CSharp));
        Assert.Equal(SyntaxKind.String, KindOf("\"x{y}\"", text, SyntaxLanguage.CSharp));
        AssertValidTokens(text, SyntaxLanguage.CSharp);
    }

    [Fact]
    public void Cpp_ColorsPreprocessorKeywordsAndBlockComments()
    {
        const string text = "#include <vector>\nint main() {\n  /* multi\n  line */\n  return 0;\n}";
        Assert.Equal(SyntaxKind.Keyword, KindOf("#include", text, SyntaxLanguage.Cpp));
        Assert.Equal(SyntaxKind.Type, KindOf("int", text, SyntaxLanguage.Cpp));
        Assert.Equal(SyntaxKind.Function, KindOf("main", text, SyntaxLanguage.Cpp));
        Assert.Equal(SyntaxKind.Comment, KindOf("/* multi", text, SyntaxLanguage.Cpp));
        Assert.Equal(SyntaxKind.Number, KindOf("0", text, SyntaxLanguage.Cpp));
        AssertValidTokens(text, SyntaxLanguage.Cpp);
    }

    [Fact]
    public void JavaScript_ColorsTemplateStringsAndLiterals()
    {
        const string text = "const greet = (name) => {\n  // say hi\n  console.log(`hello ${name}`);\n  return null;\n};";
        Assert.Equal(SyntaxKind.Keyword, KindOf("const", text, SyntaxLanguage.JavaScript));
        Assert.Equal(SyntaxKind.Comment, KindOf("// say hi", text, SyntaxLanguage.JavaScript));
        Assert.Equal(SyntaxKind.String, KindOf("`hello ${name}`", text, SyntaxLanguage.JavaScript));
        Assert.Equal(SyntaxKind.Function, KindOf("log", text, SyntaxLanguage.JavaScript));
        Assert.Equal(SyntaxKind.Keyword, KindOf("return", text, SyntaxLanguage.JavaScript));
        Assert.Equal(SyntaxKind.Literal, KindOf("null", text, SyntaxLanguage.JavaScript));
        AssertValidTokens(text, SyntaxLanguage.JavaScript);
    }

    [Fact]
    public void TypeScript_ColorsTypeKeywords()
    {
        const string text = "interface User { readonly id: number; }\nconst u: User = { id: 1 };";
        Assert.Equal(SyntaxKind.Keyword, KindOf("interface", text, SyntaxLanguage.TypeScript));
        Assert.Equal(SyntaxKind.Type, KindOf("User", text, SyntaxLanguage.TypeScript));
        Assert.Equal(SyntaxKind.Keyword, KindOf("readonly", text, SyntaxLanguage.TypeScript));
        Assert.Equal(SyntaxKind.Type, KindOf("number", text, SyntaxLanguage.TypeScript));
        AssertValidTokens(text, SyntaxLanguage.TypeScript);
    }

    [Fact]
    public void Python_ColorsTripleQuotedStringsCommentsAndKeywords()
    {
        const string text = "\"\"\"doc\nstring\"\"\"\ndef run(n):\n    # comment\n    return n + 1  # tail\n";
        Assert.Equal(SyntaxKind.String, KindOf("\"\"\"doc", text, SyntaxLanguage.Python));
        Assert.Equal(SyntaxKind.Keyword, KindOf("def", text, SyntaxLanguage.Python));
        Assert.Equal(SyntaxKind.Function, KindOf("run", text, SyntaxLanguage.Python));
        Assert.Equal(SyntaxKind.Comment, KindOf("# comment", text, SyntaxLanguage.Python));
        Assert.Equal(SyntaxKind.Keyword, KindOf("return", text, SyntaxLanguage.Python));
        Assert.Equal(SyntaxKind.Number, KindOf("1", text, SyntaxLanguage.Python));
        AssertValidTokens(text, SyntaxLanguage.Python);
    }

    [Fact]
    public void Sql_IsCaseInsensitiveAndHandlesQuotes()
    {
        const string text = "-- query\nselect id, 'it''s' from Users where active = TRUE and n > 10;";
        Assert.Equal(SyntaxKind.Comment, KindOf("-- query", text, SyntaxLanguage.Sql));
        Assert.Equal(SyntaxKind.Keyword, KindOf("select", text, SyntaxLanguage.Sql));
        Assert.Equal(SyntaxKind.String, KindOf("'it''s'", text, SyntaxLanguage.Sql));
        Assert.Equal(SyntaxKind.Keyword, KindOf("from", text, SyntaxLanguage.Sql));
        Assert.Equal(SyntaxKind.Type, KindOf("Users", text, SyntaxLanguage.Sql));
        Assert.Equal(SyntaxKind.Literal, KindOf("TRUE", text, SyntaxLanguage.Sql));
        Assert.Equal(SyntaxKind.Number, KindOf("10", text, SyntaxLanguage.Sql));
        AssertValidTokens(text, SyntaxLanguage.Sql);
    }

    [Fact]
    public void Json_ColorsKeysValuesLiteralsAndNumbers()
    {
        const string text = "{\n  \"name\": \"Skrib\",\n  \"version\": 2.5,\n  \"ok\": true,\n  \"items\": null\n}";
        Assert.Equal(SyntaxKind.Property, KindOf("\"name\"", text, SyntaxLanguage.Json));
        Assert.Equal(SyntaxKind.String, KindOf("\"Skrib\"", text, SyntaxLanguage.Json));
        Assert.Equal(SyntaxKind.Number, KindOf("2.5", text, SyntaxLanguage.Json));
        Assert.Equal(SyntaxKind.Literal, KindOf("true", text, SyntaxLanguage.Json));
        Assert.Equal(SyntaxKind.Literal, KindOf("null", text, SyntaxLanguage.Json));
        AssertValidTokens(text, SyntaxLanguage.Json);
    }

    [Fact]
    public void Xml_ColorsTagsAttributesCommentsAndEntities()
    {
        const string text = "<?xml version=\"1.0\"?>\n<!-- note -->\n<root id=\"1\">&amp; text</root>";
        Assert.Equal(SyntaxKind.Keyword, KindOf("<?xml", text, SyntaxLanguage.Xml));
        Assert.Equal(SyntaxKind.Comment, KindOf("<!-- note -->", text, SyntaxLanguage.Xml));
        Assert.Equal(SyntaxKind.Type, KindOf("root", text, SyntaxLanguage.Xml));
        Assert.Equal(SyntaxKind.Property, KindOf("id=", text, SyntaxLanguage.Xml));
        Assert.Equal(SyntaxKind.String, KindOf("\"1\"", text, SyntaxLanguage.Xml));
        Assert.Equal(SyntaxKind.Literal, KindOf("&amp;", text, SyntaxLanguage.Xml));
        AssertValidTokens(text, SyntaxLanguage.Xml);
    }

    [Fact]
    public void Html_EmbedsScriptAndStyleLanguages()
    {
        const string text = "<html><head><style>body { color: #fff; }</style></head>\n<body><script>const x = 1; // hi\n</script><p class=\"a\">Hi</p></body></html>";
        Assert.Equal(SyntaxKind.Type, KindOf("html", text, SyntaxLanguage.Html));
        Assert.Equal(SyntaxKind.Type, KindOf("body", text, SyntaxLanguage.Html));
        // The CSS block is colored by the CSS tokenizer.
        Assert.Equal(SyntaxKind.Property, KindOf("color", text, SyntaxLanguage.Html));
        // The script block is colored by the JavaScript tokenizer.
        Assert.Equal(SyntaxKind.Keyword, KindOf("const", text, SyntaxLanguage.Html));
        Assert.Equal(SyntaxKind.Comment, KindOf("// hi", text, SyntaxLanguage.Html));
        Assert.Equal(SyntaxKind.Property, KindOf("class", text, SyntaxLanguage.Html));
        AssertValidTokens(text, SyntaxLanguage.Html);
    }

    [Fact]
    public void Css_ColorsSelectorsPropertiesValuesAndColors()
    {
        const string text = "/* theme */\n.card > a:hover {\n  color: #ff0000;\n  margin: 10px auto;\n  display: flex;\n}";
        Assert.Equal(SyntaxKind.Comment, KindOf("/* theme */", text, SyntaxLanguage.Css));
        Assert.Equal(SyntaxKind.Type, KindOf("card", text, SyntaxLanguage.Css));
        Assert.Equal(SyntaxKind.Property, KindOf("color", text, SyntaxLanguage.Css));
        Assert.Equal(SyntaxKind.Number, KindOf("#ff0000", text, SyntaxLanguage.Css));
        Assert.Equal(SyntaxKind.Property, KindOf("margin", text, SyntaxLanguage.Css));
        Assert.Equal(SyntaxKind.Number, KindOf("10", text, SyntaxLanguage.Css));
        Assert.Equal(SyntaxKind.Keyword, KindOf("auto", text, SyntaxLanguage.Css));
        Assert.Equal(SyntaxKind.Keyword, KindOf("flex", text, SyntaxLanguage.Css));
        AssertValidTokens(text, SyntaxLanguage.Css);
    }

    [Fact]
    public void Yaml_ColorsKeysLiteralsListMarkersAndComments()
    {
        const string text = "name: app\nversion: 1.2\nenabled: true\nitems:\n  - first  # note\n  - \"second\"\n";
        Assert.Equal(SyntaxKind.Property, KindOf("name:", text, SyntaxLanguage.Yaml));
        Assert.Equal(SyntaxKind.Number, KindOf("1.2", text, SyntaxLanguage.Yaml));
        Assert.Equal(SyntaxKind.Literal, KindOf("true", text, SyntaxLanguage.Yaml));
        Assert.Equal(SyntaxKind.Operator, KindOf("- first", text, SyntaxLanguage.Yaml));
        Assert.Equal(SyntaxKind.Comment, KindOf("# note", text, SyntaxLanguage.Yaml));
        Assert.Equal(SyntaxKind.String, KindOf("\"second\"", text, SyntaxLanguage.Yaml));
        AssertValidTokens(text, SyntaxLanguage.Yaml);
    }

    [Fact]
    public void Ini_ColorsSectionsKeysCommentsAndValues()
    {
        const string text = "; comment\n[settings]\ntheme = \"dark\"\nport = 8080\nwrap = true\n";
        Assert.Equal(SyntaxKind.Comment, KindOf("; comment", text, SyntaxLanguage.Ini));
        Assert.Equal(SyntaxKind.Type, KindOf("[settings]", text, SyntaxLanguage.Ini));
        Assert.Equal(SyntaxKind.Property, KindOf("theme", text, SyntaxLanguage.Ini));
        Assert.Equal(SyntaxKind.String, KindOf("\"dark\"", text, SyntaxLanguage.Ini));
        Assert.Equal(SyntaxKind.Number, KindOf("8080", text, SyntaxLanguage.Ini));
        Assert.Equal(SyntaxKind.Literal, KindOf("true", text, SyntaxLanguage.Ini));
        AssertValidTokens(text, SyntaxLanguage.Ini);
    }

    [Fact]
    public void Markdown_ColorsHeadingsCodeCommentsAndLinks()
    {
        const string text = "# Title\n\n> quote\n\n- item with `code` and **bold**\n\n```js\nconst a = 1;\n```\n\n[link](https://example.com)\n";
        Assert.Equal(SyntaxKind.Keyword, KindOf("# Title", text, SyntaxLanguage.Markdown));
        Assert.Equal(SyntaxKind.Comment, KindOf("> quote", text, SyntaxLanguage.Markdown));
        Assert.Equal(SyntaxKind.Operator, KindOf("- item", text, SyntaxLanguage.Markdown));
        Assert.Equal(SyntaxKind.String, KindOf("`code`", text, SyntaxLanguage.Markdown));
        Assert.Equal(SyntaxKind.Keyword, KindOf("**bold**", text, SyntaxLanguage.Markdown));
        Assert.Equal(SyntaxKind.String, KindOf("const a = 1;", text, SyntaxLanguage.Markdown));
        Assert.Equal(SyntaxKind.String, KindOf("https://example.com", text, SyntaxLanguage.Markdown));
        AssertValidTokens(text, SyntaxLanguage.Markdown);
    }

    [Fact]
    public void EveryLanguage_ProducesOrderedTokensOnUnusualInput()
    {
        const string text = "\"unterminated\n/* open comment\n<script> const x = `tpl\n<a b='c\n&bad\n#\r\n\t\x01 end";
        foreach (var language in SyntaxLanguages.All)
        {
            AssertValidTokens(text, language);
            AssertValidTokens("", language);
            AssertValidTokens("\r\n\r\n", language);
        }
    }

    [Fact]
    public void LargeDocument_TokenizesQuickly()
    {
        string line = "public async Task<int> RunAsync(string name) { // step\n    var list = new List<string> { \"a\", \"b\" };\n    return list.Count + 42;\n}\n";
        var text = string.Concat(Enumerable.Repeat(line, 1000)); // ~105k chars
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var tokens = SyntaxTokenizer.Tokenize(text, SyntaxLanguage.CSharp);
        clock.Stop();
        Assert.NotEmpty(tokens);
        Assert.True(clock.ElapsedMilliseconds < 500, $"Tokenisation trop lente : {clock.ElapsedMilliseconds} ms");
        AssertValidTokens(text, SyntaxLanguage.CSharp);
    }
}
