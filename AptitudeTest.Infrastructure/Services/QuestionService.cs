using AptitudeTest.Domain.Entities;
using AptitudeTest.Shared.Interfaces;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Infrastructure.Data;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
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

        public async Task<IEnumerable<QuestionResponseDto>> GetAllQuestionsAsync()
        {
            var questions = await _context.Questions
                .Include(q => q.Options)
                .ToListAsync();

            return _mapper.Map<IEnumerable<QuestionResponseDto>>(questions);
        }

        public async Task<QuestionResponseDto> CreateQuestionAsync(QuestionCreateDto dto)
        {
            var question = _mapper.Map<Question>(dto);
            question.Id = Guid.NewGuid();
            
            // Add options
            for (int i = 0; i < dto.Options.Count; i++)
            {
                var option = new QuestionOption
                {
                    Id = Guid.NewGuid(),
                    OptionText = dto.Options[i],
                    DisplayOrder = i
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
    }
}
