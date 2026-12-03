using CampusConnect.Shared;
using CampusConnect.Shared.Configuration;
using CampusConnect.Shared.Security;
using Microsoft.Extensions.Options;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);
builder.AddCampusConnectCloudConfiguration();

var ocelotFile = builder.Environment.IsEnvironment("Docker") ? "ocelot.Docker.json" : "ocelot.json";
builder.Configuration.AddJsonFile(ocelotFile, optional: false, reloadOnChange: true);

builder.Services.AddCampusConnectJwtAuth(builder.Configuration);
builder.Services.AddOcelot(builder.Configuration);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseCampusConnectSecurityHeaders();
app.UseSwagger();
app.UseSwaggerUI();

app.MapPost("/api/auth/token", (TokenIssueRequest req, IOptions<JwtSettings> jwtOptions) =>
{
    var role = req.Role switch
    {
        AppRoles.Admin => AppRoles.Admin,
        AppRoles.Faculty => AppRoles.Faculty,
        AppRoles.Student => AppRoles.Student,
        _ => null
    };

    if (role is null || string.IsNullOrWhiteSpace(req.Username))
        return Results.BadRequest(new { error = "Valid Username and Role (Admin, Faculty, Student) are required." });

    var token = JwtTokenHelper.Issue(jwtOptions.Value, req.Username, role, req.RollNumber);
    return Results.Ok(new { access_token = token, token_type = "Bearer", role, expires_in = jwtOptions.Value.ExpiryMinutes * 60 });
});

app.MapGet("/health", () => Results.Ok(new { service = "ApiGateway", status = "Healthy" }));

app.UseAuthentication();
app.UseAuthorization();
await app.UseOcelot();

app.Run();

public sealed record TokenIssueRequest(string Username, string Role, string? RollNumber);

internal static class JwtTokenHelper
{
    public static string Issue(JwtSettings settings, string username, string role, string? rollNumber) =>
        JwtAuthExtensions.GenerateToken(settings, username, role, rollNumber);
}
