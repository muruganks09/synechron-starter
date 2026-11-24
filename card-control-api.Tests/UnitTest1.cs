using CardControlApi;
using Microsoft.Extensions.Configuration;

namespace card_control_api.Tests;

public class CardControlServiceTests
{
    [Theory]
    [InlineData("CORP-1001", true)]
    [InlineData("CORP-2002", true)]
    [InlineData("CORP-3003", false)]
    [InlineData("", false)]
    public void EnforcesConfiguredCorporateEntitlements(string corporateId, bool expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Entitlements:CorporateIds:0"] = "CORP-1001",
                ["Entitlements:CorporateIds:1"] = "CORP-2002"
            }).Build();

        Assert.Equal(expected, new EntitlementService(configuration).IsEnabled(corporateId));
    }

    [Fact]
    public void RejectsPlaintextAsInvalidJwe()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Encryption:KeyId"] = "bank-dev-1",
                ["Encryption:PrivateKeyPath"] = "../.dev-keys/bank-dev-1.private.pem"
            }).Build();

        var decrypter = new PanDecrypter(configuration);
        Assert.Throws<FormatException>(() => decrypter.Decrypt("4111111111111111"));
    }
}
