using AutoMapper;
using Business.Services;
using Core.Dtos;
using Core.Dtos.DataTable;
using Core.Dtos.TrainGroupParticipantUnavailableDate;
using Core.Dtos.TrainGroupUnavailableDate;
using Core.Models;
using Core.Translations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace API.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    public class TrainGroupUnavailableDatesController : GenericController<TrainGroupUnavailableDate, TrainGroupUnavailableDateDto, TrainGroupUnavailableDateAddDto>
    {
        private readonly IDataService _dataService;
        private readonly IMapper _mapper;
        private readonly IStringLocalizer _localizer;

        public TrainGroupUnavailableDatesController(
            IDataService dataService,
            IMapper mapper,
            IStringLocalizer localizer) : base(dataService, mapper, localizer)
        {
            _dataService = dataService;
            _mapper = mapper;
            _localizer = localizer;
        }

        // Calling a session off, or back on, is a change to the group: whoever may edit
        // groups may do it. It used to be open to every member.
        protected override bool IsUserAuthorized(string action)
        {
            return User.HasClaim("Permission", action == "View" ? "TrainGroups_View" : "TrainGroups_Edit");
        }

        // POST: api/TrainGroupUnavailableDates/GetDataTable
        // No page lists them on their own; they come with their group. Reading them takes
        // the same as reading one, where it used to take nothing.
        public override async Task<ApiResponse<DataTableDto<TrainGroupUnavailableDateDto>>> GetDataTable([FromBody] DataTableDto<TrainGroupUnavailableDateDto> dataTable)
        {
            if (!IsUserAuthorized("View"))
                return new ApiResponse<DataTableDto<TrainGroupUnavailableDateDto>>().SetErrorResponse(_localizer[TranslationKeys.User_is_not_authorized_to_perform_this_action]);

            return await base.GetDataTable(dataTable);
        }
    }
}
