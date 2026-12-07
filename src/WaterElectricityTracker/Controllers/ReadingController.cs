using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;
using WaterElectricityTracker.Services;
using WaterElectricityTracker.ViewModels;

namespace WaterElectricityTracker.Controllers;

[Authorize]
public class ReadingsController : Controller
{
    private const int PageSize = 25;
    private const long MaxUploadBytes = 2 * 1024 * 1024;

    private readonly ApplicationDbContext _db;
    private readonly ICsvImportService _importer;
    private readonly ICostService _costs;
    private readonly IAnomalyDetector _anomalies;
    private readonly IBudgetService _budgets;

    public ReadingsController(ApplicationDbContext db, ICsvImportService importer, ICostService costs,
        IAnomalyDetector anomalies, IBudgetService budgets)
    {
        _db = db;
        _importer = importer;
        _costs = costs;
        _anomalies = anomalies;
        _budgets = budgets;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // Every action starts from the owner-checked property
    private Task<Property?> FindOwnedPropertyAsync(int propertyId) =>
        _db.Properties.FirstOrDefaultAsync(p => p.Id == propertyId && p.OwnerId == UserId);

    // Runs after new readings are saved: unusual-reading alerts and budget alerts
    private async Task RunChecksAsync(int propertyId, IReadOnlyCollection<MeterReading> added)
    {
        await _anomalies.DetectAsync(propertyId, added);
        await _budgets.CheckAsync(UserId, propertyId);
    }

    public async Task<IActionResult> Index(int propertyId, ResourceType? resource, int page = 1, string? month = null)
    {
        var property = await FindOwnedPropertyAsync(propertyId);
        if (property is null) return NotFound();

        var monthStart = DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed)
            ? parsed
            : new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

        var query = _db.MeterReadings.Where(r => r.PropertyId == propertyId);
        if (resource.HasValue) query = query.Where(r => r.Resource == resource.Value);

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var items = await query
            .OrderByDescending(r => r.RecordedAt)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        var summary = await _costs.GetMonthlySummaryAsync(UserId, propertyId, monthStart.Year, monthStart.Month);

        return View(new ReadingListViewModel
        {
            PropertyId = propertyId,
            PropertyName = property.Name,
            Filter = resource,
            Items = items,
            Page = page,
            TotalPages = totalPages,
            TotalCount = total,
            Month = monthStart,
            CostSummary = summary
        });
    }

    public async Task<IActionResult> Create(int propertyId)
    {
        var property = await FindOwnedPropertyAsync(propertyId);
        if (property is null) return NotFound();

        return View(new ReadingFormViewModel
        {
            PropertyId = propertyId,
            PropertyName = property.Name,
            RecordedAt = DateTime.Now.AddSeconds(-DateTime.Now.Second).AddMilliseconds(-DateTime.Now.Millisecond)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ReadingFormViewModel vm)
    {
        var property = await FindOwnedPropertyAsync(vm.PropertyId);
        if (property is null) return NotFound();
        vm.PropertyName = property.Name;

        if (vm.RecordedAt > DateTime.Now)
            ModelState.AddModelError(nameof(vm.RecordedAt), "The date and time can't be in the future.");

        if (vm.RecordedAt.HasValue && await _db.MeterReadings.AnyAsync(r =>
                r.PropertyId == vm.PropertyId && r.Resource == vm.Resource && r.RecordedAt == vm.RecordedAt))
        {
            ModelState.AddModelError(nameof(vm.RecordedAt),
                $"There is already a {vm.Resource} reading at this exact time.");
        }

        if (!ModelState.IsValid) return View(vm);

        var reading = new MeterReading
        {
            PropertyId = vm.PropertyId,
            Resource = vm.Resource,
            Consumption = vm.Value!.Value,   // already in L or kWh
            RecordedAt = vm.RecordedAt!.Value,
            Notes = string.IsNullOrWhiteSpace(vm.Notes) ? null : vm.Notes.Trim()
        };
        _db.MeterReadings.Add(reading);
        await _db.SaveChangesAsync();

        await RunChecksAsync(vm.PropertyId, new[] { reading });

        TempData["Success"] = "Reading added.";
        return RedirectToAction(nameof(Index), new { propertyId = vm.PropertyId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var reading = await _db.MeterReadings
            .Include(r => r.Property)
            .FirstOrDefaultAsync(r => r.Id == id && r.Property.OwnerId == UserId);
        if (reading is null) return NotFound();

        var propertyId = reading.PropertyId;
        _db.MeterReadings.Remove(reading);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Reading deleted.";
        return RedirectToAction(nameof(Index), new { propertyId });
    }

    public async Task<IActionResult> Import(int propertyId)
    {
        var property = await FindOwnedPropertyAsync(propertyId);
        if (property is null) return NotFound();

        return View(new ReadingImportViewModel { PropertyId = propertyId, PropertyName = property.Name });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Import(int propertyId, IFormFile? file)
    {
        var property = await FindOwnedPropertyAsync(propertyId);
        if (property is null) return NotFound();

        var vm = new ReadingImportViewModel { PropertyId = propertyId, PropertyName = property.Name };

        if (file is null || file.Length == 0)
            ModelState.AddModelError("", "Choose a CSV file to upload.");
        else if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            ModelState.AddModelError("", "Only .csv files are accepted.");
        else if (file.Length > MaxUploadBytes)
            ModelState.AddModelError("", "The file is larger than 2 MB.");

        if (!ModelState.IsValid) return View(vm);

        await using var stream = file!.OpenReadStream();
        vm.Result = await _importer.ImportAsync(propertyId, stream);

        if (vm.Result.Success)
        {
            if (vm.Result.AddedReadings.Count > 0)
                await RunChecksAsync(propertyId, vm.Result.AddedReadings);

            TempData["Success"] = $"Imported {vm.Result.Imported} reading(s)" +
                (vm.Result.SkippedDuplicates > 0 ? $", skipped {vm.Result.SkippedDuplicates} duplicate(s)." : ".");
            return RedirectToAction(nameof(Index), new { propertyId });
        }

        return View(vm);
    }

    public IActionResult Template()
    {
        const string csv =
            "date,resource,value,unit,notes\r\n" +
            "2026-11-01 08:00,Electricity,3.2,kWh,Morning\r\n" +
            "2026-11-01 18:00,Water,450,L,Evening use\r\n";
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", "readings-template.csv");
    }
}