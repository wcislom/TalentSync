using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PactNet;
using TalentSync.Recruitment.Domain;
using TalentSync.Sync.Application.Ports;
using TalentSync.Sync.Infrastructure;

namespace TalentSync.ContractTests;

/// <summary>The real CRM client from <c>AddSyncInfrastructure</c> against Pact's mock server. Writes the pact file.</summary>
[Collection(ContractCollection.Name)]
public sealed class SyncWorkerCrmConsumerTests
{
    private static readonly Candidate Jane = new("c-1", "Jane", "Doe", "jane@example.com", "+48 600 000 000", "Ten years of .NET");

    private readonly IPactBuilderV4 _pact = Pact.V4("SyncWorker", "FakeCrm", new PactConfig { PactDir = ContractCollection.PactDirectory })
        .WithHttpInteractions();

    [Fact]
    public async Task PutNewContact_ReturnsDone()
    {
        _pact.UponReceiving("a PUT of a new contact")
            .Given("no contact c-1")
            .WithRequest(HttpMethod.Put, "/contacts/c-1")
            .WithJsonBody(new { firstName = "Jane", lastName = "Doe", email = "jane@example.com", phone = "+48 600 000 000" })
            .WillRespond()
            .WithStatus(System.Net.HttpStatusCode.Created);

        await _pact.VerifyAsync(async context =>
        {
            var result = await CreateClient(context.MockServerUri).UpsertContactAsync(Jane, TestContext.Current.CancellationToken);
            Assert.Same(CrmResult.Done, result);
        });
    }

    [Fact]
    public async Task DeleteExistingContact_ReturnsDone()
    {
        _pact.UponReceiving("a DELETE of an existing contact")
            .Given("contact c-1 exists")
            .WithRequest(HttpMethod.Delete, "/contacts/c-1")
            .WillRespond()
            .WithStatus(System.Net.HttpStatusCode.NoContent);

        await _pact.VerifyAsync(async context =>
        {
            var result = await CreateClient(context.MockServerUri).DeleteContactAsync("c-1", TestContext.Current.CancellationToken);
            Assert.Same(CrmResult.Done, result);
        });
    }

    // D1, scenario S8: a contact that never existed counts as already deleted.
    [Fact]
    public async Task DeleteUnknownContact_ReturnsDone()
    {
        _pact.UponReceiving("a DELETE of an unknown contact")
            .Given("no contact c-1")
            .WithRequest(HttpMethod.Delete, "/contacts/c-1")
            .WillRespond()
            .WithStatus(System.Net.HttpStatusCode.NotFound);

        await _pact.VerifyAsync(async context =>
        {
            var result = await CreateClient(context.MockServerUri).DeleteContactAsync("c-1", TestContext.Current.CancellationToken);
            Assert.Same(CrmResult.Done, result);
        });
    }

    private static ICrm CreateClient(Uri baseUrl)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Crm:BaseUrl"] = baseUrl.ToString(),
                ["Crm:Resilience:Retry:MaxRetryAttempts"] = "2",
                ["ConnectionStrings:Sql"] = "Server=unused",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSyncInfrastructure(configuration);
        return services.BuildServiceProvider().GetRequiredService<ICrm>();
    }
}
