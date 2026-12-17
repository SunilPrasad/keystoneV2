using App.Api.Platform.Permissions;
using App.Api.Tests.Database;

using FluentAssertions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace App.Api.Tests.Api;

/// <summary>Coding standards: every endpoint declares a permission, is open to any member, or is explicitly anonymous.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class EndpointPermissionTests(DatabaseFixture database) : IDisposable
{
    private readonly ApiFactory _api = new(database);

    public void Dispose() => _api.Dispose();

    [Fact]
    public void Every_endpoint_declares_who_may_call_it()
    {
        var endpoints = _api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

        var undeclared = endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<PermissionRequirement>() is null
                && endpoint.Metadata.GetMetadata<AnyMemberRequirement>() is null
                && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .ToList();

        endpoints.Should().NotBeEmpty();
        undeclared.Should().BeEmpty();
    }

    [Fact]
    public void Only_the_sign_in_endpoints_are_anonymous()
    {
        var anonymous = _api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .ToList();

        anonymous.Should().BeEquivalentTo(
            "/api/auth/antiforgery",
            "/api/auth/sign-in",
            "/api/invitations/{token}",
            "/api/invitations/{token}/accept",
            "/api/auth/forgot-password",
            "/api/auth/reset-password/{token}",
            "/api/auth/reset-password/{token}");
    }
}