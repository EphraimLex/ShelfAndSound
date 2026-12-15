using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
   ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");

builder.Services.AddDbContext<ShelfAndSoundDbContext>(options =>
   options.UseSqlServer(connectionString));

// MemberUserStore handles account creation through the Identity registration endpoint.
builder.Services.AddIdentityApiEndpoints<IdentityUser>(options =>
{
   options.User.RequireUniqueEmail = true;
})
   .AddRoles<IdentityRole>()
   .AddEntityFrameworkStores<ShelfAndSoundDbContext>()
   .AddUserStore<MemberUserStore>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ILoanService, LoanService>();

// Used when the librarian pastes a direct Standard Ebooks download link.
builder.Services.AddHttpClient("EpubDownloads", client =>
{
   client.Timeout = TimeSpan.FromSeconds(30);
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
   // Keep the request on the approved host, including when a URL redirects.
   AllowAutoRedirect = false,
   UseCookies = false
});

var app = builder.Build();

// Ensure the Member and Librarian roles exist before accepting requests.
await IdentityRoleSetup.InitializeAsync(app);

if (app.Environment.IsDevelopment())
{
   app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseRouting();

// Give the reader a JSON message when an unauthenticated request receives an empty 401.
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

var auth = app.MapGroup("/api/auth");
auth.MapIdentityApi<IdentityUser>();

// The React client sends an empty JSON object when signing out.
auth.MapPost("/logout", async (
   [FromBody] object request,
   SignInManager<IdentityUser> signInManager) =>
{
   await signInManager.SignOutAsync();
   return Results.Ok(new { message = "You have signed out successfully." });
})
.RequireAuthorization();

app.MapGet("/api/librarian/access", () =>
   Results.Ok(new { message = "Librarian access granted." }))
   .RequireAuthorization(policy => policy.RequireRole("Librarian"));

app.MapControllers();

app.Run();