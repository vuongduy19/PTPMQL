using System.Text;
using System.Text.Encodings.Web;
using DemoMVC.Configuration;
using DemoMVC.Models;
using DemoMVC.Models.ViewModels;
using DemoMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace DemoMVC.Controllers;

public sealed class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IEmailService _emailService;
    private readonly EmailSettings _emailSettings;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        RoleManager<IdentityRole> roleManager,
        IEmailService emailService,
        IOptions<EmailSettings> emailSettings,
        IHostEnvironment environment,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _roleManager = roleManager;
        _emailService = emailService;
        _emailSettings = emailSettings.Value;
        _environment = environment;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register()
    {
        return View();
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("account-email")]
    public async Task<IActionResult> Register(
        RegisterViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!await _roleManager.RoleExistsAsync(IdentityRoles.User))
        {
            ModelState.AddModelError(
                string.Empty,
                "The default user role is not available. Contact an administrator.");
            return View(model);
        }

        var normalizedUserName = model.UserName.Trim();
        var normalizedEmail = model.Email.Trim();
        if (await _userManager.FindByNameAsync(normalizedUserName) is not null)
        {
            ModelState.AddModelError(nameof(model.UserName), "This username is already in use.");
        }

        if (await _userManager.FindByEmailAsync(normalizedEmail) is not null)
        {
            ModelState.AddModelError(nameof(model.Email), "This email address is already in use.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = normalizedUserName,
            Email = normalizedEmail,
            FullName = model.FullName.Trim(),
            PhoneNumber = model.PhoneNumber?.Trim(),
            Address = model.Address?.Trim(),
            DateOfBirth = model.DateOfBirth,
            EmailConfirmed = false
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            AddIdentityErrors(createResult);
            return View(model);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, IdentityRoles.User);
        if (!roleResult.Succeeded)
        {
            AddIdentityErrors(roleResult);
            var deleteResult = await _userManager.DeleteAsync(user);
            if (!deleteResult.Succeeded)
            {
                AddIdentityErrors(deleteResult);
                _logger.LogCritical(
                    "Could not remove newly-created user {UserId} after role assignment failed.",
                    user.Id);
            }

            return View(model);
        }

        try
        {
            await SendConfirmationEmailAsync(user, cancellationToken);
            TempData["StatusMessage"] =
                "Your account was created. Check your email to confirm the address before signing in.";
            TempData["StatusIsError"] = false;
        }
        catch (Exception exception) when (
            exception is EmailDeliveryException or InvalidOperationException)
        {
            LogEmailFailure(exception);
            TempData["StatusMessage"] =
                "Your account was created, but the confirmation email could not be sent. Use the resend confirmation page.";
            TempData["StatusIsError"] = true;
        }

        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("account-login")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var identifier = model.UserNameOrEmail.Trim();
        var user = identifier.Contains('@')
            ? await _userManager.FindByEmailAsync(identifier)
            : await _userManager.FindByNameAsync(identifier);
        if (user is not null && !string.IsNullOrWhiteSpace(user.UserName))
        {
            var result = await _signInManager.PasswordSignInAsync(
                user.UserName,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                return await RedirectAfterLoginAsync(user, model.ReturnUrl);
            }
        }

        ModelState.AddModelError(
            string.Empty,
            "Sign-in failed. Check your credentials, email confirmation, and account status.");
        return View(model);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail(
        string? userId = null,
        string? code = null)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(code))
        {
            return View(new AccountStatusViewModel
            {
                Succeeded = false,
                Message = "The confirmation link is incomplete or invalid."
            });
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return View(new AccountStatusViewModel
            {
                Succeeded = false,
                Message = "This confirmation link is invalid or has expired."
            });
        }

        if (user.EmailConfirmed)
        {
            return View(new AccountStatusViewModel
            {
                Succeeded = true,
                Message = "This email address has already been confirmed."
            });
        }

        if (!TryDecodeToken(code, out var token))
        {
            return View(new AccountStatusViewModel
            {
                Succeeded = false,
                Message = "This confirmation link is invalid or has expired."
            });
        }

        var result = await _userManager.ConfirmEmailAsync(user, token);
        return View(new AccountStatusViewModel
        {
            Succeeded = result.Succeeded,
            Message = result.Succeeded
                ? "Your email address has been confirmed. You can now sign in."
                : "This confirmation link is invalid or has expired."
        });
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResendConfirmationEmail()
    {
        return View(new EmailAddressViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("account-email")]
    public async Task<IActionResult> ResendConfirmationEmail(
        EmailAddressViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is not null && !user.EmailConfirmed)
        {
            try
            {
                await SendConfirmationEmailAsync(user, cancellationToken);
            }
            catch (Exception exception) when (
                exception is EmailDeliveryException or InvalidOperationException)
            {
                LogEmailFailure(exception);
            }
        }

        TempData["StatusMessage"] =
            "If an unconfirmed account exists for that address, a confirmation email will be sent.";
        TempData["StatusIsError"] = false;
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPassword()
    {
        return View(new EmailAddressViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("account-email")]
    public async Task<IActionResult> ForgotPassword(
        EmailAddressViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is not null && user.EmailConfirmed && !string.IsNullOrWhiteSpace(user.Email))
        {
            try
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
                var resetUrl = BuildTrustedUrl(
                    nameof(ResetPassword),
                    new { email = user.Email, code = encodedToken });
                var safeUrl = HtmlEncoder.Default.Encode(resetUrl);

                await _emailService.SendHtmlEmailAsync(
                    user.Email,
                    "Reset your password",
                    $"<p>Use this link to reset your password:</p><p><a href=\"{safeUrl}\">Reset password</a></p>",
                    cancellationToken);
            }
            catch (Exception exception) when (
                exception is EmailDeliveryException or InvalidOperationException)
            {
                LogEmailFailure(exception);
            }
        }

        return RedirectToAction(nameof(ForgotPasswordConfirmation));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPasswordConfirmation()
    {
        return View();
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPassword(string? email, string? code)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code))
        {
            ModelState.AddModelError(string.Empty, "The reset link is incomplete or invalid.");
        }

        return View(new ResetPasswordViewModel
        {
            Email = email ?? string.Empty,
            Token = code ?? string.Empty
        });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is null || !TryDecodeToken(model.Token, out var token))
        {
            ModelState.AddModelError(
                string.Empty,
                "The reset link is invalid or has expired. Request a new one.");
            return View(model);
        }

        var result = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
        if (result.Succeeded)
        {
            return RedirectToAction(nameof(ResetPasswordConfirmation));
        }

        if (result.Errors.Any(error => error.Code == "InvalidToken"))
        {
            ModelState.AddModelError(
                string.Empty,
                "The reset link is invalid or has expired. Request a new one.");
        }
        else
        {
            AddIdentityErrors(result);
        }

        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPasswordConfirmation()
    {
        return View();
    }

    private async Task SendConfirmationEmailAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(user.Email))
        {
            throw new InvalidOperationException("The account has no email address.");
        }

        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var confirmationUrl = BuildTrustedUrl(
            nameof(ConfirmEmail),
            new { userId = user.Id, code = encodedToken });
        var safeUrl = HtmlEncoder.Default.Encode(confirmationUrl);

        await _emailService.SendHtmlEmailAsync(
            user.Email,
            "Confirm your email address",
            $"<p>Confirm your email address by selecting this link:</p><p><a href=\"{safeUrl}\">Confirm email</a></p>",
            cancellationToken);
    }

    private string BuildTrustedUrl(string action, object routeValues)
    {
        if (!Uri.TryCreate(
                _emailSettings.PublicBaseUrl,
                UriKind.Absolute,
                out var publicUri)
            || (publicUri.Scheme != Uri.UriSchemeHttps
                && !(_environment.IsDevelopment() && publicUri.IsLoopback))
            || !string.IsNullOrEmpty(publicUri.UserInfo)
            || !string.IsNullOrEmpty(publicUri.Query)
            || !string.IsNullOrEmpty(publicUri.Fragment)
            || publicUri.AbsolutePath != "/")
        {
            throw new InvalidOperationException(
                "Email:PublicBaseUrl must be a trusted HTTPS origin (localhost HTTP is allowed in Development).");
        }

        return Url.Action(
            action,
            "Account",
            routeValues,
            publicUri.Scheme,
            publicUri.Authority)
            ?? throw new InvalidOperationException("Could not create the account email link.");
    }

    private static bool TryDecodeToken(string encodedToken, out string token)
    {
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encodedToken));
            return true;
        }
        catch (FormatException)
        {
            token = string.Empty;
            return false;
        }
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }

    private async Task<IActionResult> RedirectAfterLoginAsync(
        ApplicationUser user,
        string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return await _userManager.IsInRoleAsync(user, IdentityRoles.Admin)
            ? RedirectToAction("Index", "AdminUsers")
            : RedirectToAction("Profile", "Profile");
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }

    private void LogEmailFailure(Exception exception)
    {
        _logger.LogError(
            "Account email operation failed ({ExceptionType}): {FailureMessage}",
            exception.GetType().Name,
            exception.Message);
    }
}
