using AptitudeTest.Domain.Entities;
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

        public QuestionService(AptitudeTestDbContext context, IMapper mapper)
        {
            _context = context;
            _mapper = mapper;
        }

        public async Task<IEnumerable<QuestionResponseDto>> GetAllQuestionsAsync(bool includeSoftDeleted = false)
        {
            var query = _context.Questions.AsQueryable();
            if (!includeSoftDeleted)
            {
                query = query.Where(q => q.Status);
            }

            var questions = await query
                .Include(q => q.Options.OrderBy(o => o.DisplayOrder))
                .ToListAsync();

            return _mapper.Map<IEnumerable<QuestionResponseDto>>(questions);
        }

        public async Task<QuestionResponseDto> CreateQuestionAsync(QuestionCreateDto dto)
        {
            var question = _mapper.Map<Question>(dto);
            question.Id = Guid.NewGuid();
            question.Status = true;
            
            // Add options
            for (int i = 0; i < dto.Options.Count; i++)
            {
                var option = new QuestionOption
                {
                    Id = Guid.NewGuid(),
                    QuestionId = question.Id,
                    OptionText = dto.Options[i],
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

            return _mapper.Map<QuestionResponseDto>(question);
        }

        public async Task<QuestionResponseDto?> ToggleQuestionStatusAsync(Guid questionId)
        {
            var question = await _context.Questions
                .Include(q => q.Options.OrderBy(o => o.DisplayOrder))
                .FirstOrDefaultAsync(q => q.Id == questionId);

            if (question == null) return null;

            question.Status = !question.Status;
            await _context.SaveChangesAsync();

            return _mapper.Map<QuestionResponseDto>(question);
        }

        public async Task<BulkQuestionUploadResultDto> BulkUploadQuestionsAsync(Stream fileStream, string fileName)
        {
            var errors = new List<string>();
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
            else // Default to CSV parsing
            {
                using var reader = new StreamReader(fileStream, Encoding.UTF8);
                string? line;
                while ((line = await reader.ReadLineAsync()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var cells = ParseCsvLine(line);
                    if (cells.Any(c => !string.IsNullOrEmpty(c)))
                    {
                        rows.Add(cells);
                    }
                }
            }

            if (!rows.Any())
            {
                return new BulkQuestionUploadResultDto
                {
                    TotalProcessed = 0,
                    SuccessCount = 0,
                    FailedCount = 0,
                    Errors = new List<string> { "The uploaded file is empty." }
                };
            }

            // Map Header Row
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

                var qText = GetVal("questiontext", "questionstatement", "question", "text");
                var optA = GetVal("optiona", "option1", "a");
                var optB = GetVal("optionb", "option2", "b");
                var optC = GetVal("optionc", "option3", "c");
                var optD = GetVal("optiond", "option4", "d");
                var ansStr = GetVal("correctoption", "correctanswer", "answer", "correct");
                var diffStr = GetVal("difficulty", "level");
                var catStr = GetVal("category");
                var subTopicStr = GetVal("subtopic", "topic");
                var explanation = GetVal("explanation", "solution", "reason", "notes");

                // Skip if entire row is empty
                if (string.IsNullOrWhiteSpace(qText) && string.IsNullOrWhiteSpace(optA) &&
                    string.IsNullOrWhiteSpace(optB) && string.IsNullOrWhiteSpace(optC))
                {
                    continue;
                }

                totalProcessed++;

                // Validation 1: Question Text
                if (string.IsNullOrWhiteSpace(qText))
                {
                    errors.Add($"Row {rowNumber}: Question text is required.");
                    continue;
                }

                // Validation 2: 4 Options
                if (string.IsNullOrWhiteSpace(optA) || string.IsNullOrWhiteSpace(optB) ||
                    string.IsNullOrWhiteSpace(optC) || string.IsNullOrWhiteSpace(optD))
                {
                    errors.Add($"Row {rowNumber}: All 4 answer options (A, B, C, D) must be provided.");
                    continue;
                }

                // Validation 3: Correct Option  // make it stricter
                int correctIndex = -1;
                var normalizedAns = ansStr.Trim().ToUpperInvariant();

                if (normalizedAns == "A" || normalizedAns == "1" || normalizedAns == "OPTION A" || normalizedAns == "OPT A") correctIndex = 0;
                else if (normalizedAns == "B" || normalizedAns == "2" || normalizedAns == "OPTION B" || normalizedAns == "OPT B") correctIndex = 1;
                else if (normalizedAns == "C" || normalizedAns == "3" || normalizedAns == "OPTION C" || normalizedAns == "OPT C") correctIndex = 2;
                else if (normalizedAns == "D" || normalizedAns == "4" || normalizedAns == "OPTION D" || normalizedAns == "OPT D") correctIndex = 3;
                else if (string.Equals(ansStr, optA, StringComparison.OrdinalIgnoreCase)) correctIndex = 0;
                else if (string.Equals(ansStr, optB, StringComparison.OrdinalIgnoreCase)) correctIndex = 1;
                else if (string.Equals(ansStr, optC, StringComparison.OrdinalIgnoreCase)) correctIndex = 2;
                else if (string.Equals(ansStr, optD, StringComparison.OrdinalIgnoreCase)) correctIndex = 3;

                if (correctIndex < 0 || correctIndex > 3)
                {
                    errors.Add($"Row {rowNumber}: Correct Option '{ansStr}' is invalid. Please specify A, B, C, or D.");
                    continue;
                }

                // Parse Difficulty
                var difficulty = Difficulty.Medium;
                var normDiff = diffStr.Trim().ToLowerInvariant();
                if (normDiff == "easy" || normDiff == "0") difficulty = Difficulty.Easy;
                else if (normDiff == "hard" || normDiff == "2") difficulty = Difficulty.Hard;
                else difficulty = Difficulty.Medium;

                // Build entities
                var qId = Guid.NewGuid();
                var optIds = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
                var optTexts = new[] { optA, optB, optC, optD };

                var options = new List<QuestionOption>();
                for (int i = 0; i < 4; i++)
                {
                    options.Add(new QuestionOption
                    {
                        Id = optIds[i],
                        QuestionId = qId,
                        OptionText = optTexts[i],
                        DisplayOrder = i + 1
                    });
                }

                var question = new Question
                {
                    Id = qId,
                    Category = string.IsNullOrWhiteSpace(catStr) ? "Quantitative Aptitude" : catStr,
                    SubTopic = string.IsNullOrWhiteSpace(subTopicStr) ? "General" : subTopicStr,
                    Difficulty = difficulty,
                    QuestionText = qText,
                    CorrectAnswerId = optIds[correctIndex],
                    Explanation = explanation,
                    Status = true,
                    Options = options
                };

                validQuestions.Add(question);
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
                FailedCount = errors.Count,
                Errors = errors
            };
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
    }
}
