using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public record CsvRowError(int Line, string Message);

public class CsvImportResult
{
    public int Imported { get; set; }
    public int SkippedDuplicates { get; set; }
    public List<CsvRowError> Errors { get; } = new();
    public List<MeterReading> AddedReadings { get; } = new();   // saved rows, used for anomaly and budget checks
    public bool Success => Errors.Count == 0;
}

public interface ICsvImportService
{
    Task<CsvImportResult> ImportAsync(int propertyId, Stream csvStream);
}