using Credible.Server.DataAccess.Entities;
using Credible.Shared;
using Microsoft.AspNetCore.Identity;

namespace Credible.Server.Authentication;

/// <summary>
/// Makes the user who signs in with the admin token an administrator.
/// </summary>
public partial class AdminUserService
{
    private readonly ILogger<AdminUserService> _logger;
    private readonly UserManager<UserEntity> _userManager;

    /// <summary>
    /// Creates the service.
    /// </summary>
    /// <param name="userManager">The user manager.</param>
    /// <param name="logger">The logger.</param>
    public AdminUserService(UserManager<UserEntity> userManager, ILogger<AdminUserService> logger)
    {
        _userManager = userManager;
        _logger = logger;
    }

    /// <summary>
    /// Finds the user with the email address, or creates one, and makes them an administrator. A created user has no
    /// password: they sign in with the admin token, and can then set a password, reset it or add an external login.
    /// </summary>
    /// <param name="email">The email address the admin token was used with.</param>
    /// <returns>The user, or the errors if the user couldn't be created.</returns>
    public async Task<(UserEntity? User, IdentityResult Result)> GetOrCreateAdminAsync(string email)
    {
        var user = await _userManager.FindByNameAsync(email);
        if (user == null)
        {
            user = new UserEntity
            {
                Email = email,
                UserName = email,
                EmailConfirmed = true,
                LockoutEnabled = false,
            };

            var createResult = await _userManager.CreateAsync(user);
            if (!createResult.Succeeded)
            {
                return (null, createResult);
            }

            LogAdminUserCreated(_logger, email);
        }

        await _userManager.SetLockoutEnabledAsync(user, false);

        if (!await _userManager.IsInRoleAsync(user, SharedGlobals.Roles.Admin))
        {
            var roleResult = await _userManager.AddToRoleAsync(user, SharedGlobals.Roles.Admin);
            if (!roleResult.Succeeded)
            {
                return (null, roleResult);
            }
        }

        return (user, IdentityResult.Success);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin user created for {Email}, without a password.")]
    private static partial void LogAdminUserCreated(ILogger logger, string email);
}
