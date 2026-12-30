using AptitudeTest.Domain.Entities;
using AptitudeTest.Shared.DTOs;
using AutoMapper;

namespace AptitudeTest.API.Controllers
{
    public class MappingProfile : Profile
    {
        public MappingProfile()
        {
            // Auth Mappings: TenantId must NEVER be blindly bound from caller DTO
            CreateMap<RegisterRequestDto, User>()
                .ForMember(dest => dest.UserName, opt => opt.MapFrom(src => src.Email))
                .ForMember(dest => dest.TenantId, opt => opt.Ignore());

            // Question Mappings
            CreateMap<Question, QuestionResponseDto>()
                .ForMember(dest => dest.IsGlobal, opt => opt.Ignore())
                .ForMember(dest => dest.IsModifiedFromGlobal, opt => opt.Ignore())
                .ForMember(dest => dest.IsEditableByCurrentTenant, opt => opt.Ignore());
            CreateMap<QuestionOption, QuestionOptionDto>();

            // For CreateDto to Entity, ignore server-controlled properties
            CreateMap<QuestionCreateDto, Question>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.TenantId, opt => opt.Ignore())
                .ForMember(dest => dest.ParentGlobalQuestionId, opt => opt.Ignore())
                .ForMember(dest => dest.IsDeletedOverride, opt => opt.Ignore())
                .ForMember(dest => dest.Status, opt => opt.Ignore())
                .ForMember(dest => dest.CorrectAnswerId, opt => opt.Ignore())
                .ForMember(dest => dest.Options, opt => opt.Ignore());

            // Test Mappings
            CreateMap<Test, TestResponseDto>();
        }
    }
}
