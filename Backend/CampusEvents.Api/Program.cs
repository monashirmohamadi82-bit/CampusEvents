using CampusEvents.Api.OpenApi;
using CampusEvents.Infrastructure;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'DefaultConnection' is not configured. " +
        "Set it using User Secrets or the ConnectionStrings__DefaultConnection environment variable.");
}

builder.Services.AddInfrastructure(connectionString, builder.Configuration);
var frontendBaseUrl = builder.Configuration["Frontend:BaseUrl"];
builder.Services.AddCors(options =>
    options.AddPolicy("Frontend", policy =>
    {
        if (Uri.TryCreate(frontendBaseUrl, UriKind.Absolute, out var frontendUri) &&
            (frontendUri.Scheme == Uri.UriSchemeHttp ||
             frontendUri.Scheme == Uri.UriSchemeHttps))
        {
            policy
                .WithOrigins(frontendUri.GetLeftPart(UriPartial.Authority))
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    }));
builder.Services.AddControllers();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<JwtBearerOpenApiTransformer>();
    options.AddOperationTransformer<JwtBearerOpenApiTransformer>();
});
builder.Services.Configure<ApiBehaviorOptions>(options =>
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(
                entry => entry.Key,
                _ => new[] { "مقدار واردشده معتبر نیست." });

        return new BadRequestObjectResult(new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "اطلاعات ارسالی معتبر نیست.",
            Detail = "لطفاً اطلاعات را بررسی و دوباره ارسال کنید."
        });
    });

builder.Services.AddSingleton<
    Microsoft.AspNetCore.Authorization.IAuthorizationMiddlewareResultHandler,
    CampusEvents.Api.Authorization.CustomAuthorizationMiddlewareResultHandler>();

var app = builder.Build();

// Configure the HTTP request pipeline.

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUi(settings =>
    {
        settings.Path = "/swagger";
        settings.DocumentPath = "/openapi/v1.json";
    });
}

app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseCors("Frontend");

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

// Serve the React application for non-API routes.
app.MapFallbackToFile("{*path:nonfile}", "index.html");

app.Run();
