using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;

var builder = WebApplication.CreateBuilder(args);

// Register the services needed by API controllers, including the catalogue controller.
builder.Services.AddControllers();

// Register the service that generates the OpenAPI description of the API.
builder.Services.AddOpenApi();

// Read DefaultConnection from configuration. Stop at startup if it is missing.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");

// Register the database context with dependency injection.
// When a controller or Identity needs this context, it receives an instance
// configured to use SQL Server with the connection string above.
builder.Services.AddDbContext<ShelfAndSoundDbContext>(options =>
    options.UseSqlServer(connectionString));

// Register Identity services for the built-in IdentityUser account type.
// Use the same database context for member accounts and catalogue books.
builder.Services.AddIdentityApiEndpoints<IdentityUser>(options =>
{
   // Reject registration if another account already uses this email address.
   options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<ShelfAndSoundDbContext>();

var app = builder.Build();

// Expose the OpenAPI document during development.
if (app.Environment.IsDevelopment())
{
   app.MapOpenApi();
}

app.UseHttpsRedirection();

// Authentication identifies the user from a valid login cookie or bearer token.
// Later code can access that user through HttpContext.User.
app.UseAuthentication();

// Authorization checks whether the user may access a protected endpoint.
// The catalogue remains public because its endpoint allows anonymous access.
app.UseAuthorization();

// Give Identity's built-in endpoints the shared prefix /api/auth.
// POST /api/auth/register creates a member account.
// POST /api/auth/login?useCookies=true signs the member in with a cookie.
app.MapGroup("/api/auth").MapIdentityApi<IdentityUser>();

// Map the routes declared on our own controllers, including the catalogue routes.
app.MapControllers();

// Start the web application and listen for requests.
app.Run();