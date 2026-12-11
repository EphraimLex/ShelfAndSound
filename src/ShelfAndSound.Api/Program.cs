using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Data.BookContent;
using ShelfAndSound.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Register the services needed by the catalogue and loan controllers.
builder.Services.AddControllers();

// Generate the OpenAPI description of the API.
builder.Services.AddOpenApi();

// Read DefaultConnection from configuration. Stop at startup if it is missing.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");

// Use SQL Server for catalogue books, chapters, member accounts, and loans.
builder.Services.AddDbContext<ShelfAndSoundDbContext>(options =>
    options.UseSqlServer(connectionString));

// Register Identity and require each account to have a unique email address.
builder.Services.AddIdentityApiEndpoints<IdentityUser>(options =>
{
   options.User.RequireUniqueEmail = true;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ShelfAndSoundDbContext>()
// Use our store when Identity creates a new account.
.AddUserStore<MemberUserStore>();

// Supply the clock that LoanService uses for borrowing and due dates.
builder.Services.AddSingleton(TimeProvider.System);

// Give each request its own loan service and scoped database context.
builder.Services.AddScoped<ILoanService, LoanService>();

var app = builder.Build();

// Create any missing Member or Librarian role before accepting requests.
await IdentityRoleSetup.InitializeAsync(app);

if (app.Environment.IsDevelopment())
{
   // Create a scope for database work during startup.
   using var scope = app.Services.CreateScope();
   var db = scope.ServiceProvider.GetRequiredService<ShelfAndSoundDbContext>();

   // Add any missing sample chapters for The Harbour.
   await HarbourChapterSeed.InitializeAsync(db);

   app.MapOpenApi();
}

app.UseHttpsRedirection();

// Authorization can produce an empty 401 before a chapter action runs.
// Add a readable message for the two chapter endpoints.
app.UseStatusCodePages(async statusContext =>
{
   var context = statusContext.HttpContext;

   if (context.Response.StatusCode != StatusCodes.Status401Unauthorized)
   {
      return;
   }

   var controller = context.Request.RouteValues["controller"]?.ToString();
   var action = context.Request.RouteValues["action"]?.ToString();

   if (controller == "Loans" && action is "GetChapters" or "GetChapter")
   {
      var message = action == "GetChapters"
         ? "Please sign in to view the chapters in this book."
         : "Please sign in to read this chapter.";

      await context.Response.WriteAsJsonAsync(new
      {
         code = "sign_in_required",
         message
      });
   }
});

// Identify the signed-in user before checking access to protected endpoints.
app.UseAuthentication();
app.UseAuthorization();

// Give the built-in Identity endpoints and our sign-out endpoint a shared prefix.
var auth = app.MapGroup("/api/auth");

// Includes POST /api/auth/register and POST /api/auth/login?useCookies=true.
auth.MapIdentityApi<IdentityUser>();

// POST /api/auth/logout
// React sends an empty JSON object. The API expires the sign-in cookie
// and returns a confirmation that React can display.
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

// Only a signed-in user with the Librarian role can access this endpoint.
app.MapGet("/api/librarian/access", () =>
    Results.Ok(new { message = "Librarian access granted." }))
    .RequireAuthorization(policy => policy.RequireRole("Librarian"));

// Map the routes declared on our controllers, including /api/books and /api/me/loans.
app.MapControllers();

app.Run();