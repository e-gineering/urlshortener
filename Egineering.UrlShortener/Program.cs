using System.Security.Claims;
using System.Text;
using Egineering.UrlShortener.DTOs.Request;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Identity.Web;
using Scalar.AspNetCore;
using Constants = Egineering.UrlShortener.Services.Helpers.Constants;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

builder.Services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApp(builder.Configuration.GetSection("AzureAd"));
builder.Services.AddAuthorization();
builder.Services.AddAntiforgery();

builder.Services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

AddServices(builder.Services);

var publicBaseUrl = builder.Configuration["PublicBaseUrl"]?.TrimEnd('/')
    ?? throw new InvalidOperationException("The PublicBaseUrl setting is missing.");

var app = builder.Build();

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", async (HttpContext httpContext) => { await ProcessHtmlRequest(httpContext, "index.html"); });
app.MapGet("/setup", async (HttpContext httpContext) => { await ProcessHtmlRequest(httpContext, "setup.html"); });

app.MapGet("/login", () => Results.Challenge(
    new AuthenticationProperties { RedirectUri = "/" },
    [OpenIdConnectDefaults.AuthenticationScheme]));

app.MapPost("/logout", async (HttpContext httpContext, IAntiforgery antiforgery) =>
{
    try
    {
        await antiforgery.ValidateRequestAsync(httpContext);
    }
    catch (AntiforgeryValidationException)
    {
        return Results.BadRequest();
    }

    await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/");
});

app.MapGet("/api/me", (HttpContext httpContext, ClaimsPrincipal user, IAntiforgery antiforgery) =>
{
    if (user.Identity?.IsAuthenticated != true)
    {
        return Results.Unauthorized();
    }

    return Results.Ok(new
    {
        name = user.FindFirstValue("name"),
        username = user.FindFirstValue("preferred_username"),
        antiforgeryToken = antiforgery.GetAndStoreTokens(httpContext).RequestToken
    });
});

app.MapGet("/{vanity}", async (string vanity, HttpContext httpContext, IAzureTableStorageService service) =>
{
    try
    {
        var resultUrl = await service.GetUrlFromVanityAsync(vanity);

        httpContext.Response.StatusCode = 302;
        httpContext.Response.Redirect(resultUrl);
    }
    catch (RequestFailedException requestFailedException)
    {
        await HandleRequestFailedException(httpContext.Response, requestFailedException);
    }
    catch (UrlEntityNotFoundException urlEntityNotFoundException)
    {
        httpContext.Response.StatusCode = 404;
        await httpContext.Response.WriteAsJsonAsync(new { message = urlEntityNotFoundException.Message });
    }
});

app.MapGet("/api/urls", async (IAzureTableStorageService service, HttpContext httpContext) =>
{
    try
    {
        var urls = service.GetAllPublicUrls();

        httpContext.Response.StatusCode = 200;
        await httpContext.Response.WriteAsJsonAsync(urls);
    }
    catch (RequestFailedException requestFailedException)
    {
        await HandleRequestFailedException(httpContext.Response, requestFailedException);
    }
});

app.MapPost("/api/urls", async (UrlRequest urlRequest, IAzureTableStorageService service,
    HttpContext httpContext) =>
{
    try
    {
        ValidateAuthHeader(httpContext.Request);

        var vanity = await service.AddUrl(urlRequest);

        httpContext.Response.StatusCode = 201;
        var shortenedUrl = $"{httpContext.Request.Scheme}://{httpContext.Request.Host}/{vanity}";
        await httpContext.Response.WriteAsJsonAsync(new { shortenedUrl });
    }
    catch (RequestFailedException requestFailedException)
    {
        await HandleRequestFailedException(httpContext.Response, requestFailedException);
    }
    catch (UnauthorizedException unauthorizedException)
    {
        httpContext.Response.StatusCode = 401;
        await httpContext.Response.WriteAsJsonAsync(new { message = unauthorizedException.Message });
    }
    catch (ConflictException conflictException)
    {
        httpContext.Response.StatusCode = 409;
        await httpContext.Response.WriteAsJsonAsync(new { message = conflictException.Message });
    }
});

