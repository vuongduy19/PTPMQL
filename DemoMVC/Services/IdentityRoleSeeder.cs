using DemoMVC.Models;
using Microsoft.AspNetCore.Identity;

namespace DemoMVC.Services;

public sealed class IdentityRoleSeeder
{
    private readonly RoleManager<IdentityRole> _roleManager;

    public IdentityRoleSeeder(RoleManager<IdentityRole> roleManager)
    {
        _roleManager = roleManager;
    }

    public async Task SeedAsync()
    {
        foreach (var roleName in IdentityRoles.All)
        {
            if (await _roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var result = await _roleManager.CreateAsync(new IdentityRole(roleName));
            if (!result.Succeeded
                && !await _roleManager.RoleExistsAsync(roleName))
            {
                var errors = string.Join(
                    "; ",
                    result.Errors.Select(error => $"{error.Code}: {error.Description}"));
                throw new InvalidOperationException(
                    $"Could not create the required '{roleName}' role. {errors}");
            }
        }
    }
}
