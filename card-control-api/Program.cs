using CardControlApi;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

var auth = builder.Configuration.GetSection("Auth");
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = auth["Authority"];
        options.Audience = auth["Audience"];
        options.RequireHttpsMetadata = auth.GetValue("RequireHttpsMetadata", false);
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = auth["Authority"],
            ValidAudience = auth["Audience"],
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RoleClaimType = "roles",
            ValidAlgorithms = ["RS256"]
        };
    });
builder.Services.AddAuthorization(options =>
    options.AddPolicy("CardControl.Write", policy =>
        policy.RequireAuthenticatedUser().RequireRole("CardControl.Write")));
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<PanDecrypter>();
builder.Services.AddSingleton<EntitlementService>();

var downstream = builder.Configuration.GetSection("Downstream");
builder.Services.AddHttpClient<TokenisationClient>(client =>
{
    client.BaseAddress = new Uri(downstream["TokenisationUrl"]!);
    client.Timeout = TimeSpan.FromSeconds(downstream.GetValue("TimeoutSeconds", 10));
});
builder.Services.AddHttpClient<CardPlatformClient>(client =>
{
    client.BaseAddress = new Uri(downstream["CardPlatformUrl"]!);
    client.Timeout = TimeSpan.FromSeconds(downstream.GetValue("TimeoutSeconds", 10));
});

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));

app.MapPost("/cards/{action:regex(lock|unlock)}", async (
    string action,
    CardActionRequest? request,
    HttpContext context,
    PanDecrypter decrypter,
    EntitlementService entitlements,
    TokenisationClient tokenisation,
    CardPlatformClient cards,
    CancellationToken cancellationToken) =>
{
    if (request is null || string.IsNullOrWhiteSpace(request.EncryptedPan) ||
        string.IsNullOrWhiteSpace(request.CorporateId))
        return ApiErrors.Problem(context, 400, "InvalidRequest", "encryptedPan and corporateId are required.");

    if (!entitlements.IsEnabled(request.CorporateId))
        return ApiErrors.Problem(context, 403, "CorporateNotEntitled",
            "The partner is not enabled for the requested corporate.");

    var initiatingUser = context.Request.Headers["X-Initiating-User"].ToString().Trim();
    if (string.IsNullOrEmpty(initiatingUser) || initiatingUser.Length > 128)
        return ApiErrors.Problem(context, 400, "InvalidRequest",
            "X-Initiating-User is required and must be at most 128 characters.");

    string pan;
    try
    {
        pan = decrypter.Decrypt(request.EncryptedPan);
    }
    catch (Exception ex) when (ex is FormatException or CryptographicException or ArgumentException)
    {
        return ApiErrors.Problem(context, 400, "InvalidEncryptedPan", "The encrypted PAN is invalid.");
    }

    if (pan.Length is < 12 or > 19 || !pan.All(char.IsAsciiDigit))
        return ApiErrors.Problem(context, 400, "InvalidPan", "The decrypted PAN is not valid.");

    try
    {
        var cardToken = await tokenisation.TokeniseAsync(pan, cancellationToken);
        var card = await cards.GetAsync(cardToken, cancellationToken);

        if (card.CorporateId is null || !entitlements.IsEnabled(card.CorporateId))
            return ApiErrors.Problem(context, 403, "CorporateNotEntitled",
                "The card is not assigned to an enabled corporate.");
        if (!string.Equals(request.CorporateId.Trim(), card.CorporateId, StringComparison.Ordinal))
            return ApiErrors.Problem(context, 403, "CorporateMismatch",
                "The supplied corporateId does not match the card.");

        var changed = action == "lock"
            ? await cards.LockAsync(cardToken, initiatingUser, cancellationToken)
            : await cards.UnlockAsync(cardToken, initiatingUser, cancellationToken);
        return Results.Ok(changed);
    }
    catch (DownstreamProblemException ex)
    {
        return ApiErrors.Problem(context, ex.StatusCode, ex.Code, ex.Detail);
    }
    catch (HttpRequestException)
    {
        return ApiErrors.Problem(context, 503, "ServiceUnavailable", "A downstream card service is unavailable.");
    }
    catch (TaskCanceledException ex) when (!ex.CancellationToken.IsCancellationRequested)
    {
        return ApiErrors.Problem(context, 503, "ServiceUnavailable", "A downstream card service timed out.");
    }
}).RequireAuthorization("CardControl.Write");

app.Run();
