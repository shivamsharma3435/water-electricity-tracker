// Services/ICostService.cs
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public record ResourceCostSummary(ResourceType Resource, decimal Units, decimal? Cost, DateTime? TariffEffectiveFrom);

public interface ICostService
{
    Task<List<ResourceCostSummary>> GetMonthlySummaryAsync(string ownerId, int propertyId, int year, int month);
}