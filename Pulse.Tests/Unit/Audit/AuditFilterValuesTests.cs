using Pulse.Audit;

namespace Pulse.Tests.Unit.Audit;

public sealed class AuditFilterValuesTests
{
    [Fact]
    public void IsActorType_ReturnsTrue_ForNull()
    {
        Assert.True(AuditFilterValues.IsActorType(null));
    }

    [Theory]
    [InlineData(AuditActorTypes.Admin)]
    [InlineData(AuditActorTypes.Hospital)]
    [InlineData(AuditActorTypes.System)]
    public void IsActorType_ReturnsTrue_ForAllowedValues(string value)
    {
        Assert.True(AuditFilterValues.IsActorType(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Admin")]
    [InlineData("HOSPITAL")]
    [InlineData("unknown")]
    public void IsActorType_ReturnsFalse_ForUnknownOrDifferentCase(string value)
    {
        Assert.False(AuditFilterValues.IsActorType(value));
    }

    [Fact]
    public void IsEntityType_ReturnsTrue_ForNull()
    {
        Assert.True(AuditFilterValues.IsEntityType(null));
    }

    [Theory]
    [InlineData(AuditEntityTypes.Rider)]
    [InlineData(AuditEntityTypes.HospitalSite)]
    [InlineData(AuditEntityTypes.CancellationRule)]
    public void IsEntityType_ReturnsTrue_ForAllowedValues(string value)
    {
        Assert.True(AuditFilterValues.IsEntityType(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Rider")]
    [InlineData("unknown")]
    public void IsEntityType_ReturnsFalse_ForUnknownOrDifferentCase(string value)
    {
        Assert.False(AuditFilterValues.IsEntityType(value));
    }

    [Fact]
    public void IsAction_ReturnsTrue_ForNull()
    {
        Assert.True(AuditFilterValues.IsAction(null));
    }

    [Theory]
    [InlineData(AuditActions.RiderApproved)]
    [InlineData(AuditActions.RiderRejected)]
    [InlineData(AuditActions.RiderAvailabilityEnabled)]
    [InlineData(AuditActions.HospitalSiteCreated)]
    [InlineData(AuditActions.HospitalSiteUpdated)]
    [InlineData(AuditActions.CancellationRuleCreated)]
    public void IsAction_ReturnsTrue_ForAllowedValues(string value)
    {
        Assert.True(AuditFilterValues.IsAction(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("rider.approve")]
    [InlineData("Rider.approved")]
    [InlineData("unknown")]
    public void IsAction_ReturnsFalse_ForUnknownOrDifferentCase(string value)
    {
        Assert.False(AuditFilterValues.IsAction(value));
    }
}