using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// ---------------------------------------------------------
// Database configuration
// ---------------------------------------------------------

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
   ?? throw new InvalidOperationException(
      "Connection string 'DefaultConnection' is missing.");

// Determine whether the application is running
// in resource preparation mode.
var preparingResources = args.Contains(
   "--prepare-resources",
   StringComparer.OrdinalIgnoreCase);

// Configure SQL Server according to the execution mode.
builder.Services.AddDbContext<ShelfAndSoundDbContext>(options =>
{
   options.UseSqlServer(connectionString, sqlOptions =>
   {
      if (preparingResources)
      {
         // Allow more time for large EPUB resource operations.
         sqlOptions.CommandTimeout(120);

         // Reduce the number of resources per database batch.
         // This limits the amount of binary data sent
         // in each database command.
         sqlOptions.MaxBatchSize(5);
      }
   });
});

// ---------------------------------------------------------
// Identity and authentication
// ---------------------------------------------------------

// MemberUserStore handles account creation through
// the Identity registration endpoint.
builder.Services.AddIdentityApiEndpoints<IdentityUser>(options =>
{
   options.User.RequireUniqueEmail = true;
})
   .AddRoles<IdentityRole>()
   .AddEntityFrameworkStores<ShelfAndSoundDbContext>()
   .AddUserStore<MemberUserStore>();

// ---------------------------------------------------------
// Application services and dependency injection
// ---------------------------------------------------------

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddScoped<ILoanService, LoanService>();

// Extracts original resources from supported book formats.
builder.Services.AddSingleton<
   IBookResourceExtractor, EpubResourceExtractor>();

// Stores and retrieves individual book resources using SQL Server.
builder.Services.AddScoped<
   IBookResourceStorage, SqlBookResourceStorage>();

// Coordinates resource extraction from existing books.
builder.Services.AddScoped<
   IBookResourcePreparationService,
   BookResourcePreparationService>();

// Coordinates authorised access to individual book resources.
builder.Services.AddScoped<
   IBookReaderService, BookReaderService>();

// Coordinates book registration, original file storage
// and automatic resource extraction.
builder.Services.AddScoped<
   IBookRegistrationService, BookRegistrationService>();

// ---------------------------------------------------------
// HTTP client for EPUB downloads
// ---------------------------------------------------------

// Used when the librarian pastes a direct Standard Ebooks
// download link.
builder.Services.AddHttpClient("EpubDownloads", client =>
{
   client.Timeout = TimeSpan.FromSeconds(30);
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
   // Keep the request on the approved host,
   // including when a URL redirects.
   AllowAutoRedirect = false,
   UseCookies = false
});

var app = builder.Build();

// ---------------------------------------------------------
// Command-line preparation of existing book resources
// ---------------------------------------------------------

// Run resource preparation only when explicitly requested.
// Command: dotnet run -- --prepare-resources
if (preparingResources)
{
   await using var scope = app.Services.CreateAsyncScope();

   try
   {
      var preparationService = scope.ServiceProvider
         .GetRequiredService<IBookResourcePreparationService>();

      Console.WriteLine(
         "Starting book resource preparation...");

      await preparationService.PrepareAllBooksAsync(
         CancellationToken.None);

      Console.WriteLine(
         "Book resource preparation completed successfully.");
   }
   catch (Exception ex)
   {
      app.Logger.LogError(
         ex,
         "Book resource preparation failed.");

      Environment.ExitCode = 1;
   }

   // Exit without starting the web server.
   return;
}

// ---------------------------------------------------------
// Identity role initialization
// ---------------------------------------------------------

// Ensure the Member and Librarian roles exist
// before accepting requests.
await IdentityRoleSetup.InitializeAsync(app);

// ---------------------------------------------------------
// HTTP request pipeline
// ---------------------------------------------------------

if (app.Environment.IsDevelopment())
{
   app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseRouting();

// Give the reader a JSON message when an unauthenticated
// request receives an empty 401.
app.UseStatusCodePages(async statusContext =>
{
   var httpContext = statusContext.HttpContext;

   if (httpContext.Response.StatusCode != StatusCodes.Status401Unauthorized ||
       httpContext.Request.RouteValues["controller"]?.ToString() != "Reader")
   {
      return;
   }

   var message = httpContext.Request.RouteValues["action"]?.ToString() switch
   {
      "GetChapters" => "Please sign in to view the chapters in this book.",
      "GetChapter" => "Please sign in to read this chapter.",
      _ => null
   };

   if (message is not null)
   {
      await httpContext.Response.WriteAsJsonAsync(new
      {
         code = "sign_in_required",
         message
      });
   }
});

app.UseAuthentication();
app.UseAuthorization();

// ---------------------------------------------------------
// Authentication endpoints
// ---------------------------------------------------------

var auth = app.MapGroup("/api/auth");

auth.MapIdentityApi<IdentityUser>();

// The React client sends an empty JSON object when signing out.
auth.MapPost("/logout", async (
   [FromBody] object request,
   SignInManager<IdentityUser> signInManager) =>
{
   await signInManager.SignOutAsync();

   return Results.Ok(new
   {
      message = "You have signed out successfully."
   });
})
.RequireAuthorization();

// ---------------------------------------------------------
// Librarian access
// ---------------------------------------------------------

app.MapGet("/api/librarian/access", () =>
   Results.Ok(new
   {
      message = "Librarian access granted."
   }))
   .RequireAuthorization(
      policy => policy.RequireRole("Librarian"));

// ---------------------------------------------------------
// Controller endpoints
// ---------------------------------------------------------

app.MapControllers();

app.Run();