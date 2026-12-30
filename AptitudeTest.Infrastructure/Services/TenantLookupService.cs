using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Shared.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Services
{
    public class TenantLookupService : ITenantLookupService
    {
        private readonly AptitudeTestDbContext _context;
        private readonly IMemoryCache _cache;

        public TenantLookupService(AptitudeTestDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        private static string GetCacheKey(string key) => $"tenant_snap:{key.Trim().ToLowerInvariant()}";

        public async Task<TenantInfoSnapshot?> ResolveTenantAsync(string slugOrAlias)
        {
            if (string.IsNullOrWhiteSpace(slugOrAlias))
                return null;

            var trimmed = slugOrAlias.Trim();
            var normalizedSlug = trimmed.ToLowerInvariant();
            var cacheKey = GetCacheKey(trimmed);

            if (_cache.TryGetValue(cacheKey, out TenantInfoSnapshot? cached))
            {
                return cached;
            }

            var entity = await _context.Tenants
                .AsNoTracking()
                .FirstOrDefaultAsync(t =>
                    t.Slug == normalizedSlug ||
                    (t.LegacyAlias != null && t.LegacyAlias == trimmed));

            if (entity == null)
                return null;

            var snapshot = new TenantInfoSnapshot(
                entity.Id,
                entity.Slug,
                entity.LegacyAlias,
                entity.Name,
                entity.IsActive,
                entity.UseSharedQuestionBank,
                entity.MaxUsers,
                entity.StorageQuotaMb,
                entity.StorageUsedBytes);

            var options = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromSeconds(15));

            _cache.Set(GetCacheKey(entity.Slug), snapshot, options);
            if (!string.IsNullOrWhiteSpace(entity.LegacyAlias))
            {
                _cache.Set(GetCacheKey(entity.LegacyAlias), snapshot, options);
            }

            return snapshot;
        }

        public void InvalidateCache(string? slug = null, string? legacyAlias = null)
        {
            if (!string.IsNullOrWhiteSpace(slug))
            {
                _cache.Remove(GetCacheKey(slug));
            }
            if (!string.IsNullOrWhiteSpace(legacyAlias))
            {
                _cache.Remove(GetCacheKey(legacyAlias));
            }
        }
    }
}
