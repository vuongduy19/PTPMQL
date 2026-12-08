using System.Data;
using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

[Authorize(Policy = "AdminOnly")]
public sealed class AdminUsersController : Controller
{
    private const int PageSize = 25;

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<AdminUsersController> _logger;

    public AdminUsersController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ApplicationDbContext dbContext,
        ILogger<AdminUsersController> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _dbContext = dbContext;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        search = search?.Trim();
        if (page < 1 || search is { Length: > 256 })
        {
            return BadRequest();
        }

        var searchTerm = search ?? string.Empty;
        var usersQuery = _userManager.Users.AsNoTracking();
        if (searchTerm.Length > 0)
        {
            usersQuery = usersQuery.Where(user =>
                (user.UserName != null && user.UserName.Contains(searchTerm))
                || (user.Email != null && user.Email.Contains(searchTerm)));
        }

        var totalCount = await usersQuery.CountAsync();
        var pageCount = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
        page = Math.Min(page, pageCount);

        var users = await usersQuery
            .OrderBy(user => user.UserName)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .Select(user => new AdminUserListItemViewModel
            {
                Id = user.Id,
                UserName = user.UserName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                EmailConfirmed = user.EmailConfirmed,
                IsLockedOut = user.LockoutEnabled
                    && user.LockoutEnd.HasValue
                    && user.LockoutEnd.Value > DateTimeOffset.UtcNow
            })
            .ToListAsync();

        foreach (var user in users)
        {
            var applicationUser = await _userManager.FindByIdAsync(user.Id);
            if (applicationUser is not null)
            {
                user.Roles = (await _userManager.GetRolesAsync(applicationUser)).ToArray();
            }
        }

        return View("~/Views/Admin/Users/Index.cshtml", new AdminUserIndexViewModel
        {
            Search = searchTerm.Length > 0 ? searchTerm : null,
            Page = page,
            PageCount = pageCount,
            Users = users
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var existingRoles = await _roleManager.Roles
            .Select(role => role.Name)
            .ToArrayAsync();

        return View("~/Views/Admin/Users/Details.cshtml", new AdminUserDetailsViewModel
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            FullName = user.FullName,
            PhoneNumber = user.PhoneNumber,
            Address = user.Address,
            DateOfBirth = user.DateOfBirth,
            EmailConfirmed = user.EmailConfirmed,
            IsLockedOut = await _userManager.IsLockedOutAsync(user),
            LockoutEnd = user.LockoutEnd,
            Roles = (await _userManager.GetRolesAsync(user)).ToArray(),
            AvailableRoles = IdentityRoles.All
                .Where(role => existingRoles.Contains(role, StringComparer.Ordinal))
                .ToArray()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LockUser(string id)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable);

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            SetMessage("This account is already locked.", isError: false);
            return RedirectToAction(nameof(Details), new { id });
        }

        if (await _userManager.IsInRoleAsync(user, IdentityRoles.Admin)
            && await IsLastAvailableAdminAsync(user))
        {
            SetMessage("The last available administrator cannot be locked.", isError: true);
            return RedirectToAction(nameof(Details), new { id });
        }

        var enableLockout = await _userManager.SetLockoutEnabledAsync(user, true);
        if (!enableLockout.Succeeded)
        {
            SetIdentityErrors(enableLockout);
            return RedirectToAction(nameof(Details), new { id });
        }

        var lockoutResult = await _userManager.SetLockoutEndDateAsync(
            user,
            DateTimeOffset.UtcNow.AddYears(100));
        if (!lockoutResult.Succeeded)
        {
            SetIdentityErrors(lockoutResult);
            return RedirectToAction(nameof(Details), new { id });
        }

        var stampResult = await _userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
        {
            _logger.LogError("Could not update the security stamp after locking user {UserId}.", id);
            SetMessage("The account was not locked because its sign-in sessions could not be invalidated.", isError: true);
            return RedirectToAction(nameof(Details), new { id });
        }

        await transaction.CommitAsync();
        SetMessage("The account has been locked.", isError: false);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnlockUser(string id)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable);

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var lockoutResult = await _userManager.SetLockoutEndDateAsync(user, null);
        if (!lockoutResult.Succeeded)
        {
            SetIdentityErrors(lockoutResult);
            return RedirectToAction(nameof(Details), new { id });
        }

