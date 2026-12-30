using AptitudeTest.Domain.Entities;
using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.Interfaces;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Enums;
using AptitudeTest.Infrastructure.Data;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using ExcelDataReader;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Services
{
    public class QuestionService : IQuestionService
    {
        private readonly AptitudeTestDbContext _context;
        private readonly IMapper _mapper;
        private readonly ITenantService _tenantService;
        private readonly IMediaUrlService _mediaUrlService;

        public QuestionService(
            AptitudeTestDbContext context,
            IMapper mapper,
            ITenantService tenantService,
            IMediaUrlService mediaUrlService)
        {
            _context = context;
            _mapper = mapper;
            _tenantService = tenantService;
            _mediaUrlService = mediaUrlService;
        }

        private string ResolveMutationTargetTenantId()
        {
            if (_tenantService.Mode == TenantResolutionMode.PlatformBypass)
            {
                return AppRoles.GlobalTenantId;
            }

            if (_tenantService.Mode == TenantResolutionMode.Scoped)
            {
                return _tenantService.GetRequiredTenantId();
            }

            throw new UnauthorizedAccessException(
                "An active tenant or platform administrator session is required to modify questions.");
        }

        private IQueryable<Question> GetVisibleBaseQuery(bool includeSoftDeleted)
        {
            var query = _context.GetEffectiveQuestions().AsNoTracking();
            if (!includeSoftDeleted)
            {
                return query.Where(q => q.Status);
            }

            if (_tenantService.Mode == TenantResolutionMode.Scoped)
            {
                var tenantId = _tenantService.GetRequiredTenantId();
                return query.Where(q => q.Status || q.TenantId == tenantId);
            }

            return query;
        }

        private QuestionResponseDto MapQuestionDto(Question question)
        {
            var dto = _mapper.Map<QuestionResponseDto>(question);
            dto.TenantId = question.TenantId;
            dto.IsGlobal = string.Equals(question.TenantId, AppRoles.GlobalTenantId, StringComparison.OrdinalIgnoreCase);
            dto.IsModifiedFromGlobal = question.ParentGlobalQuestionId.HasValue;
            dto.IsEditableByCurrentTenant = _tenantService.Mode == TenantResolutionMode.PlatformBypass ||
                                            _tenantService.Mode == TenantResolutionMode.Scoped;
            dto.ImageUrls = _mediaUrlService.SignUrls(dto.ImageUrls);
            foreach (var opt in dto.Options)
            {
                if (!string.IsNullOrWhiteSpace(opt.ImageUrl))
                {
                    opt.ImageUrl = _mediaUrlService.SignUrl(opt.ImageUrl);
                }
            }
            return dto;
        }

        public async Task<IEnumerable<QuestionResponseDto>> GetAllQuestionsAsync(bool includeSoftDeleted = false)
        {
            var questions = await GetVisibleBaseQuery(includeSoftDeleted)
                .Include(q => q.Options.OrderBy(o => o.DisplayOrder))
                .ToListAsync();

            return questions.Select(MapQuestionDto).ToList();
        }

        public async Task<PagedQuestionsResponseDto> GetQuestionsPagedAsync(
            bool includeSoftDeleted,
            string difficulty,
            string? category,
            string? subTopic,
            string? statusFilter,
            string? search,
            int page,
            int pageSize)
        {
            var safePageSize = Math.Clamp(pageSize, 1, 100);
            var baseQuery = GetVisibleBaseQuery(includeSoftDeleted);

            var difficultyCounts = await baseQuery
                .GroupBy(q => q.Difficulty)
                .Select(g => new { Difficulty = g.Key, Count = g.Count() })
                .ToListAsync();

            int easyCount = difficultyCounts.FirstOrDefault(x => x.Difficulty == Difficulty.Easy)?.Count ?? 0;
            int mediumCount = difficultyCounts.FirstOrDefault(x => x.Difficulty == Difficulty.Medium)?.Count ?? 0;
            int hardCount = difficultyCounts.FirstOrDefault(x => x.Difficulty == Difficulty.Hard)?.Count ?? 0;

            var categories = await baseQuery
                .Select(q => q.Category)
                .Where(c => !string.IsNullOrEmpty(c))
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            var topics = await baseQuery
                .Select(q => q.SubTopic)
                .Where(t => !string.IsNullOrEmpty(t))
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();

            Difficulty targetDiff = Enum.TryParse<Difficulty>(difficulty, true, out var parsedDiff)
                ? parsedDiff
                : Difficulty.Easy;

            var filteredQuery = baseQuery.Where(q => q.Difficulty == targetDiff);

            if (!string.IsNullOrWhiteSpace(category))
            {
                filteredQuery = filteredQuery.Where(q => q.Category == category);
            }

            if (!string.IsNullOrWhiteSpace(subTopic))
            {
                filteredQuery = filteredQuery.Where(q => q.SubTopic == subTopic);
            }

            if (includeSoftDeleted)
            {
                if (string.Equals(statusFilter, "Active", StringComparison.OrdinalIgnoreCase))
                    filteredQuery = filteredQuery.Where(q => q.Status);
                else if (string.Equals(statusFilter, "SoftDeleted", StringComparison.OrdinalIgnoreCase))
                    filteredQuery = filteredQuery.Where(q => !q.Status);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                filteredQuery = filteredQuery.Where(q =>
                    q.QuestionText.Contains(term) ||
                    q.SubTopic.Contains(term) ||
                    q.Category.Contains(term) ||
                    q.Options.Any(o => o.OptionText.Contains(term)));
            }

            int totalCount = await filteredQuery.CountAsync();
            int totalPages = Math.Max(1, (int)Math.Ceiling((double)totalCount / safePageSize));
            int safePage = Math.Clamp(page, 1, totalPages);

            var pagedEntities = await filteredQuery
                .OrderBy(q => q.Category)
                .ThenBy(q => q.SubTopic)
                .ThenBy(q => q.Id)
                .Skip((safePage - 1) * safePageSize)
                .Take(safePageSize)
                .Include(q => q.Options.OrderBy(o => o.DisplayOrder))
                .ToListAsync();

            return new PagedQuestionsResponseDto
            {
                Items = pagedEntities.Select(MapQuestionDto).ToList(),
                TotalCount = totalCount,
                EasyCount = easyCount,
                MediumCount = mediumCount,
                HardCount = hardCount,
                AvailableCategories = categories,
                AvailableTopics = topics
            };
        }

        public async Task<QuestionResponseDto?> GetQuestionByIdAsync(Guid questionId)
        {
            var question = await _context.GetEffectiveQuestions()
                .AsNoTracking()
                .Include(q => q.Options.OrderBy(o => o.DisplayOrder))
                .FirstOrDefaultAsync(q => q.Id == questionId);

            return question == null ? null : MapQuestionDto(question);
        }

        private static List<QuestionOptionInputDto> ResolveOptionInputs(QuestionCreateDto dto)
        {
            if (dto.OptionDetails != null && dto.OptionDetails.Any())
            {
                return dto.OptionDetails.Select(d => new QuestionOptionInputDto
                {
                    OptionText = d.OptionText?.Trim() ?? string.Empty,
                    ImageUrl = string.IsNullOrWhiteSpace(d.ImageUrl) ? null : d.ImageUrl.Trim()
                }).ToList();
            }

            return (dto.Options ?? new List<string>()).Select(o => new QuestionOptionInputDto
            {
                OptionText = o?.Trim() ?? string.Empty,
                ImageUrl = null
            }).ToList();
        }

        public async Task<QuestionResponseDto> CreateQuestionAsync(QuestionCreateDto dto)
        {
            var targetTenantId = ResolveMutationTargetTenantId();
            var question = _mapper.Map<Question>(dto);
            question.Id = Guid.NewGuid();
            question.TenantId = targetTenantId;
            question.ParentGlobalQuestionId = null;
            question.IsDeletedOverride = false;
            question.Status = true;
            question.ImageUrls = _mediaUrlService.NormalizeAndValidateForWrite(dto.ImageUrls, targetTenantId);

            var optionInputs = ResolveOptionInputs(dto);

            // Add options
            for (int i = 0; i < optionInputs.Count; i++)
            {
                var option = new QuestionOption
                {
                    Id = Guid.NewGuid(),
                    TenantId = targetTenantId,
                    QuestionId = question.Id,
                    OptionText = optionInputs[i].OptionText,
                    ImageUrl = _mediaUrlService.NormalizeAndValidateForWrite(optionInputs[i].ImageUrl, targetTenantId),
                    DisplayOrder = i + 1
                };
                question.Options.Add(option);

                // Set the correct answer ID if this is the correct index
                if (i == dto.CorrectOptionIndex)
                {
                    question.CorrectAnswerId = option.Id;
                }
            }

            _context.Questions.Add(question);
            await _context.SaveChangesAsync();

            return MapQuestionDto(question);
        }

        private async Task<Question?> ResolveWritableQuestionOrCloneAsync(Guid questionId)
        {
            var targetTenantId = ResolveMutationTargetTenantId();

            if (_tenantService.Mode == TenantResolutionMode.PlatformBypass)
            {
                return await _context.Questions
                    .Include(q => q.Options)
                    .FirstOrDefaultAsync(q =>
                        q.Id == questionId &&
                        q.TenantId == AppRoles.GlobalTenantId &&
                        !q.IsDeletedOverride);
            }

            // In Scoped mode: return tenant-owned question (or existing override of a global question) in place
            var ownQuestion = await _context.Questions
                .Include(q => q.Options)
                .FirstOrDefaultAsync(q =>
                    q.TenantId == targetTenantId &&
                    (q.Id == questionId || q.ParentGlobalQuestionId == questionId));

            if (ownQuestion != null)
            {
                ownQuestion.IsDeletedOverride = false;
                return ownQuestion;
            }

            // First time this tenant modifies/archives a GLOBAL question -> clone it into a tenant-scoped override
            var globalQuestion = await _context.Questions
                .AsNoTracking()
                .Include(q => q.Options.OrderBy(o => o.DisplayOrder))
                .FirstOrDefaultAsync(q =>
                    q.Id == questionId &&
                    q.TenantId == AppRoles.GlobalTenantId &&
                    !q.IsDeletedOverride);

            if (globalQuestion == null)
                return null;

            var clonedQuestionId = Guid.NewGuid();
            var clonedOptions = new List<QuestionOption>();
            Guid? clonedCorrectAnswerId = null;

            foreach (var sourceOpt in globalQuestion.Options.OrderBy(o => o.DisplayOrder))
            {
                var clonedOptId = Guid.NewGuid();
                clonedOptions.Add(new QuestionOption
                {
                    Id = clonedOptId,
                    TenantId = targetTenantId,
                    QuestionId = clonedQuestionId,
                    OptionText = sourceOpt.OptionText,
                    ImageUrl = _mediaUrlService.NormalizeAndValidateForWrite(sourceOpt.ImageUrl, targetTenantId),
                    DisplayOrder = sourceOpt.DisplayOrder
                });

                if (globalQuestion.CorrectAnswerId == sourceOpt.Id)
                {
                    clonedCorrectAnswerId = clonedOptId;
                }
            }

            var clonedQuestion = new Question
            {
                Id = clonedQuestionId,
                TenantId = targetTenantId,
                ParentGlobalQuestionId = globalQuestion.Id,
                IsDeletedOverride = false,
                Category = globalQuestion.Category,
                SubTopic = globalQuestion.SubTopic,
                Difficulty = globalQuestion.Difficulty,
                QuestionText = globalQuestion.QuestionText,
                ImageUrls = _mediaUrlService.NormalizeAndValidateForWrite(globalQuestion.ImageUrls, targetTenantId),
                CorrectAnswerId = clonedCorrectAnswerId ?? clonedOptions.FirstOrDefault()?.Id,
                Explanation = globalQuestion.Explanation,
                LockOptionOrder = globalQuestion.LockOptionOrder,
                Status = globalQuestion.Status,
                Options = clonedOptions
            };

            _context.Questions.Add(clonedQuestion);
            return clonedQuestion;
        }

        public async Task<QuestionResponseDto?> UpdateQuestionAsync(Guid questionId, QuestionCreateDto dto)
        {
            var question = await ResolveWritableQuestionOrCloneAsync(questionId);
            if (question == null) return null;

            question.Category = dto.Category;
            question.SubTopic = dto.SubTopic;
            question.Difficulty = (Difficulty)dto.Difficulty;
            question.QuestionText = dto.QuestionText;
            question.ImageUrls = _mediaUrlService.NormalizeAndValidateForWrite(dto.ImageUrls, question.TenantId);
            question.Explanation = dto.Explanation;

            var optionInputs = ResolveOptionInputs(dto);

            // Update options in-place to preserve relationships and avoid concurrency conflicts
            var existingOptions = question.Options.OrderBy(o => o.DisplayOrder).ToList();
            int newCount = optionInputs.Count;
            int currentCount = existingOptions.Count;

            Guid? newCorrectAnswerId = null;

            // 1. Update existing options in-place
            int commonCount = Math.Min(currentCount, newCount);
            for (int i = 0; i < commonCount; i++)
            {
                var opt = existingOptions[i];
                opt.OptionText = optionInputs[i].OptionText;
                opt.ImageUrl = _mediaUrlService.NormalizeAndValidateForWrite(optionInputs[i].ImageUrl, question.TenantId);
                opt.DisplayOrder = i + 1;

                if (i == dto.CorrectOptionIndex)
                {
                    newCorrectAnswerId = opt.Id;
                }
            }

            // 2. If fewer options than before, remove the extras
            if (currentCount > newCount)
            {
                for (int i = newCount; i < currentCount; i++)
                {
                    var optToRemove = existingOptions[i];
                    _context.QuestionOptions.Remove(optToRemove);
                    question.Options.Remove(optToRemove);
                }
            }

            // 3. If more options than before, add the new ones
            if (newCount > currentCount)
            {
                for (int i = currentCount; i < newCount; i++)
                {
                    var newOpt = new QuestionOption
                    {
                        Id = Guid.NewGuid(),
                        QuestionId = question.Id,
                        OptionText = optionInputs[i].OptionText,
                        ImageUrl = _mediaUrlService.NormalizeAndValidateForWrite(optionInputs[i].ImageUrl, question.TenantId),
                        DisplayOrder = i + 1,
                        TenantId = question.TenantId
                    };
                    _context.QuestionOptions.Add(newOpt);
                    question.Options.Add(newOpt);

                    if (i == dto.CorrectOptionIndex)
                    {
                        newCorrectAnswerId = newOpt.Id;
                    }
                }
            }

            // Ensure CorrectAnswerId is set
            question.CorrectAnswerId = newCorrectAnswerId ?? question.Options.FirstOrDefault()?.Id;

            await _context.SaveChangesAsync();

            return MapQuestionDto(question);
        }

        public async Task<QuestionResponseDto?> ToggleQuestionStatusAsync(Guid questionId)
        {
            var question = await ResolveWritableQuestionOrCloneAsync(questionId);
            if (question == null) return null;

            question.Status = !question.Status;
            await _context.SaveChangesAsync();

            return MapQuestionDto(question);
        }

        public async Task<(bool Success, string Message)> DeleteQuestionAsync(Guid questionId)
        {
            var targetTenantId = ResolveMutationTargetTenantId();

            if (_tenantService.Mode == TenantResolutionMode.PlatformBypass)
            {
                var globalQuestion = await _context.Questions
                    .Include(q => q.Options)
                    .FirstOrDefaultAsync(q => q.Id == questionId && q.TenantId == AppRoles.GlobalTenantId);

                if (globalQuestion == null)
                {
                    return (false, "Question not found.");
                }

                bool isUsedInTests = await _context.TestQuestions
                    .IgnoreQueryFilters()
                    .AnyAsync(tq => tq.QuestionId == questionId);
                if (isUsedInTests)
                {
                    // Soft-delete to preserve candidate assessment history across all organizations
                    globalQuestion.Status = false;
                    await _context.SaveChangesAsync();
                    return (true, "Question was assigned in tests and has been archived (soft-deleted) to protect exam history.");
                }

                _context.QuestionOptions.RemoveRange(globalQuestion.Options);
                _context.Questions.Remove(globalQuestion);
                await _context.SaveChangesAsync();
                return (true, "Question permanently deleted from the global question bank.");
            }

            // Scoped mode (TenantAdmin): handle tenant custom questions vs global/overridden questions cleanly
            var ownQuestion = await _context.Questions
                .Include(q => q.Options)
                .FirstOrDefaultAsync(q =>
                    q.TenantId == targetTenantId &&
                    (q.Id == questionId || q.ParentGlobalQuestionId == questionId));

            if (ownQuestion != null)
            {
                if (ownQuestion.ParentGlobalQuestionId.HasValue)
                {
                    ownQuestion.IsDeletedOverride = true;
                    ownQuestion.Status = false;
                    await _context.SaveChangesAsync();
                    return (true, "Question removed from your organization's question bank (other organizations remain unaffected).");
                }

                bool isUsedInTenantTests = await _context.TestQuestions
                    .AnyAsync(tq => tq.QuestionId == ownQuestion.Id);
                if (isUsedInTenantTests)
                {
                    ownQuestion.Status = false;
                    await _context.SaveChangesAsync();
                    return (true, "Question was assigned in tests and has been archived (soft-deleted) for your organization.");
                }

                _context.QuestionOptions.RemoveRange(ownQuestion.Options);
                _context.Questions.Remove(ownQuestion);
                await _context.SaveChangesAsync();
                return (true, "Question permanently deleted from your organization's question bank.");
            }

            var sourceGlobal = await _context.Questions
                .AsNoTracking()
                .FirstOrDefaultAsync(q =>
                    q.Id == questionId &&
                    q.TenantId == AppRoles.GlobalTenantId &&
                    !q.IsDeletedOverride);

            if (sourceGlobal == null)
            {
                return (false, "Question not found.");
            }

            // Record a tenant tombstone override so this global question is hidden only inside this tenant
            var tombstone = new Question
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                ParentGlobalQuestionId = sourceGlobal.Id,
                IsDeletedOverride = true,
                Category = sourceGlobal.Category,
                SubTopic = sourceGlobal.SubTopic,
                Difficulty = sourceGlobal.Difficulty,
                QuestionText = sourceGlobal.QuestionText,
                LockOptionOrder = sourceGlobal.LockOptionOrder,
                Status = false
            };

            _context.Questions.Add(tombstone);
            await _context.SaveChangesAsync();
            return (true, "Question removed from your organization's question bank (other organizations remain unaffected).");
        }

        public const int MaxOptionCount = 5;

        public async Task<BulkQuestionUploadResultDto> BulkUploadQuestionsAsync(Stream fileStream, string fileName)
        {
            var targetTenantId = ResolveMutationTargetTenantId();
            var errors = new List<string>();
            var rowErrors = new List<BulkUploadRowErrorDto>();
            var validQuestions = new List<Question>();
            int totalProcessed = 0;

            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            List<List<string>> rows = new();

            if (ext == ".xlsx" || ext == ".xls")
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                using var reader = ExcelReaderFactory.CreateReader(fileStream);

                while (reader.Read())
                {
                    var rowCells = new List<string>();
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        rowCells.Add(reader.GetValue(i)?.ToString()?.Trim() ?? string.Empty);
                    }
                    if (rowCells.Any(c => !string.IsNullOrEmpty(c)))
                    {
                        rows.Add(rowCells);
                    }
                }
            }
            else // Default to CSV parsing with multi-line quote balancing
            {
                using var reader = new StreamReader(fileStream, Encoding.UTF8);
                var rowBuffer = new StringBuilder();
                string? line;

                while ((line = await reader.ReadLineAsync()) != null)
                {
                    if (rowBuffer.Length > 0)
                    {
                        rowBuffer.Append("\n");
                    }
                    rowBuffer.Append(line);

                    // Count unescaped quotes to check if multi-line cell is balanced
                    int quoteCount = 0;
                    for (int i = 0; i < rowBuffer.Length; i++)
                    {
                        if (rowBuffer[i] == '\"')
                        {
                            quoteCount++;
                        }
                    }

                    if (quoteCount % 2 != 0)
                    {
                        // Quote is not closed yet, continue reading next line into buffer
                        continue;
                    }

                    var fullLine = rowBuffer.ToString();
                    rowBuffer.Clear();

                    if (string.IsNullOrWhiteSpace(fullLine)) continue;

                    var cells = ParseCsvLine(fullLine);
                    if (cells.Any(c => !string.IsNullOrEmpty(c)))
                    {
                        rows.Add(cells);
                    }
                }

                // If any trailing line left in buffer
                if (rowBuffer.Length > 0)
                {
                    var trailing = rowBuffer.ToString();
                    if (!string.IsNullOrWhiteSpace(trailing))
                    {
                        var cells = ParseCsvLine(trailing);
                        if (cells.Any(c => !string.IsNullOrEmpty(c)))
                        {
                            rows.Add(cells);
                        }
                    }
                }
            }

            if (!rows.Any())
            {
                return new BulkQuestionUploadResultDto
                {
                    TotalProcessed = 0,
                    SuccessCount = 0,
                    FailedCount = 1,
                    Errors = new List<string> { "The uploaded file is empty." },
                    RowErrors = new List<BulkUploadRowErrorDto>
                    {
                        new BulkUploadRowErrorDto { RowNumber = 0, Column = "File", Message = "The uploaded file is empty." }
                    }
                };
            }

            // Map Header Row by case-insensitive trimmed column name
            var headerRow = rows[0];
            var colMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < headerRow.Count; i++)
            {
                var normalizedHeader = NormalizeColumnName(headerRow[i]);
                if (!string.IsNullOrEmpty(normalizedHeader) && !colMap.ContainsKey(normalizedHeader))
                {
                    colMap[normalizedHeader] = i;
                }
            }

            bool HasCol(params string[] aliases) => aliases.Any(colMap.ContainsKey);

            // Validate mandatory header columns exist
            var missingHeaders = new List<string>();
            if (!HasCol("questiontext", "questionstatement", "question", "text")) missingHeaders.Add("QuestionText");
            if (!HasCol("optiona", "option1", "a")) missingHeaders.Add("OptionA");
            if (!HasCol("optionb", "option2", "b")) missingHeaders.Add("OptionB");
            if (!HasCol("correctoption", "correctanswer", "answer", "correct")) missingHeaders.Add("CorrectOption");

            if (missingHeaders.Any())
            {
                var missingMsg = $"Missing required column(s): {string.Join(", ", missingHeaders)}.";
                return new BulkQuestionUploadResultDto
                {
                    TotalProcessed = 0,
                    SuccessCount = 0,
                    FailedCount = 1,
                    Errors = new List<string> { $"Row 1 [Header]: {missingMsg}" },
                    RowErrors = new List<BulkUploadRowErrorDto>
                    {
                        new BulkUploadRowErrorDto { RowNumber = 1, Column = "Header", Message = missingMsg }
                    }
                };
            }

            if (rows.Count <= 1)
            {
                return new BulkQuestionUploadResultDto
                {
                    TotalProcessed = 0,
                    SuccessCount = 0,
                    FailedCount = 1,
                    Errors = new List<string> { "The uploaded file contains headers but no question data rows." },
                    RowErrors = new List<BulkUploadRowErrorDto>
                    {
                        new BulkUploadRowErrorDto { RowNumber = 1, Column = "Data", Message = "The uploaded file contains headers but no question data rows." }
                    }
                };
            }

            // Pre-load existing active question texts visible to this scope to prevent duplicates
            var existingQuestionTexts = new HashSet<string>(
                await _context.GetEffectiveQuestions().Where(q => q.Status).Select(q => q.QuestionText.Trim()).ToListAsync(),
                StringComparer.OrdinalIgnoreCase);

            var batchSeenQuestionTexts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Process data rows starting from row 1
            for (int r = 1; r < rows.Count; r++)
            {
                int rowNumber = r + 1; // 1-based index matching spreadsheet row
                var cells = rows[r];

                string GetVal(params string[] aliases)
                {
                    foreach (var alias in aliases)
                    {
                        if (colMap.TryGetValue(alias, out int idx) && idx < cells.Count)
                        {
                            var v = cells[idx]?.Trim() ?? string.Empty;
                            if (!string.IsNullOrEmpty(v)) return v;
                        }
                    }
                    return string.Empty;
                }

                void AddRowError(string column, string message)
                {
                    errors.Add($"Row {rowNumber} [{column}]: {message}");
                    rowErrors.Add(new BulkUploadRowErrorDto
                    {
                        RowNumber = rowNumber,
                        Column = column,
                        Message = message
                    });
                }

                var qText = GetVal("questiontext", "questionstatement", "question", "text");
                var ansStr = GetVal("correctoption", "correctanswer", "answer", "correct");
                var diffStr = GetVal("difficulty", "level");
                var catStr = GetVal("category");
                var subTopicStr = GetVal("subtopic", "topic");
                var explanation = GetVal("explanation", "solution", "reason", "notes");
                var qImageUrl = GetVal("imageurl", "image", "questionimage", "diagram");

                // Dynamically read options up to MaxOptionCount
                var rawOptions = new List<string>();
                for (int i = 0; i < MaxOptionCount; i++)
                {
                    char letter = (char)('a' + i);
                    var optVal = GetVal($"option{letter}", $"option{i + 1}", $"{letter}");
                    rawOptions.Add(optVal);
                }

                // Skip if entire row is empty
                if (string.IsNullOrWhiteSpace(qText) && rawOptions.All(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                totalProcessed++;

                // 1. Question Text validation
                if (string.IsNullOrWhiteSpace(qText))
                {
                    AddRowError("QuestionText", "Question text is required.");
                    continue;
                }

                // 2. Duplicate Question detection (within batch and against database)
                var normalizedQText = qText.Trim();
                if (batchSeenQuestionTexts.Contains(normalizedQText) || existingQuestionTexts.Contains(normalizedQText))
                {
                    AddRowError("QuestionText", "Duplicate question statement already exists.");
                    continue;
                }

                // 3. Difficulty validation (must be Easy, Medium, or Hard)
                Difficulty difficulty;
                var normDiff = diffStr.Trim().ToLowerInvariant();
                if (normDiff == "easy" || normDiff == "0") difficulty = Difficulty.Easy;
                else if (normDiff == "medium" || normDiff == "1" || string.IsNullOrWhiteSpace(normDiff)) difficulty = Difficulty.Medium;
                else if (normDiff == "hard" || normDiff == "2") difficulty = Difficulty.Hard;
                else
                {
                    AddRowError("Difficulty", $"Difficulty '{diffStr}' is invalid. Allowed values: Easy, Medium, Hard.");
                    continue;
                }

                // 4. Option Slots & Gap Validation
                int lastFilledIndex = -1;
                for (int i = rawOptions.Count - 1; i >= 0; i--)
                {
                    if (!string.IsNullOrWhiteSpace(rawOptions[i]))
                    {
                        lastFilledIndex = i;
                        break;
                    }
                }

                if (lastFilledIndex < 1)
                {
                    AddRowError("OptionB", "A question must have at least 2 options (OptionA and OptionB).");
                    continue;
                }

                // Check for gaps prior to lastFilledIndex
                bool hasGap = false;
                for (int i = 0; i < lastFilledIndex; i++)
                {
                    if (string.IsNullOrWhiteSpace(rawOptions[i]))
                    {
                        char missingLetter = (char)('A' + i);
                        AddRowError($"Option{missingLetter}", $"Option gap detected: Option{missingLetter} cannot be empty when later options are provided.");
                        hasGap = true;
                        break;
                    }
                }
                if (hasGap) continue;

                int optionCount = lastFilledIndex + 1;

                // 5. Infer Question Type & Validate Option Count (Must be 2, 4, or 5)
                List<string> filledOptions = rawOptions.Take(optionCount).Select(o => o.Trim()).ToList();

                if (optionCount == 3)
                {
                    AddRowError("OptionD", "3-option questions are not supported. Questions must have 2 (True/False), 4, or 5 options.");
                    continue;
                }

                if (optionCount == 2)
                {
                    bool isTrueFalse = (string.Equals(filledOptions[0], "true", StringComparison.OrdinalIgnoreCase) &&
                                        string.Equals(filledOptions[1], "false", StringComparison.OrdinalIgnoreCase)) ||
                                       (string.Equals(filledOptions[0], "false", StringComparison.OrdinalIgnoreCase) &&
                                        string.Equals(filledOptions[1], "true", StringComparison.OrdinalIgnoreCase));

                    if (!isTrueFalse)
                    {
                        AddRowError("OptionA", $"2-option questions must be True/False (found '{filledOptions[0]}' and '{filledOptions[1]}'). Standard MCQs require 4 or 5 options.");
                        continue;
                    }
                }

                // 6. Duplicate option text within the same question
                var distinctOptionCheck = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool hasDuplicateOption = false;
                for (int i = 0; i < filledOptions.Count; i++)
                {
                    if (!distinctOptionCheck.Add(filledOptions[i]))
                    {
                        char colLetter = (char)('A' + i);
                        AddRowError($"Option{colLetter}", $"Duplicate option text '{filledOptions[i]}' detected. All options within a question must be distinct.");
                        hasDuplicateOption = true;
                        break;
                    }
                }
                if (hasDuplicateOption) continue;

                // 7. Correct Option Validation
                if (string.IsNullOrWhiteSpace(ansStr))
                {
                    AddRowError("CorrectOption", "Correct option is required.");
                    continue;
                }

                int correctIndex = ResolveCorrectOptionIndex(ansStr, filledOptions, optionCount);
                if (correctIndex < 0 || correctIndex >= optionCount)
                {
                    string validHints = optionCount == 2 ? "A, B, True, or False" :
                                        optionCount == 4 ? "A, B, C, or D" : "A, B, C, D, or E";
                    AddRowError("CorrectOption", $"Correct Option '{ansStr}' is invalid for this {optionCount}-option question. Expected {validHints}.");
                    continue;
                }

                // 8. Construct Entities
                var qId = Guid.NewGuid();
                string? normalizedQuestionImage = null;
                try
                {
                    normalizedQuestionImage = string.IsNullOrWhiteSpace(qImageUrl)
                        ? null
                        : _mediaUrlService.NormalizeAndValidateForWrite(qImageUrl, targetTenantId);
                }
                catch (UnauthorizedAccessException ex)
                {
                    AddRowError("ImageUrl", ex.Message);
                    continue;
                }

                var optIds = new List<Guid>();
                var questionOptions = new List<QuestionOption>();
                bool mediaError = false;

                for (int i = 0; i < filledOptions.Count; i++)
                {
                    char optLetter = (char)('a' + i);
                    var optImgVal = GetVal($"option{optLetter}image", $"option{optLetter}_image", $"image{optLetter}");
                    string? normalizedOptImg = null;
                    if (!string.IsNullOrWhiteSpace(optImgVal))
                    {
                        try
                        {
                            normalizedOptImg = _mediaUrlService.NormalizeAndValidateForWrite(optImgVal, targetTenantId);
                        }
                        catch (UnauthorizedAccessException ex)
                        {
                            AddRowError($"Option{char.ToUpperInvariant(optLetter)}Image", ex.Message);
                            mediaError = true;
                            break;
                        }
                    }

                    var optId = Guid.NewGuid();
                    optIds.Add(optId);
                    questionOptions.Add(new QuestionOption
                    {
                        Id = optId,
                        TenantId = targetTenantId,
                        QuestionId = qId,
                        OptionText = filledOptions[i],
                        DisplayOrder = i + 1,
                        ImageUrl = normalizedOptImg
                    });
                }
                if (mediaError) continue;

                var question = new Question
                {
                    Id = qId,
                    TenantId = targetTenantId,
                    Category = string.IsNullOrWhiteSpace(catStr) ? "Quantitative Aptitude" : catStr,
                    SubTopic = string.IsNullOrWhiteSpace(subTopicStr) ? "General" : subTopicStr,
                    Difficulty = difficulty,
                    QuestionText = qText,
                    ImageUrls = string.IsNullOrWhiteSpace(normalizedQuestionImage) ? new List<string>() : new List<string> { normalizedQuestionImage },
                    CorrectAnswerId = optIds[correctIndex],
                    Explanation = explanation,
                    Status = true,
                    Options = questionOptions
                };

                validQuestions.Add(question);
                batchSeenQuestionTexts.Add(normalizedQText);
            }

            // Save valid questions to database
            if (validQuestions.Any())
            {
                _context.Questions.AddRange(validQuestions);
                await _context.SaveChangesAsync();
            }

            return new BulkQuestionUploadResultDto
            {
                TotalProcessed = totalProcessed,
                SuccessCount = validQuestions.Count,
                FailedCount = rowErrors.Count,
                Errors = errors,
                RowErrors = rowErrors
            };
        }

        private static int ResolveCorrectOptionIndex(string ansStr, List<string> options, int optionCount)
        {
            var trimmed = ansStr.Trim();
            var upper = trimmed.ToUpperInvariant();

            // Match by single letter (A through E depending on optionCount)
            if (upper.Length == 1 && upper[0] >= 'A' && upper[0] < ('A' + optionCount))
            {
                return upper[0] - 'A';
            }

            // Match by "OptionX", "Option X", "OptX", or "Opt X" (with or without space)
            if (upper.StartsWith("OPTION") || upper.StartsWith("OPT"))
            {
                var suffix = upper.Replace("OPTION", "").Replace("OPT", "").Trim();
                if (suffix.Length == 1 && suffix[0] >= 'A' && suffix[0] < ('A' + optionCount))
                {
                    return suffix[0] - 'A';
                }
            }

            // Match by 1-based number (1 to optionCount)
            if (int.TryParse(trimmed, out int num) && num >= 1 && num <= optionCount)
            {
                return num - 1;
            }

            // Match by exact option text (case-insensitive) - handles "True" / "False" or full option string
            for (int i = 0; i < options.Count; i++)
            {
                if (string.Equals(trimmed, options[i], StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        private static string NormalizeColumnName(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            return new string(name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        }

        private static List<string> ParseCsvLine(string line)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(line)) return result;

            var sb = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '\"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '\"')
                    {
                        sb.Append('\"');
                        i++; // Skip escaped quote
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == ',' && !inQuotes)
                {
                    result.Add(sb.ToString().Trim());
                    sb.Clear();
                }
                else
                {
                    sb.Append(c);
                }
            }

            result.Add(sb.ToString().Trim());
            return result;
        }

        public async Task<List<CurriculumCategoryDto>> GetCurriculumAsync()
        {
            var baseQuery = _context.GetEffectiveQuestions()
                .AsNoTracking()
                .Where(q => q.Status && !string.IsNullOrWhiteSpace(q.SubTopic));

            var raw = await baseQuery
                .Select(q => new
                {
                    Category = string.IsNullOrWhiteSpace(q.Category) ? "General Aptitude" : q.Category.Trim(),
                    SubTopic = q.SubTopic.Trim()
                })
                .ToListAsync();

            var result = raw
                .GroupBy(q => q.Category)
                .OrderBy(g => g.Key)
                .Select(g => new CurriculumCategoryDto
                {
                    Category = g.Key,
                    TotalQuestions = g.Count(),
                    Topics = g.GroupBy(x => x.SubTopic)
                              .OrderBy(tg => tg.Key)
                              .Select(tg => new CurriculumTopicSummaryDto
                              {
                                  Name = tg.Key,
                                  QuestionCount = tg.Count()
                              })
                              .ToList()
                })
                .ToList();

            return result;
        }
    }
}
