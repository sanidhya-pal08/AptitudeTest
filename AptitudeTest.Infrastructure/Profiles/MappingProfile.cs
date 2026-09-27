using AptitudeTest.Domain.Entities;
using AptitudeTest.Shared.DTOs;
using AutoMapper;

namespace AptitudeTest.Infrastructure.Profiles
{
    public class MappingProfile : Profile
    {
        public MappingProfile()
        {
            // Auth Mappings
            CreateMap<RegisterRequestDto, User>()
                .ForMember(dest => dest.UserName, opt => opt.MapFrom(src => src.Email));
            // Question Mappings
            CreateMap<Question, QuestionResponseDto>();
            CreateMap<QuestionOption, QuestionOptionDto>();
            
            // For CreateDto to Entity, ignore properties we generate dynamically (like Id)
            CreateMap<QuestionCreateDto, Question>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.Status, opt => opt.Ignore())
                .ForMember(dest => dest.CorrectAnswerId, opt => opt.Ignore())
                .ForMember(dest => dest.Options, opt => opt.Ignore());

            // Test Mappings
            CreateMap<Test, TestResponseDto>();
        }
    }
}


