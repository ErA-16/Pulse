using Pulse.Admin;

namespace Pulse.Tests.Unit.Admin;

public sealed class RiderApprovalStatusParserTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void TryParse_ReturnsTrueAndNull_ForMissingValue(string? value)
    {
        var ok = RiderApprovalStatusParser.TryParse(value, out var status);

        Assert.True(ok);
        Assert.Null(status);
    }

    [Theory]
    [InlineData("Pending", RiderApprovalStatus.Pending)]
    [InlineData("pending", RiderApprovalStatus.Pending)]
    [InlineData("PENDING", RiderApprovalStatus.Pending)]
    [InlineData("Approved", RiderApprovalStatus.Approved)]
    [InlineData("approved", RiderApprovalStatus.Approved)]
    [InlineData("Rejected", RiderApprovalStatus.Rejected)]
    [InlineData("rejected", RiderApprovalStatus.Rejected)]
    public void TryParse_ReturnsTrue_ForValidNames(string value, RiderApprovalStatus expected)
    {
        var ok = RiderApprovalStatusParser.TryParse(value, out var status);

        Assert.True(ok);
        Assert.Equal(expected, status);
    }

    [Theory]
    [InlineData("pending")]
    [InlineData("approved")]
    [InlineData("rejected")]
    public void TryParse_IsCaseInsensitive(string value)
    {
        var ok = RiderApprovalStatusParser.TryParse(value, out var status);

        Assert.True(ok);
        Assert.NotNull(status);
    }

    [Theory]
    [InlineData("Pen_ding", RiderApprovalStatus.Pending)]
    [InlineData("App-roved", RiderApprovalStatus.Approved)]
    [InlineData("Re_ject-ed", RiderApprovalStatus.Rejected)]
    public void TryParse_AcceptsHyphensAndUnderscores(string value, RiderApprovalStatus expected)
    {
        var ok = RiderApprovalStatusParser.TryParse(value, out var status);

        Assert.True(ok);
        Assert.Equal(expected, status);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("active")]
    [InlineData("999")]
    [InlineData("nope")]
    public void TryParse_ReturnsFalse_ForUnknownValues(string value)
    {
        var ok = RiderApprovalStatusParser.TryParse(value, out var status);

        Assert.False(ok);
        Assert.Null(status);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("2")]
    [InlineData("+1")]
    [InlineData("01")]
    [InlineData(" 1 ")]
    public void TryParse_ReturnsFalse_ForNumericValues(string value)
    {
        var ok = RiderApprovalStatusParser.TryParse(value, out var status);

        Assert.False(ok);
        Assert.Null(status);
    }
}