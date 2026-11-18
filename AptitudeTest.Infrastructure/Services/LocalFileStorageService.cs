using AptitudeTest.Shared.Interfaces;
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
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".webp", ".gif"
        };

        public LocalFileStorageService(IConfiguration configuration)
        {
            var configured = configuration["Storage:UploadRootPath"];
            _uploadRootPath = !string.IsNullOrWhiteSpace(configured)
                ? configured
                : Path.Combine(AppContext.BaseDirectory, "Uploads");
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

            var now = DateTime.UtcNow;
            var yearMonthSubPath = Path.Combine("images", now.ToString("yyyy"), now.ToString("MM"));
            var targetDir = Path.Combine(_uploadRootPath, yearMonthSubPath);
            Directory.CreateDirectory(targetDir);

            var uniqueName = $"{Guid.NewGuid():N}{ext}";
            var fullFilePath = Path.Combine(targetDir, uniqueName);

            await using (var output = new FileStream(fullFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await fileStream.CopyToAsync(output);
            }

            // Always return a clean forward-slash relative URL so it works across localhost, LAN IP, and domains
            return $"/uploads/images/{now:yyyy}/{now:MM}/{uniqueName}";
        }

        public void DeleteImageIfLocal(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl)) return;
            if (!imageUrl.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase)) return;

            try
            {
                var relative = imageUrl.Substring("/uploads/".Length).Replace('/', Path.DirectorySeparatorChar);
                var rootFull = Path.GetFullPath(_uploadRootPath);
                var targetFull = Path.GetFullPath(Path.Combine(rootFull, relative));

                // Prevent path traversal outside UploadRootPath
                if (targetFull.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) && File.Exists(targetFull))
                {
                    File.Delete(targetFull);
                }
            }
            catch
            {
                // Non-fatal cleanup error
            }
        }
    }
}
