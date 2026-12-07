// Services/CsvImportService.cs
using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public class CsvImportService : ICsvImportService
{
    private const int MaxRows = 10_000;
    private const decimal MaxValue = 1_000_000m;

    private static readonly string[] DateFormats =
    {
        "yyyy-MM-dd", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss",
        "dd/MM/yyyy", "dd/MM/yyyy HH:mm"
    };

    private readonly ApplicationDbContext _db;

    public CsvImportService(ApplicationDbContext db) => _db = db;

    public async Task<CsvImportResult> ImportAsync(int propertyId, Stream csvStream)
    {
        var result = new CsvImportResult();
        var parsed = new List<MeterReading>();
        var seen = new HashSet<(ResourceType, DateTime)>();

        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            IgnoreBlankLines = true,
            TrimOptions = TrimOptions.Trim,
            MissingFieldFound = null,
            PrepareHeaderForMatch = args => args.Header.Trim().ToLowerInvariant()
        };

        using var reader = new StreamReader(csvStream);
        using var csv = new CsvReader(reader, config);

        try
        {
            if (!await csv.ReadAsync() || !csv.ReadHeader())
            {
                result.Errors.Add(new CsvRowError(1, "The file is empty."));
                return result;
            }

            var headers = csv.HeaderRecord!.Select(h => h.Trim().ToLowerInvariant()).ToHashSet();
            foreach (var required in new[] { "date", "resource", "value" })
            {
                if (!headers.Contains(required))
                    result.Errors.Add(new CsvRowError(1, $"Missing required column \"{required}\"."));
            }
            if (!result.Success) return result;

            var rowCount = 0;
            while (await csv.ReadAsync())
            {
                var line = csv.Parser.Row;   // 1-based, header is line 1

                if (++rowCount > MaxRows)
                {
                    result.Errors.Add(new CsvRowError(line, $"Too many rows (limit is {MaxRows:N0})."));
                    break;
                }

                csv.TryGetField<string>("date", out var dateText);
                csv.TryGetField<string>("resource", out var resourceText);
                csv.TryGetField<string>("value", out var valueText);
                csv.TryGetField<string>("unit", out var unitText);
                csv.TryGetField<string>("notes", out var notes);

                var rowErrors = new List<string>();

                if (!DateTime.TryParseExact(dateText, DateFormats, CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var recordedAt))
                    rowErrors.Add($"Date \"{dateText}\" isn't valid (use yyyy-MM-dd, yyyy-MM-dd HH:mm or dd/MM/yyyy).");
                else if (recordedAt > DateTime.Now)
                    rowErrors.Add("Date is in the future.");

                var resourceOk = Enum.TryParse<ResourceType>(resourceText, true, out var resource)
                                 && Enum.IsDefined(resource);
                if (!resourceOk)
                    rowErrors.Add($"Resource \"{resourceText}\" must be Water or Electricity.");

                decimal consumption = 0;
                if (!decimal.TryParse(valueText, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture, out var value))
                    rowErrors.Add($"Value \"{valueText}\" isn't a number.");
                else if (value <= 0 || value > MaxValue)
                    rowErrors.Add($"Value must be greater than 0 and at most {MaxValue:N0}.");
                else if (resourceOk && !UnitConverter.TryToStandard(resource, unitText, value, out consumption))
                    rowErrors.Add($"Unit \"{unitText}\" isn't valid for {resource} " +
                                  (resource == ResourceType.Water ? "(use L)." : "(use kWh)."));

                if (notes is { Length: > 500 })
                    rowErrors.Add("Notes are longer than 500 characters.");

                if (rowErrors.Count == 0 && !seen.Add((resource, recordedAt)))
                    rowErrors.Add($"Duplicate of an earlier row (same resource and date/time).");

                if (rowErrors.Count > 0)
                {
                    foreach (var message in rowErrors)
                        result.Errors.Add(new CsvRowError(line, message));
                    continue;
                }

                parsed.Add(new MeterReading
                {
                    PropertyId = propertyId,
                    Resource = resource,
                    Consumption = consumption,
                    RecordedAt = recordedAt,
                    Notes = string.IsNullOrWhiteSpace(notes) ? null : notes
                });
            }
        }
        catch (CsvHelperException ex)
        {
            result.Errors.Add(new CsvRowError(csv.Parser.Row, "Malformed CSV: " + ex.Message.Split('\n')[0]));
        }

        if (!result.Success) return result;

        if (parsed.Count == 0)
        {
            result.Errors.Add(new CsvRowError(1, "The file has a header but no data rows."));
            return result;
        }

        // Skip rows that already exist for this property
        var min = parsed.Min(r => r.RecordedAt);
        var max = parsed.Max(r => r.RecordedAt);
        var existing = await _db.MeterReadings
            .Where(r => r.PropertyId == propertyId && r.RecordedAt >= min && r.RecordedAt <= max)
            .Select(r => new { r.Resource, r.RecordedAt })
            .ToListAsync();
        var existingKeys = existing.Select(e => (e.Resource, e.RecordedAt)).ToHashSet();

        var toAdd = parsed.Where(r => !existingKeys.Contains((r.Resource, r.RecordedAt))).ToList();
        result.SkippedDuplicates = parsed.Count - toAdd.Count;

        _db.MeterReadings.AddRange(toAdd);
        await _db.SaveChangesAsync();
        result.Imported = toAdd.Count;
        result.AddedReadings.AddRange(toAdd);

        // Step 6 will hook anomaly detection in here, after the save

        return result;
    }
}