using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;
using WaterElectricityTracker.ViewModels;

namespace WaterElectricityTracker.Controllers;

[Authorize]
public class TariffsController : Controller
{
    private readonly ApplicationDbContext _db;

    public TariffsController(ApplicationDbContext db) => _db = db;

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private Task<Tariff?> FindOwnedAsync(int id) =>
        _db.Tariffs.Include(t => t.Slabs).FirstOrDefaultAsync(t => t.Id == id && t.OwnerId == UserId);

    private static void PadRows(TariffFormViewModel vm)
    {
        if (vm.Slabs.Count > TariffFormViewModel.MaxSlabs)
            vm.Slabs = vm.Slabs.Take(TariffFormViewModel.MaxSlabs).ToList();
        while (vm.Slabs.Count < TariffFormViewModel.MaxSlabs)
            vm.Slabs.Add(new TariffSlabRow());
    }

    // Turns the filled-in rows into slabs: each slab starts where the previous one ended
    private List<TariffSlab> BuildSlabs(TariffFormViewModel vm)
    {
        var slabs = new List<TariffSlab>();
        var rows = vm.Slabs.Where(r => r.UpTo.HasValue || r.Price.HasValue).ToList();

        if (rows.Count == 0)
        {
            ModelState.AddModelError("", "Add at least one price slab.");
            return slabs;
        }

        decimal from = 0;
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var n = i + 1;
            var isLast = i == rows.Count - 1;

            if (!row.Price.HasValue)
                ModelState.AddModelError("", $"Slab {n}: enter a price.");

            if (isLast && row.UpTo.HasValue)
                ModelState.AddModelError("", "The last slab must have no upper limit: leave its \"Up to\" box blank.");
            else if (!isLast && !row.UpTo.HasValue)
                ModelState.AddModelError("", $"Slab {n}: enter an upper limit. Only the last slab can be open-ended.");
            else if (row.UpTo.HasValue && row.UpTo.Value <= from)
                ModelState.AddModelError("", $"Slab {n}: the upper limit must be greater than {from:0.####}.");

            slabs.Add(new TariffSlab { FromUnit = from, ToUnit = row.UpTo, PricePerUnit = row.Price ?? 0 });
            if (row.UpTo.HasValue) from = row.UpTo.Value;
        }

        return slabs;
    }

    // Returns the slabs to save, or null if anything is invalid
    private async Task<List<TariffSlab>?> ValidateAsync(TariffFormViewModel vm, int tariffId)
    {
        if (vm.EffectiveFrom.HasValue)
        {
            var date = vm.EffectiveFrom.Value.Date;
            var exists = await _db.Tariffs.AnyAsync(t =>
                t.OwnerId == UserId && t.Resource == vm.Resource &&
                t.EffectiveFrom == date && t.Id != tariffId);

            if (exists)
                ModelState.AddModelError(nameof(vm.EffectiveFrom),
                    "You already have a tariff for this resource starting on that date.");
        }

        var slabs = BuildSlabs(vm);
        return ModelState.IsValid ? slabs : null;
    }

    public async Task<IActionResult> Index()
    {
        var tariffs = await _db.Tariffs
            .Include(t => t.Slabs)
            .Where(t => t.OwnerId == UserId)
            .OrderBy(t => t.Resource)
            .ThenByDescending(t => t.EffectiveFrom)
            .ToListAsync();

        return View(tariffs);
    }

    public IActionResult Create()
    {
        var vm = new TariffFormViewModel { EffectiveFrom = DateTime.Today };
        PadRows(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TariffFormViewModel vm)
    {
        PadRows(vm);
        var slabs = await ValidateAsync(vm, 0);
        if (slabs is null) return View(vm);

        _db.Tariffs.Add(new Tariff
        {
            OwnerId = UserId,
            Resource = vm.Resource,
            EffectiveFrom = vm.EffectiveFrom!.Value.Date,
            Slabs = slabs
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = "Tariff added.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var tariff = await FindOwnedAsync(id);
        if (tariff is null) return NotFound();

        var vm = new TariffFormViewModel
        {
            Id = tariff.Id,
            Resource = tariff.Resource,
            EffectiveFrom = tariff.EffectiveFrom,
            Slabs = tariff.Slabs
                .OrderBy(s => s.FromUnit)
                .Select(s => new TariffSlabRow { UpTo = s.ToUnit, Price = s.PricePerUnit })
                .ToList()
        };
        PadRows(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, TariffFormViewModel vm)
    {
        if (id != vm.Id) return NotFound();

        var tariff = await FindOwnedAsync(id);
        if (tariff is null) return NotFound();

        vm.Resource = tariff.Resource;   // the resource can't be changed after creation
        PadRows(vm);

        var slabs = await ValidateAsync(vm, id);
        if (slabs is null) return View(vm);

        tariff.EffectiveFrom = vm.EffectiveFrom!.Value.Date;
        _db.TariffSlabs.RemoveRange(tariff.Slabs);
        tariff.Slabs = slabs;
        await _db.SaveChangesAsync();

        TempData["Success"] = "Tariff updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var tariff = await FindOwnedAsync(id);
        if (tariff is null) return NotFound();

        _db.Tariffs.Remove(tariff);   // slabs are deleted with it
        await _db.SaveChangesAsync();

        TempData["Success"] = "Tariff deleted.";
        return RedirectToAction(nameof(Index));
    }
}