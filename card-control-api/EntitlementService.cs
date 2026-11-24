namespace CardControlApi;

public sealed class EntitlementService
{
    private readonly HashSet<string> _corporates;

    public EntitlementService(IConfiguration configuration)
    {
        _corporates = configuration.GetSection("Entitlements:CorporateIds")
            .Get<string[]>()?.ToHashSet(StringComparer.Ordinal) ?? [];
    }

    public bool IsEnabled(string corporateId) => _corporates.Contains(corporateId.Trim());
}
