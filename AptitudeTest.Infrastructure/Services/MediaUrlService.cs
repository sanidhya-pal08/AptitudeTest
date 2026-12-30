using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.Interfaces;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace AptitudeTest.Infrastructure.Services
{
    public class MediaUrlService : IMediaUrlService
    {
        private readonly byte[] _hmacKey;
        private static readonly TimeSpan DefaultUrlTtl = TimeSpan.FromHours(6);

        public MediaUrlService(IConfiguration configuration)
        {
            var explicitKey = configuration["Storage:SigningKey"];
            if (!string.IsNullOrWhiteSpace(explicitKey))
            {
                _hmacKey = SHA256.HashData(Encoding.UTF8.GetBytes(explicitKey));
            }
            else
            {
                var jwtKey = configuration["Jwt:Key"] ?? "AptitudeTestFallbackMediaKey!";
                _hmacKey = SHA256.HashData(Encoding.UTF8.GetBytes($"MediaSigning::{jwtKey}"));
            }
        }

        public string SignUrl(string? rawOrSignedUrl)
        {
            if (string.IsNullOrWhiteSpace(rawOrSignedUrl))
                return string.Empty;

            var trimmed = rawOrSignedUrl.Trim();
            if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }

            var canonical = ExtractCanonicalStoragePath(trimmed);
            if (string.IsNullOrEmpty(canonical) || !canonical.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
                return trimmed;

            long exp = DateTimeOffset.UtcNow.Add(DefaultUrlTtl).ToUnixTimeSeconds();
            var sig = ComputeSignature(canonical, exp);

            return $"/api/uploads/file?path={Uri.EscapeDataString(canonical)}&exp={exp}&sig={sig}";
        }

        public List<string> SignUrls(IEnumerable<string>? rawOrSignedUrls)
        {
            var list = new List<string>();
            if (rawOrSignedUrls == null) return list;

            foreach (var raw in rawOrSignedUrls)
            {
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    list.Add(SignUrl(raw));
                }
            }
            return list;
        }

        public string? NormalizeAndValidateForWrite(string? inputUrl, string targetScopeTenantId)
        {
            if (string.IsNullOrWhiteSpace(inputUrl))
                return null;

            var trimmed = inputUrl.Trim();
            if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }

            var canonical = ExtractCanonicalStoragePath(trimmed);
            if (!canonical.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
            {
                return canonical;
            }

            if (canonical.Contains("..", StringComparison.Ordinal))
            {
                throw new UnauthorizedAccessException("Invalid media storage path.");
            }

            // Shared global bank / legacy seeded diagrams can be referenced safely across tenants
            if (canonical.StartsWith("/uploads/tenants/global/", StringComparison.OrdinalIgnoreCase) ||
                canonical.StartsWith("/uploads/images/", StringComparison.OrdinalIgnoreCase))
            {
                return canonical;
            }

            if (canonical.StartsWith("/uploads/tenants/", StringComparison.OrdinalIgnoreCase))
            {
                var remainder = canonical.Substring("/uploads/tenants/".Length);
                int slashIdx = remainder.IndexOf('/');
                if (slashIdx <= 0)
                {
                    throw new UnauthorizedAccessException("Invalid tenant media path.");
                }

                var pathTenant = remainder.Substring(0, slashIdx);
                var normalizedTarget = string.Equals(targetScopeTenantId, AppRoles.GlobalTenantId, StringComparison.OrdinalIgnoreCase)
                    ? "global"
                    : targetScopeTenantId.Trim().ToLowerInvariant();

                if (!string.Equals(pathTenant, normalizedTarget, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UnauthorizedAccessException("Cannot reference media files belonging to another organization.");
                }

                return canonical;
            }

            throw new UnauthorizedAccessException("Unrecognized media storage path.");
        }

        public List<string> NormalizeAndValidateForWrite(IEnumerable<string>? inputUrls, string targetScopeTenantId)
        {
            var result = new List<string>();
            if (inputUrls == null) return result;

            foreach (var url in inputUrls)
            {
                var normalized = NormalizeAndValidateForWrite(url, targetScopeTenantId);
                if (!string.IsNullOrWhiteSpace(normalized))
                {
                    result.Add(normalized);
                }
            }
            return result;
        }

        public bool TryVerifySignedRequest(string? path, long exp, string? sig, out string canonicalPath)
        {
            canonicalPath = string.Empty;
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(sig))
                return false;

            if (exp < DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                return false;

            canonicalPath = ExtractCanonicalStoragePath(path);
            if (!canonicalPath.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase) ||
                canonicalPath.Contains("..", StringComparison.Ordinal))
            {
                return false;
            }

            var expected = ComputeSignature(canonicalPath, exp);
            var expectedBytes = Encoding.UTF8.GetBytes(expected);
            var actualBytes = Encoding.UTF8.GetBytes(sig.Trim());

            return expectedBytes.Length == actualBytes.Length &&
                   CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
        }

        public static string ExtractCanonicalStoragePath(string rawUrl)
        {
            var trimmed = rawUrl.Trim();
            if (trimmed.StartsWith("/api/uploads/file", StringComparison.OrdinalIgnoreCase))
            {
                int qIndex = trimmed.IndexOf('?');
                if (qIndex >= 0 && qIndex + 1 < trimmed.Length)
                {
                    var query = trimmed.Substring(qIndex + 1);
                    foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var kv = pair.Split('=', 2);
                        if (kv.Length == 2 && string.Equals(kv[0], "path", StringComparison.OrdinalIgnoreCase))
                        {
                            return Uri.UnescapeDataString(kv[1]).Trim();
                        }
                    }
                }
            }

            return trimmed;
        }

        private string ComputeSignature(string canonicalPath, long exp)
        {
            var payload = $"{canonicalPath}|{exp}";
            using var hmac = new HMACSHA256(_hmacKey);
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
            return Convert.ToBase64String(hash)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }
    }
}
