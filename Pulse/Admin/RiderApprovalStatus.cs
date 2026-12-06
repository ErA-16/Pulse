namespace Pulse.Admin;

public enum RiderApprovalStatus
{
    Pending,
    Approved,
    Rejected
}

public static class RiderApprovalStatusParser
{
    public static bool TryParse(string? value, out RiderApprovalStatus? status)
    {
        status = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var normalized = value.Replace("_", string.Empty).Replace("-", string.Empty).Trim();

        if (long.TryParse(normalized, out _))
        {
            return false;
        }

        if (!Enum.TryParse<RiderApprovalStatus>(normalized, true, out var parsed)
            || !Enum.IsDefined(parsed))
        {
            return false;
        }

        status = parsed;
        return true;
    }
}
