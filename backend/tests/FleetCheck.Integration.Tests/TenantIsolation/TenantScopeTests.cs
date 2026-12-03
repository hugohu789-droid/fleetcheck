using FleetCheck.Application.Common;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>CLAUDE.md: jobs and imports run inside TenantScope.For(tenantId).</summary>
public class TenantScopeTests
{
    [Fact]
    public void AScopeSetsTheTenantAndRestoresThePreviousOneWhenDisposed()
    {
        var outer = Guid.CreateVersion7();
        var inner = Guid.CreateVersion7();
        Assert.Null(TenantScope.Current);

        using (TenantScope.For(outer))
        {
            Assert.Equal(outer, TenantScope.Current);
            using (TenantScope.For(inner))
            {
                Assert.Equal(inner, TenantScope.Current);
            }

            Assert.Equal(outer, TenantScope.Current);
        }

        Assert.Null(TenantScope.Current);
    }

    [Fact]
    public async Task AScopeFlowsIntoAwaitedWork()
    {
        var tenant = Guid.CreateVersion7();

        using (TenantScope.For(tenant))
        {
            await Task.Yield();
            Assert.Equal(tenant, await Task.Run(() => TenantScope.Current));
        }
    }

    [Fact]
    public void TheEmptyGuidIsNotATenant() =>
        Assert.Throws<ArgumentException>(() => TenantScope.For(Guid.Empty));
}
