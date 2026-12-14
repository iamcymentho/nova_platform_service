using Platform.Shared.Money;

namespace Platform.UnitTests.Money;

public class KoboTests
{
    [Theory]
    [InlineData("2500.00", 250000)]
    [InlineData("0.01", 1)]
    [InlineData("0.00", 0)]
    [InlineData("1000000.50", 100000050)]
    [InlineData("500", 50000)]
    public void ParseNaira_accepts_valid_amounts(string input, long expectedKobo)
    {
        var kobo = Kobo.ParseNaira(input);
        Assert.Equal(expectedKobo, kobo.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("-1.00")]
    [InlineData("1.001")]
    [InlineData("1.999")]
    public void ParseNaira_rejects_invalid_amounts(string input)
    {
        Assert.Throws<FormatException>(() => Kobo.ParseNaira(input));
    }

    [Fact]
    public void FromKobo_rejects_negative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Kobo.FromKobo(-1));
    }

    [Fact]
    public void FromKoboUnchecked_allows_negative()
    {
        var kobo = Kobo.FromKoboUnchecked(-500);
        Assert.Equal(-500, kobo.Value);
    }

    [Fact]
    public void Addition_and_subtraction_are_exact()
    {
        var a = Kobo.FromKobo(250000);
        var b = Kobo.FromKobo(100000);
        Assert.Equal(350000, (a + b).Value);
        Assert.Equal(150000, (a - b).Value);
    }

    [Fact]
    public void Addition_overflow_throws()
    {
        var max = Kobo.FromKobo(long.MaxValue);
        var one = Kobo.FromKobo(1);
        Assert.Throws<OverflowException>(() => max + one);
    }

    [Fact]
    public void Comparisons_use_underlying_value()
    {
        var small = Kobo.FromKobo(100);
        var large = Kobo.FromKobo(200);
        Assert.True(small < large);
        Assert.True(large > small);
        Assert.True(small <= large);
        Assert.True(large >= small);
    }

    [Fact]
    public void ToNairaString_formats_two_decimal_places()
    {
        Assert.Equal("2500.00", Kobo.FromKobo(250000).ToNairaString());
        Assert.Equal("0.01", Kobo.FromKobo(1).ToNairaString());
    }

    [Fact]
    public void IsPositive_and_IsZero_reflect_value()
    {
        Assert.True(Kobo.FromKobo(1).IsPositive);
        Assert.False(Kobo.Zero.IsPositive);
        Assert.True(Kobo.Zero.IsZero);
    }
}
