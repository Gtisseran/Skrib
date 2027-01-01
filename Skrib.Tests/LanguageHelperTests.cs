using Skrib;

namespace Skrib.Tests;

/// <summary>
/// Covers the language resolution rules shared by the UI and the settings screen.
/// </summary>
public class LanguageHelperTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    [InlineData("es")]
    [InlineData("de")]
    [InlineData("pt")]
    [InlineData("ja")]
    [InlineData("ko")]
    [InlineData("zh-CN")]
    public void NormalizeMode_KeepsSupportedTag(string tag)
    {
        Assert.Equal(tag, LanguageHelper.NormalizeMode(tag));
    }

    [Fact]
    public void NormalizeMode_KeepsSystemTag()
    {
        Assert.Equal(LanguageHelper.SystemTag, LanguageHelper.NormalizeMode(LanguageHelper.SystemTag));
    }

    [Theory]
    [InlineData("zh")]
    [InlineData("it")]
    [InlineData("pt-BR")]
    [InlineData("System ")]
    public void NormalizeMode_FallsBackToFrenchForUnknownTag(string tag)
    {
        Assert.Equal(LanguageHelper.French, LanguageHelper.NormalizeMode(tag));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void NormalizeMode_FallsBackToSystemForEmptyTag(string? tag)
    {
        Assert.Equal(LanguageHelper.SystemTag, LanguageHelper.NormalizeMode(tag!));
    }

    [Theory]
    [InlineData("en", true)]
    [InlineData("fr", true)]
    [InlineData("es", true)]
    [InlineData("de", true)]
    [InlineData("pt", true)]
    [InlineData("ja", true)]
    [InlineData("ko", true)]
    [InlineData("zh-CN", true)]
    [InlineData("de-DE", false)]
    [InlineData("pt-BR", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSupported_OnlyAcceptsKnownTags(string? tag, bool expected)
    {
        Assert.Equal(expected, LanguageHelper.IsSupported(tag!));
    }

    [Theory]
    [InlineData("es")]
    [InlineData("es-ES")]
    [InlineData("es-MX")]
    [InlineData("es-419")]
    public void ResolveSystemLanguage_DetectsSpanish(string cultureName)
    {
        Assert.Equal(LanguageHelper.Spanish, LanguageHelper.ResolveSystemLanguage(cultureName));
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("fr-FR")]
    [InlineData("fr-CA")]
    public void ResolveSystemLanguage_DetectsFrench(string cultureName)
    {
        Assert.Equal(LanguageHelper.French, LanguageHelper.ResolveSystemLanguage(cultureName));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("en-US")]
    [InlineData("en-GB")]
    public void ResolveSystemLanguage_DetectsEnglish(string cultureName)
    {
        Assert.Equal(LanguageHelper.English, LanguageHelper.ResolveSystemLanguage(cultureName));
    }

    [Theory]
    [InlineData("de")]
    [InlineData("de-DE")]
    [InlineData("de-AT")]
    public void ResolveSystemLanguage_DetectsGerman(string cultureName)
    {
        Assert.Equal(LanguageHelper.German, LanguageHelper.ResolveSystemLanguage(cultureName));
    }

    [Theory]
    [InlineData("pt")]
    [InlineData("pt-BR")]
    [InlineData("pt-PT")]
    public void ResolveSystemLanguage_DetectsPortuguese(string cultureName)
    {
        Assert.Equal(LanguageHelper.Portuguese, LanguageHelper.ResolveSystemLanguage(cultureName));
    }

    [Theory]
    [InlineData("zh-CN")]
    [InlineData("zh-SG")]
    [InlineData("zh")]
    [InlineData("zh-Hans")]
    [InlineData("ja-JP")]
    [InlineData("zh-TW")]
    [InlineData("zh-HK")]
    [InlineData("it-IT")]
    public void ResolveSystemLanguage_MapsCjkCulturesAndFallsBackForOthers(string cultureName)
    {
        string expected = cultureName switch
        {
            "zh-CN" or "zh-SG" or "zh" or "zh-Hans" => LanguageHelper.SimplifiedChinese,
            "ja-JP" => LanguageHelper.Japanese,
            _ => LanguageHelper.English,
        };
        Assert.Equal(expected, LanguageHelper.ResolveSystemLanguage(cultureName));
    }

    [Theory]
    [InlineData("ja")]
    [InlineData("ja-JP")]
    public void ResolveSystemLanguage_DetectsJapanese(string cultureName)
    {
        Assert.Equal(LanguageHelper.Japanese, LanguageHelper.ResolveSystemLanguage(cultureName));
    }

    [Theory]
    [InlineData("ko")]
    [InlineData("ko-KR")]
    public void ResolveSystemLanguage_DetectsKorean(string cultureName)
    {
        Assert.Equal(LanguageHelper.Korean, LanguageHelper.ResolveSystemLanguage(cultureName));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void ResolveSystemLanguage_FallsBackToEnglishForEmptyCulture(string? cultureName)
    {
        Assert.Equal(LanguageHelper.English, LanguageHelper.ResolveSystemLanguage(cultureName!));
    }

    [Fact]
    public void Supported_ExposesExactlyTheShippedLanguages()
    {
        Assert.Equal(
            new[]
            {
                LanguageHelper.English, LanguageHelper.French, LanguageHelper.Spanish,
                LanguageHelper.German, LanguageHelper.Portuguese, LanguageHelper.Japanese,
                LanguageHelper.Korean, LanguageHelper.SimplifiedChinese
            },
            LanguageHelper.Supported);
    }

    [Fact]
    public void Supported_AreAllResolvableByTheSystemLookup()
    {
        foreach (var tag in LanguageHelper.Supported)
        {
            Assert.Equal(tag, LanguageHelper.ResolveSystemLanguage(tag));
        }
    }

    [Fact]
    public void SupportedLanguages_AreResolvedFromSystemCultureNames()
    {
        Assert.Equal(LanguageHelper.Japanese, LanguageHelper.ResolveSystemLanguage("ja-JP"));
        Assert.Equal(LanguageHelper.Korean, LanguageHelper.ResolveSystemLanguage("ko-KR"));
        Assert.Equal(LanguageHelper.SimplifiedChinese, LanguageHelper.ResolveSystemLanguage("zh-CN"));
    }
}
