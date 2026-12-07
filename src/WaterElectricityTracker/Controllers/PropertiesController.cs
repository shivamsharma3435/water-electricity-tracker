// Controllers/PropertiesController.cs
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;
using WaterElectricityTracker.ViewModels;

namespace WaterElectricityTracker.Controllers;

[Authorize]
public class PropertiesController : Controller
{
	private readonly ApplicationDbContext _db;

	public PropertiesController(ApplicationDbContext db) => _db = db;

	private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

	// Every lookup goes through here, so a user can only ever load their own rows
	private Task<Property?> FindOwnedAsync(int id) =>
		_db.Properties.FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == UserId);

	private async Task<bool> NameTakenAsync(PropertyFormViewModel vm) =>
		await _db.Properties.AnyAsync(p =>
			p.OwnerId == UserId && p.Name == vm.Name && p.Id != vm.Id);

	private async Task ValidateAsync(PropertyFormViewModel vm)
	{
		if (!PropertyFormViewModel.Types.Contains(vm.Type))
			ModelState.AddModelError(nameof(vm.Type), "Choose Home, Shop or Office or others");

		if (await NameTakenAsync(vm))
			ModelState.AddModelError(nameof(vm.Name), "You already have a property with this name.");
	}

	public async Task<IActionResult> Index()
	{
		var items = await _db.Properties
			.Where(p => p.OwnerId == UserId)
			.OrderBy(p => p.Name)
			.Select(p => new PropertyListItemViewModel
			{
				Id = p.Id,
				Name = p.Name,
				Type = p.Type,
				ReadingCount = p.Readings.Count
			})
			.ToListAsync();

		return View(items);
	}

	public IActionResult Create() => View(new PropertyFormViewModel());

	[HttpPost, ValidateAntiForgeryToken]
	public async Task<IActionResult> Create(PropertyFormViewModel vm)
	{
		await ValidateAsync(vm);
		if (!ModelState.IsValid) return View(vm);

		_db.Properties.Add(new Property
		{
			Name = vm.Name.Trim(),
			Type = vm.Type,
			OwnerId = UserId
		});
		await _db.SaveChangesAsync();

		TempData["Success"] = $"Property \"{vm.Name}\" added.";
		return RedirectToAction(nameof(Index));
	}

	public async Task<IActionResult> Edit(int id)
	{
		var property = await FindOwnedAsync(id);
		if (property is null) return NotFound();

		return View(new PropertyFormViewModel
		{
			Id = property.Id,
			Name = property.Name,
			Type = property.Type
		});
	}

	[HttpPost, ValidateAntiForgeryToken]
	public async Task<IActionResult> Edit(int id, PropertyFormViewModel vm)
	{
		if (id != vm.Id) return NotFound();

		var property = await FindOwnedAsync(id);
		if (property is null) return NotFound();

		await ValidateAsync(vm);
		if (!ModelState.IsValid) return View(vm);

		property.Name = vm.Name.Trim();
		property.Type = vm.Type;
		await _db.SaveChangesAsync();

		TempData["Success"] = "Property updated.";
		return RedirectToAction(nameof(Index));
	}

	public async Task<IActionResult> Delete(int id)
	{
		var property = await FindOwnedAsync(id);
		if (property is null) return NotFound();
		return View(property);
	}

	[HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
	public async Task<IActionResult> DeleteConfirmed(int id)
	{
		var property = await FindOwnedAsync(id);
		if (property is null) return NotFound();

		_db.Properties.Remove(property);   // cascades to readings, budgets, alerts
		await _db.SaveChangesAsync();

		TempData["Success"] = "Property deleted.";
		return RedirectToAction(nameof(Index));
	}
}