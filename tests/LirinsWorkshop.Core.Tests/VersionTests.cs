using LirinsWorkshop.Core.Versioning;
using Xunit;

namespace LirinsWorkshop.Core.Tests;

public class VersionTests
{
    [Theory]
    [InlineData("v1.0", "1.0")]
    [InlineData("1.4.1", "1.4.1")]
    [InlineData("V1.3.2", "1.3.2")]
    [InlineData("1.2", "1.2")]
    [InlineData("v1", "1.0")]
    [InlineData(" v0.10.5 ", "0.10.5")]
    public void ParsesAllTagForms(string tag, string display) => Assert.Equal(display, ModVersion.Parse(tag).Display);

    [Theory]
    [InlineData("1.2", "1.2.0")]
    [InlineData("v1.0", "1")]
    [InlineData("V1.3.2", "1.3.2")]
    public void MissingPartsCountAsZero(string a, string b) => Assert.Equal(ModVersion.Parse(a), ModVersion.Parse(b));

    [Theory]
    [InlineData("v1.0.3", "v1.2.0")]
    [InlineData("1.3.2", "1.4.1")]
    [InlineData("V1.3.2", "1.4.0")]
    [InlineData("0.9.9", "0.10.0")]
    [InlineData("1.2-beta", "1.2")]
    [InlineData("0.7.2-ci.2367", "0.7.2")]
    public void Ordering(string lower, string higher) => Assert.True(ModVersion.Parse(lower) < ModVersion.Parse(higher));

    [Theory]
    [InlineData("")]
    [InlineData("latest")]
    [InlineData("vX")]
    public void RejectsNonVersions(string tag) => Assert.False(ModVersion.TryParse(tag, out _));
}
