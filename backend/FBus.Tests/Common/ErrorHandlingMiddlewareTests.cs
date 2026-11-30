using System.Text.Json;
using FBus.Api.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace FBus.Tests.Common;

public class ErrorHandlingMiddlewareTests
{
    [Fact]
    public async Task Invoke_AppException_WritesEnvelopeWithMappedStatus()
    {
        var (status, json) = await RunAsync(_ => throw new AppException(ErrorCodes.TripFull, details: new { tripId = "t1" }));

        Assert.Equal(409, status);
        Assert.False(json.GetProperty("success").GetBoolean());
        var error = json.GetProperty("error");
        Assert.Equal("TRIP_FULL", error.GetProperty("code").GetString());
        Assert.Equal(ErrorCodes.DefaultMessage(ErrorCodes.TripFull), error.GetProperty("message").GetString());
        Assert.Equal("t1", error.GetProperty("details").GetProperty("tripId").GetString());
    }

    [Fact]
    public async Task Invoke_UnknownException_Returns500WithoutLeakingDetails()
    {
        var (status, json) = await RunAsync(_ => throw new InvalidOperationException("secret connection string"));

        Assert.Equal(500, status);
        var error = json.GetProperty("error");
        Assert.Equal("INTERNAL_ERROR", error.GetProperty("code").GetString());
        Assert.DoesNotContain("secret", json.GetRawText());
    }

    [Fact]
    public async Task Invoke_NoException_PassesThrough()
    {
        var context = new DefaultHttpContext();
        var middleware = new ErrorHandlingMiddleware(c => { c.Response.StatusCode = 204; return Task.CompletedTask; },
            NullLogger<ErrorHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(204, context.Response.StatusCode);
    }

    private static async Task<(int Status, JsonElement Json)> RunAsync(RequestDelegate next)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new ErrorHandlingMiddleware(next, NullLogger<ErrorHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, doc.RootElement.Clone());
    }
}
