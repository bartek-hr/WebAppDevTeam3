using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using GameShelf.Server.Shared;
using GameShelf.Server.Tests.Features;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Tests.Infrastructure;

// Alleen voor deze tests: een controller die de foutpaden raakt
[ApiController]
[AllowAnonymous]
[Route("api/test-errors")]
public class TestErrorsController : ControllerBase
{
    public record Input([Required(ErrorMessage = "Titel is verplicht")] string? Title);

    [HttpGet("crash")]
    public IActionResult Crash() => throw new InvalidOperationException("geheim detail");

    [HttpGet("concurrent-change")]
    public IActionResult ConcurrentChange() => throw new DbUpdateConcurrencyException("rij is gewijzigd");

    [HttpGet("database-error")]
    public IActionResult DatabaseError() => throw new DbUpdateException("geheim detail", new InvalidOperationException());

    [HttpPost("validate")]
    public IActionResult Validate(Input input) => Ok(input);
}

// AuthTestFactory gebruikt een in-memory database, zodat het opstarten de echte LocalDB niet vult
public class ErrorHandlingTests(AuthTestFactory factory) : IClassFixture<AuthTestFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static async Task<string?> MessageOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ApiError>())?.Message;

    [Fact]
    public async Task Unknown_api_route_is_404_with_message()
    {
        var response = await _client.GetAsync("/api/bestaat-niet");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Niet gevonden.", await MessageOf(response));
    }

    [Fact]
    public async Task Unhandled_exception_is_500_without_details()
    {
        var response = await _client.GetAsync("/api/test-errors/crash");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("Er ging iets mis op de server.", await MessageOf(response));
    }

    [Fact]
    public async Task Concurrent_change_is_409_with_retry_message()
    {
        var response = await _client.GetAsync("/api/test-errors/concurrent-change");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Er is tegelijk iets anders gewijzigd. Vernieuw de pagina en probeer het opnieuw.", await MessageOf(response));
    }

    [Fact]
    public async Task Other_database_error_stays_500_without_details()
    {
        var response = await _client.GetAsync("/api/test-errors/database-error");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("Er ging iets mis op de server.", await MessageOf(response));
    }

    [Fact]
    public async Task Invalid_input_is_400_with_validation_message()
    {
        var response = await _client.PostAsJsonAsync("/api/test-errors/validate", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Titel is verplicht", await MessageOf(response));
    }

    [Theory]
    [InlineData("http://localhost:5173", true)]
    [InlineData("http://evil.example", false)]
    public async Task Cors_allows_only_configured_origins(string origin, bool allowed)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/bestaat-niet");
        request.Headers.Add("Origin", origin);

        var response = await _client.SendAsync(request);

        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
    }
}
