using System.Text.Json;
using FakeCrm.State;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace TalentSync.ContractTests;

/// <summary>
/// Test-only <c>POST /provider-states</c> for the Pact verifier. Every state first empties the store, so a contact
/// soft-deleted by an earlier interaction (the record stays, status <c>Deleted</c>) cannot change the next answer.
/// </summary>
internal sealed class ProviderStatesStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Map("/provider-states", states => states.Run(async context =>
        {
            var store = context.RequestServices.GetService(typeof(Store)) as Store
                ?? throw new InvalidOperationException("FakeCrm Store is not registered.");
            using var body = await JsonDocument.ParseAsync(context.Request.Body);
            var state = body.RootElement.GetProperty("state").GetString();

            store.Contacts.Clear();
            if (state == "contact c-1 exists")
            {
                store.Contacts["c-1"] = new Contact("Jane", "Doe", "jane@example.com", null, ContactStatus.Active, DateTimeOffset.UnixEpoch);
            }
            else if (state != "no contact c-1")
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
            }
        }));

        next(app);
    };
}
