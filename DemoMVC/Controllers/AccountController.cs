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

[AllowAnonymous]
public sealed class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailService _emailService;
    private readonly EmailSettings _emailSettings;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailService emailService,
        IOptions<EmailSettings> emailSettings,
        IHostEnvironment environment,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailService = emailService;
        _emailSettings = emailSettings.Value;
        _environment = environment;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Register()
    {
        return View();
    }

    [HttpPost]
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

        var user = new ApplicationUser
        {
            UserName = model.UserName.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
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
    public IActionResult Login(string? returnUrl = null)
    {
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var userName = model.UserName;
        if (model.UserName.Contains('@'))
        {
            var user = await _userManager.FindByEmailAsync(model.UserName.Trim());
            userName = user?.UserName ?? model.UserName;
        }

        var result = await _signInManager.PasswordSignInAsync(
            userName,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            return RedirectToLocal(model.ReturnUrl);
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "This account is temporarily locked. Try again later.");
        }
        else if (result.IsNotAllowed)
        {
            ModelState.AddModelError(
                string.Empty,
                "Confirm your email before signing in. If needed, request a new confirmation email.");
        }
        else
        {
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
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
    public IActionResult ResendConfirmationEmail()
    {
        return View(new EmailAddressViewModel());
    }

    [HttpPost]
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
    public IActionResult ForgotPassword()
    {
        return View(new EmailAddressViewModel());
    }

    [HttpPost]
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
    public IActionResult ForgotPasswordConfirmation()
    {
        return View();
    }

    [HttpGet]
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

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl)
            : RedirectToAction("Index", "Home");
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
