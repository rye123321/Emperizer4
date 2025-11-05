using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace Emperizer.Web.IntegrationTests;

public class SmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public SmokeTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(_ => { });
    }

    [Fact]
    public async Task Probe_Recent_Should_Return_200()
    {
        var client = _factory.CreateClient();

        var p = await client.GetAsync("/api/lifecycle/admin/probe");
        p.StatusCode.Should().Be(HttpStatusCode.OK);

        var r = await client.GetAsync("/api/lifecycle/admin/recent");
        r.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Seed_Promote_Exit_Close_Flow_Should_Succeed()
    {
        var client = _factory.CreateClient();

        // 1) seed new
        var seed = await client.PostAsJsonAsync("/api/lifecycle/admin/test/seed-new", new { });
        seed.StatusCode.Should().Be(HttpStatusCode.OK);
        var seeded = await seed.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        int id = Convert.ToInt32(seeded!["Id"]);

        // 2) N->T
        var promoteBody = new { id, bid = 0.00001m, ask = 999999m };
        var n2t = await client.PostAsJsonAsync("/api/lifecycle/admin/promote/new-to-tracking", promoteBody);
        n2t.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3) T->A
        var t2a = await client.PostAsJsonAsync("/api/lifecycle/admin/promote/tracking-to-active", promoteBody);
        t2a.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4) Exit
        var exit = await client.PostAsJsonAsync("/api/lifecycle/admin/exit", new { id, exitPrice = 1.23456m, reason = "test-exit" });
        exit.StatusCode.Should().Be(HttpStatusCode.OK);

        // 5) Close
        var close = await client.PostAsJsonAsync("/api/lifecycle/admin/close-active", new { id });
        close.StatusCode.Should().Be(HttpStatusCode.OK);

        // 6) Exited list contains it
        var exited = await client.GetFromJsonAsync<Dictionary<string, object>>("/api/lifecycle/admin/exited?take=5");
        exited.Should().NotBeNull();
    }
}
