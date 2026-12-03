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
}
