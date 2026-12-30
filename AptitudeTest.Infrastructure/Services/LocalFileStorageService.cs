using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Services
{
    public class LocalFileStorageService : IFileStorageService
    {
        private readonly string _uploadRootPath;
        private readonly ITenantService _tenantService;
        private readonly AptitudeTestDbContext _context;

        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".webp", ".gif"
        };

        public LocalFileStorageService(
            IConfiguration configuration,
            ITenantService tenantService,
            AptitudeTestDbContext context)
        {
            var configured = configuration["Storage:UploadRootPath"];
            _uploadRootPath = !string.IsNullOrWhiteSpace(configured)
                ? configured
                : Path.Combine(AppContext.BaseDirectory, "Uploads");
            _tenantService = tenantService;
            _context = context;
        }

        public async Task<string> SaveImageAsync(Stream fileStream, string fileName, string contentType)
        {
            if (fileStream == null)
                throw new ArgumentException("File stream is empty.");

            var ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
            if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
                throw new ArgumentException("Unsupported file type. Allowed formats: PNG, JPG, JPEG, WEBP, GIF.");

            if (!string.IsNullOrEmpty(contentType) && !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Invalid content type. Only image uploads are permitted.");

            string tenantFolder;
            if (_tenantService.Mode == TenantResolutionMode.PlatformBypass)
            {
                tenantFolder = "global";
            }
            else if (_tenantService.Mode == TenantResolutionMode.Scoped)
            {
                tenantFolder = _tenantService.GetRequiredTenantId().Trim().ToLowerInvariant();
            }
            else
            {
                throw new UnauthorizedAccessException("An active tenant or platform administrator session is required to upload Question Bank images.");
            }

            await using var buffer = new MemoryStream();
            await fileStream.CopyToAsync(buffer);
            long byteCount = buffer.Length;
            if (byteCount <= 0)
                throw new ArgumentException("Uploaded image file is empty.");

            var now = DateTime.UtcNow;
            var yearMonthSubPath = Path.Combine("tenants", tenantFolder, "images", now.ToString("yyyy"), now.ToString("MM"));
            var targetDir = Path.Combine(_uploadRootPath, yearMonthSubPath);
            Directory.CreateDirectory(targetDir);

            var uniqueName = $"{Guid.NewGuid():N}{ext}";
            var fullFilePath = Path.Combine(targetDir, uniqueName);

            buffer.Position = 0;
            await using (var output = new FileStream(fullFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await buffer.CopyToAsync(output);
            }

            return $"/uploads/tenants/{tenantFolder}/images/{now:yyyy}/{now:MM}/{uniqueName}";
        }

        public async Task DeleteImageIfLocalAsync(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl)) return;

            var canonical = MediaUrlService.ExtractCanonicalStoragePath(imageUrl);
            if (!canonical.StartsWith("/uploads/tenants/", StringComparison.OrdinalIgnoreCase))
                return;

            try
            {
                var remainder = canonical.Substring("/uploads/tenants/".Length);
                int slashIdx = remainder.IndexOf('/');
                if (slashIdx <= 0) return;

                var folderTenant = remainder.Substring(0, slashIdx);
                bool canDelete = _tenantService.Mode == TenantResolutionMode.PlatformBypass ||
                    (_tenantService.Mode == TenantResolutionMode.Scoped &&
                     string.Equals(folderTenant, _tenantService.TenantId, StringComparison.OrdinalIgnoreCase));

                if (!canDelete) return;

                var relative = canonical.Substring("/uploads/".Length).Replace('/', Path.DirectorySeparatorChar);
                var rootFull = Path.GetFullPath(_uploadRootPath);
                var targetFull = Path.GetFullPath(Path.Combine(rootFull, relative));

                if (targetFull.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(targetFull))
                {
                    long len = new FileInfo(targetFull).Length;
                    File.Delete(targetFull);

                    if (!string.Equals(folderTenant, "global", StringComparison.OrdinalIgnoreCase))
                    {
                        var tenantRecord = await _context.Tenants.FirstOrDefaultAsync(t => t.Slug == folderTenant);
                        if (tenantRecord != null)
                        {
                            tenantRecord.StorageUsedBytes = Math.Max(0, tenantRecord.StorageUsedBytes - len);
                            await _context.SaveChangesAsync();
                        }
                    }
                }
            }
            catch
            {
                // Non-fatal cleanup error
            }
        }

        public Stream? OpenAuthorizedReadStream(string canonicalPath, out string contentType)
        {
            contentType = "application/octet-stream";
            if (string.IsNullOrWhiteSpace(canonicalPath) ||
                !canonicalPath.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var rootFull = Path.GetFullPath(_uploadRootPath);
            var relative = canonicalPath.Substring("/uploads/".Length).Replace('/', Path.DirectorySeparatorChar);
            var candidate = Path.GetFullPath(Path.Combine(rootFull, relative));

            if (!candidate.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return null;

            string? resolvedFile = File.Exists(candidate) ? candidate : null;

            // Graceful fallback between moved /uploads/tenants/global/images/... and legacy /uploads/images/...
            if (resolvedFile == null && canonicalPath.StartsWith("/uploads/images/", StringComparison.OrdinalIgnoreCase))
            {
                var globalRelative = Path.Combine("tenants", "global", relative);
                var globalCandidate = Path.GetFullPath(Path.Combine(rootFull, globalRelative));
                if (globalCandidate.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(globalCandidate))
                {
                    resolvedFile = globalCandidate;
                }
            }
            else if (resolvedFile == null && canonicalPath.StartsWith("/uploads/tenants/global/images/", StringComparison.OrdinalIgnoreCase))
            {
                var legacyRel = canonicalPath.Substring("/uploads/tenants/global/".Length).Replace('/', Path.DirectorySeparatorChar);
                var legacyCandidate = Path.GetFullPath(Path.Combine(rootFull, legacyRel));
                if (legacyCandidate.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(legacyCandidate))
                {
                    resolvedFile = legacyCandidate;
                }
            }

            if (resolvedFile == null)
                return null;

            contentType = Path.GetExtension(resolvedFile).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                _ => "application/octet-stream"
            };

            return new FileStream(resolvedFile, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
    }
}
