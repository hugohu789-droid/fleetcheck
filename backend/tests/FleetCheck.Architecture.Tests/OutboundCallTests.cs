using NetArchTest.Rules;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// specs/demo-data.md, "Limits of the public demo": the API calls nobody. It sends no e-mail, message or web request, so a
/// visitor to the shared demo cannot make it reach an address they typed. A feature that has to (reminders by e-mail)
/// needs a rule for the demo first, and then changes this test.
/// </summary>
public class OutboundCallTests
{
    private static readonly string[] _clients =
        ["System.Net.Mail", "System.Net.Http.HttpClient", "System.Net.Http.IHttpClientFactory", "System.Net.WebSockets.ClientWebSocket", "System.Net.Sockets"];

    [Fact]
    public void NoLayerSendsMailOrCallsAnotherServer()
    {
        foreach (var layer in Layers.All)
        {
            var result = Types.InAssembly(layer).ShouldNot().HaveDependencyOnAny(_clients).GetResult();
            Assert.True(result.IsSuccessful, $"These call out:\n  {string.Join("\n  ", result.FailingTypeNames ?? [])}");
        }
    }
}
