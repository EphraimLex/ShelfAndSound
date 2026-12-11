using Microsoft.AspNetCore.Identity;

namespace ShelfAndSound.Api.Data;

public static class IdentityRoleSetup
{
   // Called at startup to create the roles and configure the development librarian.
   public static async Task InitializeAsync(WebApplication app)
   {
      // Startup runs outside an HTTP request, so create a scope for
      // the Identity services and their database context.
      using var scope = app.Services.CreateScope();

      var roleManager = scope.ServiceProvider
          .GetRequiredService<RoleManager<IdentityRole>>();

      foreach (var roleName in new[] { "Member", "Librarian" })
      {
         // Skip roles that were created during an earlier startup.
         if (await roleManager.RoleExistsAsync(roleName))
         {
            continue;
         }

         var result = await roleManager.CreateAsync(new IdentityRole(roleName));

         if (!result.Succeeded)
         {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException(
                $"Could not create role '{roleName}': {errors}");
         }
      }

      // The test librarian is configured only in the Development environment.
      if (!app.Environment.IsDevelopment())
      {
         return;
      }

      // Read the account ID you saved through Manage User Secrets.
      var librarianId = app.Configuration["DevelopmentAccounts:LibrarianUserId"];

      if (string.IsNullOrWhiteSpace(librarianId))
      {
         return;
      }

      // UserManager looks up accounts and manages their role assignments.
      var userManager = scope.ServiceProvider
          .GetRequiredService<UserManager<IdentityUser>>();

      var librarian = await userManager.FindByIdAsync(librarianId)
          ?? throw new InvalidOperationException(
              "The configured development librarian account could not be found.");

      // Skip the assignment if this account already has the Librarian role.
      if (await userManager.IsInRoleAsync(librarian, "Librarian"))
      {
         return;
      }

      // Add Librarian as a second role. The account keeps its Member role.
      var assignment = await userManager.AddToRoleAsync(librarian, "Librarian");

      if (!assignment.Succeeded)
      {
         var errors = string.Join(", ", assignment.Errors.Select(e => e.Description));
         throw new InvalidOperationException(
             $"Could not assign the Librarian role: {errors}");
      }
   }
}