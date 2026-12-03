using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using PactNet.Verifier;
using PactNet;

namespace TalentSync.ContractTests;

/// <summary>
/// Replays the pact against FakeCrm on a real port: the verifier is a separate native process and cannot reach
/// an in-memory TestServer.
/// </summary>
[Collection(ContractCollection.Name)]
public sealed class FakeCrmProviderTests
{
    [Fact]
    public async Task FakeCrmHonoursSyncWorkerPact()
    {
        // The factory's own UseKestrel swaps the in-memory TestServer for a real Kestrel on a free port.
        await using var root = new WebApplicationFactory<Program>();
        await using var factory = root.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, ProviderStatesStartupFilter>()));
        factory.UseKestrel();
        factory.StartServer();
        var address = factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        var baseUri = new Uri(address);

        using var verifier = new PactVerifier("FakeCrm", new PactVerifierConfig());
        verifier
            .WithHttpEndpoint(baseUri)
            .WithFileSource(new FileInfo(Path.Combine(ContractCollection.PactDirectory, "SyncWorker-FakeCrm.json")))
            .WithProviderStateUrl(new Uri(baseUri, "/provider-states"))
            .Verify();
    }
}
