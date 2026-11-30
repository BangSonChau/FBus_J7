var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json — nguồn để frontend sinh API client (npm run gen:api)
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "FBus API v1")); // /swagger
}

app.MapControllers();
app.Run();

public partial class Program; // cho WebApplicationFactory<Program> trong FBus.Tests
