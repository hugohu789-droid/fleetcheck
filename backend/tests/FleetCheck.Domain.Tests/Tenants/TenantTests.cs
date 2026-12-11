using FleetCheck.Domain.Tenants;

namespace FleetCheck.Domain.Tests.Tenants;

public class TenantTests
{
    [Fact]
    public void KeepsTheNameWithoutSurroundingSpaces()
    {
        var tenant = new Tenant("  Harbour Freight Ltd  ");

        Assert.Equal("Harbour Freight Ltd", tenant.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectsAnEmptyName(string name)
    {
        Assert.Throws<ArgumentException>(() => new Tenant(name));
    }

    [Fact]
    public void AcceptsANameAtTheMaximumLength()
    {
        var name = new string('a', Tenant.NameMaxLength);

        Assert.Equal(name, new Tenant(name).Name);
    }

    [Fact]
    public void RejectsANameOverTheMaximumLength()
    {
        Assert.Throws<ArgumentException>(() => new Tenant(new string('a', Tenant.NameMaxLength + 1)));
    }

    [Fact]
    public void AnOrganisationIsInAucklandUnlessGivenAnotherZone()
    {
        Assert.Equal("Pacific/Auckland", new Tenant("Harbour Freight Ltd").TimeZone);
        Assert.Equal("Australia/Sydney", new Tenant("Harbour Freight Ltd", "Australia/Sydney").TimeZone);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Pacific/Atlantis")] // Unknown.
    [InlineData("New Zealand Standard Time")] // A Windows name: only IANA names are kept.
    public void RejectsAnUnknownOrNonIanaTimeZone(string timeZone)
    {
        Assert.Throws<ArgumentException>(() => new Tenant("Harbour Freight Ltd", timeZone));
    }
}
