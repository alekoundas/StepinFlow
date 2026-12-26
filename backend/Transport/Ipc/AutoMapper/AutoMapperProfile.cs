using AutoMapper;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Ipc.AutoMapper
{
    internal class AutoMapperProfile : Profile
    {
        // Entity -> Dto maps are free to carry navigations, the JSON serializer handles the cycles.
        //
        // Dto -> Entity maps must NEVER carry them: the client round-trips whatever the get handler
        // returned, so a populated navigation would make EF re-insert or overwrite unrelated rows.
        // Handlers own child collections explicitly instead.
        public AutoMapperProfile()
        {
            // DiscordBot
            CreateMap<DiscordBot, DiscordBotDto>();
            CreateMap<DiscordBotDto, DiscordBot>()
                .ForMember(x => x.CreatedOn, o => o.Ignore())
                .ForMember(x => x.FlowSteps, o => o.Ignore());

            // Flow
            CreateMap<Flow, FlowDto>();
            // PublicId is the flow's identity in its script, given once when it is created.
            CreateMap<FlowDto, Flow>()
                .ForMember(x => x.PublicId, o => o.Ignore())
                .ForMember(x => x.CreatedOn, o => o.Ignore())
                .ForMember(x => x.FlowSteps, o => o.Ignore())
                .ForMember(x => x.FlowAreas, o => o.Ignore())
                .ForMember(x => x.FlowPoints, o => o.Ignore())
                .ForMember(x => x.FlowInputs, o => o.Ignore());

            // FlowInput
            // A secret's value goes in and never comes back out.
            CreateMap<FlowInput, FlowInputDto>()
                .ForMember(x => x.HasSecretValue, o => o.MapFrom(x => x.SecretValue.Length > 0))
                .ForMember(x => x.NewSecretValue, o => o.Ignore());
            CreateMap<FlowInputDto, FlowInput>()
                .ForMember(x => x.CreatedOn, o => o.Ignore())
                .ForMember(x => x.Flow, o => o.Ignore())
                .ForMember(x => x.SecretValue, o => o.MapFrom(x => x.NewSecretValue));

            // FlowStep
            CreateMap<FlowStep, FlowStepDto>();
            CreateMap<FlowStepDto, FlowStep>()
                .ForMember(x => x.CreatedOn, o => o.Ignore())
                .ForMember(x => x.Flow, o => o.Ignore())
                .ForMember(x => x.SubFlow, o => o.Ignore())
                .ForMember(x => x.DiscordBot, o => o.Ignore())
                .ForMember(x => x.FlowArea, o => o.Ignore())
                .ForMember(x => x.FlowPoint, o => o.Ignore())
                .ForMember(x => x.FlowPointEnd, o => o.Ignore())
                .ForMember(x => x.ParentFlowStep, o => o.Ignore())
                .ForMember(x => x.FlowStepReference, o => o.Ignore())
                .ForMember(x => x.FlowStepReferenceEnd, o => o.Ignore())
                .ForMember(x => x.ChildrenFlowSteps, o => o.Ignore())
                .ForMember(x => x.FlowStepReferences, o => o.Ignore())
                .ForMember(x => x.FlowStepReferencesEnd, o => o.Ignore())
                .ForMember(x => x.FlowStepTemplates, o => o.Ignore());

            // FlowArea
            CreateMap<FlowArea, FlowAreaDto>()
                .ForMember(x => x.FlowStepsCount, o => o.MapFrom(x => x.FlowSteps.Count()));
            CreateMap<FlowAreaDto, FlowArea>()
                .ForMember(x => x.CreatedOn, o => o.Ignore())
                .ForMember(x => x.Flow, o => o.Ignore())
                .ForMember(x => x.FlowSteps, o => o.Ignore());

            // FlowPoint
            CreateMap<FlowPoint, FlowPointDto>()
                .ForMember(x => x.FlowStepsCount, o => o.MapFrom(x => x.FlowSteps.Count() + x.EndFlowSteps.Count()));
            CreateMap<FlowPointDto, FlowPoint>()
                .ForMember(x => x.CreatedOn, o => o.Ignore())
                .ForMember(x => x.Flow, o => o.Ignore())
                .ForMember(x => x.FlowSteps, o => o.Ignore())
                .ForMember(x => x.EndFlowSteps, o => o.Ignore());

            // FlowTemplate
            CreateMap<FlowTemplate, FlowTemplateDto>()
                .ForMember(x => x.FlowStepsCount, o => o.MapFrom(x => x.FlowStepTemplates.Count()));
            CreateMap<FlowTemplateDto, FlowTemplate>()
                .ForMember(x => x.CreatedOn, o => o.Ignore())
                .ForMember(x => x.Flow, o => o.Ignore())
                .ForMember(x => x.Thumbnail, o => o.Ignore())
                .ForMember(x => x.FlowStepTemplates, o => o.Ignore());

            // FlowStepTemplate
            CreateMap<FlowStepTemplate, FlowStepTemplateDto>();
            CreateMap<FlowStepTemplateDto, FlowStepTemplate>()
                .ForMember(x => x.CreatedOn, o => o.Ignore())
                .ForMember(x => x.FlowStep, o => o.Ignore());
        }
    }
}
