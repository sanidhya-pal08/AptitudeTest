using System;
using System.Net.Http;

namespace AptitudeTest.UI.Services
{
    public static class ImageUrlHelper
    {
        public static string Resolve(HttpClient http, string? rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl)) return string.Empty;
            var trimmed = rawUrl.Trim();

            if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }

            var baseUri = http?.BaseAddress?.ToString().TrimEnd('/') ?? string.Empty;
            return trimmed.StartsWith("/") ? $"{baseUri}{trimmed}" : $"{baseUri}/{trimmed}";
        }
    }
}
