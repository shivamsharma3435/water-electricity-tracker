using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using WaterElectricityTracker.Models;
using WaterElectricityTracker.ViewModels;

namespace WaterElectricityTracker.Controllers;

[Authorize]
public class ProfileController : Controller
{
    private readonly UserManager<IdentityUser> _users;
    private readonly SignInManager<IdentityUser> _signIn;

    public ProfileController(UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn)
    {
        _users = users;
        _signIn = signIn;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();

        var claims = await _users.GetClaimsAsync(user);
        return View(new ProfileViewModel
        {
            DisplayName = claims.FirstOrDefault(c => c.Type == AppClaims.DisplayName)?.Value ?? "",
            Email = user.Email
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileViewModel vm)
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();
        vm.Email = user.Email;

        if (!ModelState.IsValid) return View(vm);

        var claims = await _users.GetClaimsAsync(user);
        var existing = claims.FirstOrDefault(c => c.Type == AppClaims.DisplayName);
        var updated = new Claim(AppClaims.DisplayName, vm.DisplayName.Trim());

        var result = existing is null
            ? await _users.AddClaimAsync(user, updated)
            : await _users.ReplaceClaimAsync(user, existing, updated);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            return View(vm);
        }

        await _signIn.RefreshSignInAsync(user);   // so the new name shows up immediately

        TempData["Success"] = "Name saved.";
        return RedirectToAction(nameof(Index));
    }
}