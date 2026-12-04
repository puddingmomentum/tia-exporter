using TiaExporter.Core.Helpers;
using Xunit;

namespace TiaExporter.Tests.Core.Helpers;

public class NameFilterTests
{
    [Theory]
    [InlineData("UserDiag_DiagnosticsData")]
    [InlineData("UserDiag_typeIOSystem")]
    [InlineData("userdiag_main")]
    public void IsMatch_ShouldMatchCaseInsensitively(string name)
    {
        var filter = new NameFilter("^UserDiag_");

        Assert.True(filter.IsMatch(name));
    }

    [Theory]
    [InlineData("fcRunHours")]
    [InlineData("Main_UserDiag_")]
    public void IsMatch_ShouldNotMatchOtherNames(string name)
    {
        var filter = new NameFilter("^UserDiag_");

        Assert.False(filter.IsMatch(name));
    }

    [Fact]
    public void IsMatch_NullName_ShouldNotMatch()
    {
        var filter = new NameFilter(".*");

        Assert.False(filter.IsMatch(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Create_NullOrEmptyPattern_ShouldReturnNull(string? pattern)
    {
        Assert.Null(NameFilter.Create(pattern));
    }

    [Fact]
    public void Create_Pattern_ShouldReturnFilter()
    {
        var filter = NameFilter.Create("^UserDiag_");

        Assert.NotNull(filter);
        Assert.Equal("^UserDiag_", filter!.Pattern);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("^UserDiag_")]
    [InlineData("(Foo|Bar)_DB$")]
    public void TryValidate_ValidPattern_ShouldSucceed(string? pattern)
    {
        Assert.True(NameFilter.TryValidate(pattern, out var error));
        Assert.Null(error);
    }

    [Theory]
    [InlineData("(")]
    [InlineData("[a-")]
    public void TryValidate_InvalidPattern_ShouldFailWithError(string pattern)
    {
        Assert.False(NameFilter.TryValidate(pattern, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }
}
