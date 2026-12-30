using AptitudeTest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Helpers
{
    public sealed class TopicLookupData
    {
        public Dictionary<string, string> SubTopicToCategory { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> CanonicalCategories { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<Guid, List<string>> TestCategoriesByTestId { get; } = new();
    }

    public static class TopicDisplayHelper
    {
        public static async Task<TopicLookupData> LoadTopicLookupAsync(
            AptitudeTestDbContext context,
            IEnumerable<Guid>? testIds = null)
        {
            var lookup = new TopicLookupData();

            var pairs = await context.GetEffectiveQuestions()
                .AsNoTracking()
                .Where(q => q.Status)
                .Select(q => new { q.Category, q.SubTopic })
                .Distinct()
                .ToListAsync();

            foreach (var p in pairs)
            {
                if (!string.IsNullOrWhiteSpace(p.Category))
                {
                    var cat = p.Category.Trim();
                    lookup.CanonicalCategories.TryAdd(cat, cat);

                    if (!string.IsNullOrWhiteSpace(p.SubTopic))
                    {
                        lookup.SubTopicToCategory.TryAdd(p.SubTopic.Trim(), cat);
                    }
                }
            }

            if (testIds != null)
            {
                var idList = testIds.Where(id => id != Guid.Empty).Distinct().ToList();
                if (idList.Any())
                {
                    var testCatRows = await context.TestQuestions
                        .AsNoTracking()
                        .Where(tq => idList.Contains(tq.TestId))
                        .Select(tq => new { tq.TestId, Category = tq.Question.Category })
                        .Distinct()
                        .ToListAsync();

                    foreach (var row in testCatRows)
                    {
                        if (string.IsNullOrWhiteSpace(row.Category)) continue;
                        var cat = row.Category.Trim();
                        if (!lookup.TestCategoriesByTestId.TryGetValue(row.TestId, out var list))
                        {
                            list = new List<string>();
                            lookup.TestCategoriesByTestId[row.TestId] = list;
                        }
                        if (!list.Contains(cat, StringComparer.OrdinalIgnoreCase))
                        {
                            list.Add(cat);
                        }
                    }

                    foreach (var list in lookup.TestCategoriesByTestId.Values)
                    {
                        list.Sort(StringComparer.OrdinalIgnoreCase);
                    }
                }
            }

            return lookup;
        }

        public static List<string> ResolveTopics(
            TopicLookupData lookup,
            Guid? testId,
            string? categoryCountsOrPerTopicJson,
            string? topicsJson)
        {
            // 1. Prefer explicit category allocations when stored (e.g. {"Logical Reasoning":15,"Quantitative Aptitude":15})
            if (!string.IsNullOrWhiteSpace(categoryCountsOrPerTopicJson) &&
                categoryCountsOrPerTopicJson.TrimStart().StartsWith("{"))
            {
                try
                {
                    var counts = JsonSerializer.Deserialize<Dictionary<string, int>>(categoryCountsOrPerTopicJson);
                    if (counts != null)
                    {
                        var allocatedCats = counts
                            .Where(kv => kv.Value > 0 && !string.IsNullOrWhiteSpace(kv.Key))
                            .Select(kv =>
                            {
                                var trimmed = kv.Key.Trim();
                                return lookup.CanonicalCategories.TryGetValue(trimmed, out var canonical) ? canonical : trimmed;
                            })
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
                            .ToList();

                        if (allocatedCats.Any())
                        {
                            return allocatedCats;
                        }
                    }
                }
                catch { }
            }

            // 2. For materialized Tests, inspect the distinct Categories of assigned questions
            if (testId.HasValue &&
                lookup.TestCategoriesByTestId.TryGetValue(testId.Value, out var actualCategories) &&
                actualCategories.Any())
            {
                return new List<string>(actualCategories);
            }

            // 3. Map subtopic list in TopicsIncluded / TopicsJson back to parent Category (Topic) names
            var rawItems = ParseRawTopicTokens(topicsJson);
            if (rawItems.Any())
            {
                var mapped = new List<string>();
                foreach (var token in rawItems)
                {
                    if (lookup.CanonicalCategories.TryGetValue(token, out var canonicalCat))
                    {
                        if (!mapped.Contains(canonicalCat, StringComparer.OrdinalIgnoreCase))
                            mapped.Add(canonicalCat);
                    }
                    else if (lookup.SubTopicToCategory.TryGetValue(token, out var parentCat))
                    {
                        if (!mapped.Contains(parentCat, StringComparer.OrdinalIgnoreCase))
                            mapped.Add(parentCat);
                    }
                    else if (!mapped.Contains(token, StringComparer.OrdinalIgnoreCase))
                    {
                        mapped.Add(token);
                    }
                }

                if (mapped.Any())
                {
                    mapped.Sort(StringComparer.OrdinalIgnoreCase);
                    return mapped;
                }
            }

            return new List<string> { "General Aptitude" };
        }

        public static string ResolveTopicsDisplay(
            TopicLookupData lookup,
            Guid? testId,
            string? categoryCountsOrPerTopicJson,
            string? topicsJson)
        {
            var topics = ResolveTopics(lookup, testId, categoryCountsOrPerTopicJson, topicsJson);
            return string.Join(", ", topics);
        }

        public static string ResolveTopicsJson(
            TopicLookupData lookup,
            Guid? testId,
            string? categoryCountsOrPerTopicJson,
            string? topicsJson)
        {
            var topics = ResolveTopics(lookup, testId, categoryCountsOrPerTopicJson, topicsJson);
            return JsonSerializer.Serialize(topics);
        }

        private static List<string> ParseRawTopicTokens(string? topicsJson)
        {
            if (string.IsNullOrWhiteSpace(topicsJson)) return new List<string>();
            var trimmed = topicsJson.Trim();

            try
            {
                if (trimmed.StartsWith("["))
                {
                    var list = JsonSerializer.Deserialize<List<string>>(trimmed);
                    if (list != null)
                    {
                        return list.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();
                    }
                }
            }
            catch { }

            return trimmed
                .Trim('[', ']', '"')
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim().Trim('"'))
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();
        }
    }
}
