using BoardGameJournal.Services;

namespace BoardGameJournal.Tests;

public class NicknameNormalizerTests
{
    [Theory]
    [InlineData("  Анна   Иванова  ", "анна иванова")]
    [InlineData("ANNA", "anna")]
    [InlineData("  mixed\tCase  ", "mixed case")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    public void Normalize_TrimsCollapsesAndLowercases(string? input, string expected)
    {
        Assert.Equal(expected, NicknameNormalizer.Normalize(input));
    }

    [Fact]
    public void Clean_KeepsCaseButRemovesExtraSpaces()
    {
        Assert.Equal("Анна Иванова", NicknameNormalizer.Clean("  Анна   Иванова "));
    }
}