app.MapPut("/api/urls", async (UrlRequest urlRequest, IAzureTableStorageService service,
    HttpContext httpContext) =>
{
    try
    {
        ValidateAuthHeader(httpContext.Request);

        await service.ReplaceUrl(urlRequest);

        httpContext.Response.StatusCode = 204;
    }
    catch (RequestFailedException requestFailedException)
    {
        await HandleRequestFailedException(httpContext.Response, requestFailedException);
    }
    catch (UnauthorizedException unauthorizedException)
    {
        httpContext.Response.StatusCode = 401;
        await httpContext.Response.WriteAsJsonAsync(new { message = unauthorizedException.Message });
    }
    catch (UrlEntityNotFoundException urlEntityNotFoundException)
    {
        httpContext.Response.StatusCode = 404;
        await httpContext.Response.WriteAsJsonAsync(new { message = urlEntityNotFoundException.Message });
    }
});

app.MapPatch("api/{vanity}/toggle-public", async (string vanity, IAzureTableStorageService service,
       HttpContext httpContext) =>
{
    try
    {
        ValidateAuthHeader(httpContext.Request);

        await service.TogglePublic(vanity);

        httpContext.Response.StatusCode = 204;
    }
    catch (RequestFailedException requestFailedException)
    {
        await HandleRequestFailedException(httpContext.Response, requestFailedException);
    }
    catch (UnauthorizedException unauthorizedException)
    {
        httpContext.Response.StatusCode = 401;
        await httpContext.Response.WriteAsJsonAsync(new { message = unauthorizedException.Message });
    }
    catch (UrlEntityNotFoundException urlEntityNotFoundException)
    {
        httpContext.Response.StatusCode = 404;
        await httpContext.Response.WriteAsJsonAsync(new { message = urlEntityNotFoundException.Message });
    }
});

app.MapGet("/api/urls/{vanity}/qr", async (string vanity, HttpContext httpContext,
    IAzureTableStorageService storageService, IQRCodeService qrCodeService) =>
{
    if (!await storageService.VanityExistsAsync(vanity))
    {
        return Results.NotFound(new { message = new UrlEntityNotFoundException(vanity).Message });
    }

    var shortUrl = $"{publicBaseUrl}/{Uri.EscapeDataString(vanity)}";
    httpContext.Response.Headers.CacheControl = "public, max-age=86400";
    return GenerateQRCode(Convert.ToBase64String(Encoding.UTF8.GetBytes(shortUrl)), qrCodeService);
});

app.MapPost("/api/qr", async (QRCodeGenerationRequest request, HttpContext httpContext,
    IQRCodeService service, IAntiforgery antiforgery) =>
{
    if (!HasValidToken(httpContext.Request))
    {
        if (httpContext.User.Identity?.IsAuthenticated != true)
        {
            return Results.Json(new { message = "Sign in or send a valid auth token to generate a QR code." }, statusCode: 401);
        }

        try
        {
            await antiforgery.ValidateRequestAsync(httpContext);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.BadRequest(new { message = "The antiforgery token is missing or invalid." });
        }
    }

    return GenerateQRCode(request.Url, service);
});

app.Run();
return;

async Task ProcessHtmlRequest(HttpContext context, string page)
{
    context.Response.Headers.ContentType = "text/html; charset=UTF-8";
    await context.Response.SendFileAsync($"wwwroot/{page}");
}

static void AddServices(IServiceCollection services)
{
    services.AddSingleton<IAzureTableStorageService, AzureTableStorageService>();
    services.AddSingleton<IQRCodeService, QRCodeService>();
}

bool HasValidToken(HttpRequest request)
{
    return request.Headers.ContainsKey(Constants.Authorization)
        && request.Headers.Authorization == builder.Configuration[Constants.SecurityToken];
}

void ValidateAuthHeader(HttpRequest request)
{
    if (!HasValidToken(request))
    {
        throw new UnauthorizedException();
    }
}

static async Task HandleRequestFailedException(HttpResponse response, RequestFailedException exception)
{
    response.StatusCode = exception.Status;

    var message = exception.Message.Split("\n").First();

    await response.WriteAsJsonAsync(new { message });
}

IResult GenerateQRCode(string url, IQRCodeService service)
{
    var qrCodeBytes = service.GenerateQRCode(url);

    var mimeType = "image/png";

    return Results.File(qrCodeBytes, mimeType, "qr.png");
}