        var stampResult = await _userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
        {
            _logger.LogError("Could not update the security stamp after unlocking user {UserId}.", id);
            SetMessage("The account was not unlocked because its sign-in sessions could not be refreshed.", isError: true);
            return RedirectToAction(nameof(Details), new { id });
        }

        await transaction.CommitAsync();
        SetMessage("The account has been unlocked.", isError: false);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddRole(string id, string roleName)
    {
        if (!IdentityRoles.All.Contains(roleName, StringComparer.Ordinal))
        {
            return BadRequest();
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable);

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        if (!await _roleManager.RoleExistsAsync(roleName))
        {
            SetMessage("The requested role does not exist.", isError: true);
            return RedirectToAction(nameof(Details), new { id });
        }

        if (await _userManager.IsInRoleAsync(user, roleName))
        {
            SetMessage("The account already has this role.", isError: false);
            return RedirectToAction(nameof(Details), new { id });
        }

        var result = await _userManager.AddToRoleAsync(user, roleName);
        if (!result.Succeeded)
        {
            SetIdentityErrors(result);
            return RedirectToAction(nameof(Details), new { id });
        }

        if (!await UpdateSecurityStampAsync(user))
        {
            return RedirectToAction(nameof(Details), new { id });
        }

        await transaction.CommitAsync();
        SetMessage("The role has been assigned.", isError: false);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveRole(string id, string roleName)
    {
        if (!IdentityRoles.All.Contains(roleName, StringComparer.Ordinal))
        {
            return BadRequest();
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable);

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        if (!await _userManager.IsInRoleAsync(user, roleName))
        {
            SetMessage("The account does not have this role.", isError: false);
            return RedirectToAction(nameof(Details), new { id });
        }

        if (roleName == IdentityRoles.Admin
            && await IsLastAvailableAdminAsync(user))
        {
            SetMessage("The last available administrator cannot lose the Admin role.", isError: true);
            return RedirectToAction(nameof(Details), new { id });
        }

        var result = await _userManager.RemoveFromRoleAsync(user, roleName);
        if (!result.Succeeded)
        {
            SetIdentityErrors(result);
            return RedirectToAction(nameof(Details), new { id });
        }

        if (!await UpdateSecurityStampAsync(user))
        {
            return RedirectToAction(nameof(Details), new { id });
        }

        await transaction.CommitAsync();
        SetMessage("The role has been removed.", isError: false);
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<bool> IsLastAvailableAdminAsync(ApplicationUser target)
    {
        var administrators = await _userManager.GetUsersInRoleAsync(IdentityRoles.Admin);
        foreach (var administrator in administrators)
        {
            if (administrator.Id != target.Id
                && administrator.EmailConfirmed
                && !await _userManager.IsLockedOutAsync(administrator))
            {
                return false;
            }
        }

        return true;
    }

    private async Task<bool> UpdateSecurityStampAsync(ApplicationUser user)
    {
        var result = await _userManager.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
        {
            _logger.LogError("Could not update the security stamp for user {UserId}.", user.Id);
            SetMessage(
                "The role change was not completed because existing sign-in sessions could not be invalidated.",
                isError: true);
            return false;
        }

        return true;
    }

    private void SetIdentityErrors(IdentityResult result)
    {
        SetMessage(
            string.Join("; ", result.Errors.Select(error => error.Description)),
            isError: true);
    }

    private void SetMessage(string message, bool isError)
    {
        TempData["AdminMessage"] = message;
        TempData["AdminMessageIsError"] = isError;
    }
}
