using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ShelfAndSound.Api.Data;

public class MemberUserStore
    : UserStore<IdentityUser, IdentityRole, ShelfAndSoundDbContext>
{
   // Use the same database context for the user and the role assignment.
   public MemberUserStore(
       ShelfAndSoundDbContext context,
       IdentityErrorDescriber errorDescriber)
       : base(context, errorDescriber)
   {
   }

   // Identity calls this method when it saves a newly registered user.
   public override async Task<IdentityResult> CreateAsync(
       IdentityUser user,
       CancellationToken cancellationToken = default)
   {
      // Find the ID of the Member role created during application startup.
      var memberRoleId = await Context.Roles
          .Where(role => role.NormalizedName == "MEMBER")
          .Select(role => role.Id)
          .SingleAsync(cancellationToken);

      // Link the new user's ID to the Member role in AspNetUserRoles.
      // EF Core tracks this assignment until Identity saves the new user.
      Context.UserRoles.Add(new IdentityUserRole<string>
      {
         UserId = user.Id,
         RoleId = memberRoleId
      });

      // The standard Identity store saves the user and the pending
      // role assignment together in one database transaction.
      return await base.CreateAsync(user, cancellationToken);
   }
}