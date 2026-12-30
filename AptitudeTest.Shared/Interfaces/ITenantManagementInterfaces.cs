using AptitudeTest.Shared.DTOs;
using System.Threading.Tasks;

namespace AptitudeTest.Shared.Interfaces
{
    public sealed record TenantInfoSnapshot(
        Guid Id,
        string Slug,
        string? LegacyAlias,
        string Name,
        bool IsActive,
        bool UseSharedQuestionBank,
        int? MaxUsers,
        int StorageQuotaMb,
        long StorageUsedBytes);

    public interface ITenantLookupService
    {
        Task<TenantInfoSnapshot?> ResolveTenantAsync(string slugOrAlias);
        void InvalidateCache(string? slug = null, string? legacyAlias = null);
    }

    public interface ISuperAdminService
    {
        Task<PlatformOverviewDto> GetPlatformOverviewAsync();
        Task<TenantSummaryDto> CreateTenantAsync(CreateTenantRequestDto request);
        Task<string> AddTenantAdminAsync(string slug, AddTenantAdminRequestDto request);
    }
}
