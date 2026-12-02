using AutoMapper;
using Business;
using Business.Repository;
using Business.Services;
using Core.Dtos;
using Core.Dtos.DataTable;
using Core.Enums;
using Core.Models;
using Core.Translations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using System.Data;

namespace API.Controllers
{
    [ApiController]
    //[Authorize]
    [Route("api/[controller]")]
    public class GenericController<TEntity, TEntityDto, TEntityAddDto> : ControllerBase
        where TEntity : class
        where TEntityDto : class
        where TEntityAddDto : class
    {
        private readonly IDataService _dataService;
        private readonly IMapper _mapper;
        private readonly IStringLocalizer _localizer;
        //private readonly ILogger<TEntityController> _logger;
        public GenericController(IDataService dataService, IMapper mapper, IStringLocalizer localizer)//, ILogger<TEntityController> logger)
        {
            //_logger = logger;
            _dataService = dataService;
            _mapper = mapper;
            _localizer = localizer;
        }


        // GET: api/controller/5
        [HttpGet("{id}")]
        public virtual async Task<ActionResult<ApiResponse<TEntityDto>>> Get(string? id)
        {
            if (!IsUserAuthorized("View"))
                return new ApiResponse<TEntityDto>().SetErrorResponse(_localizer[TranslationKeys.User_is_not_authorized_to_perform_this_action]);

            TEntity? entity = await _dataService.GetGenericRepository<TEntity>().FilterByColumnEquals("Id", id).FirstOrDefaultAsync();
            TEntityDto entityDto = _mapper.Map<TEntityDto>(entity);
            if (entityDto == null)
            {
                string className = typeof(TEntity).Name;
                return new ApiResponse<TEntityDto>().SetErrorResponse(_localizer[TranslationKeys.Requested_0_not_found, className]);
            }

            return new ApiResponse<TEntityDto>().SetSuccessResponse(entityDto);
        }

        // POST: api/controller
        [HttpPost]
        public virtual async Task<ActionResult<ApiResponse<List<TEntity>>>> Post([FromBody] List<TEntityAddDto> entityDtos)
        {
            string className = typeof(TEntity).Name;

            if (!IsUserAuthorized("Add"))
                return new ApiResponse<List<TEntity>>().SetErrorResponse(_localizer[TranslationKeys.User_is_not_authorized_to_perform_this_action]);

            //if (entityDtos.Count() == 0)
            //    return BadRequest(new ApiResponse<List<TEntity>>().SetErrorResponse(_localizer[TranslationKeys.Invalid_data_provided]));

            foreach (var entityDto in entityDtos)
                if (CustomValidatePOST(entityDto, out string[] errors))
                    return BadRequest(new ApiResponse<TEntity>().SetErrorResponse(errors));

            List<TEntity> entities = _mapper.Map<List<TEntity>>(entityDtos);

            await BeforeAddAsync(entities);

            int result = await _dataService.GetGenericRepository<TEntity>().AddRangeAsync(entities);
            if (result <= 0)
                return new ApiResponse<List<TEntity>>().SetErrorResponse(_localizer[TranslationKeys.An_error_occurred_while_creating_the_entity]);

            return new ApiResponse<List<TEntity>>().SetSuccessResponse(entities, _localizer[TranslationKeys._0_updated_successfully, className]);
        }

        // PUT: api/controller/5
        [HttpPut("{id}")]
        public virtual async Task<ActionResult<ApiResponse<TEntity>>> Put(string? id, [FromBody] TEntityDto entityDto)
        {
            if (!IsUserAuthorized("Edit"))
                return new ApiResponse<TEntity>().SetErrorResponse(_localizer[TranslationKeys.User_is_not_authorized_to_perform_this_action]);

            string className = typeof(TEntity).Name;

            //if (!ModelState.IsValid)
            //    return new ApiResponse<TEntity>().SetErrorResponse(_localizer[TranslationKeys.Invalid_data_provided]);

            if (CustomValidatePUT(entityDto, out string[] errors))
                return BadRequest(new ApiResponse<TEntity>().SetErrorResponse(errors));

            TEntity entity = _mapper.Map<TEntity>(entityDto);


            TEntity? existingEntity = await _dataService.GetGenericRepository<TEntity>().FilterByColumnEquals("Id", id).FirstOrDefaultAsync();
            if (existingEntity == null)
                return new ApiResponse<TEntity>().SetErrorResponse(_localizer[TranslationKeys.Requested_0_not_found, className]);

            _dataService.Update(entity);
            return new ApiResponse<TEntity>().SetSuccessResponse(entity, _localizer[TranslationKeys._0_updated_successfully, className]);
        }

        // DELETE: api/controller/5
        [HttpDelete("{id}")]
        public virtual async Task<ActionResult<ApiResponse<TEntity>>> Delete(string? id)
        {
            if (!IsUserAuthorized("Delete"))
                return new ApiResponse<TEntity>().SetErrorResponse(_localizer[TranslationKeys.User_is_not_authorized_to_perform_this_action]);

            string className = typeof(TEntity).Name;
            TEntity? entity = await _dataService.GetGenericRepository<TEntity>().FilterByColumnEquals("Id", id).FirstOrDefaultAsync();
            if (entity == null)
            {
                return new ApiResponse<TEntity>().SetErrorResponse(_localizer[TranslationKeys.Requested_0_not_found, className]);
            }

            if (CustomValidateDELETE(entity, out string[] errors))
                return BadRequest(new ApiResponse<TEntity>().SetErrorResponse(errors));


            int result = await _dataService.GetGenericRepository<TEntity>().RemoveAsync(entity);
            if (result != 1)
                return new ApiResponse<TEntity>().SetErrorResponse(_localizer[TranslationKeys.An_error_occurred_while_deleting_the_entity]);

            return new ApiResponse<TEntity>().SetSuccessResponse(entity, _localizer[TranslationKeys._0_deleted_successfully, className]);
        }






        // POST: api/controller/GetDataTable
        [HttpPost("GetDataTable")]
        public virtual async Task<ApiResponse<DataTableDto<TEntityDto>>> GetDataTable([FromBody] DataTableDto<TEntityDto> dataTable)
        {
            // Fields the derived controller already sorted/filtered itself inside
            // DataTableQueryUpdate. They are not columns on TEntity, so the
            // reflection-based helpers below would throw on them.
            HashSet<string> handledFields = GetHandledDataTableFields();

            // Every other name comes from the request and goes on to the helpers below, so it
            // has to be a value column of the row itself (DataTableFields). Those that do
            // nothing - a cleared box - are not looked at.
            if (dataTable.Sorts.Any(x => !handledFields.Contains(x.FieldName) && !DataTableFields.IsAllowed<TEntity>(x.FieldName))
                || dataTable.Filters.Any(x => !handledFields.Contains(x.FieldName) && DataTableFields.IsApplied(x) && !DataTableFields.IsAllowed<TEntity>(x.FieldName)))
                return new ApiResponse<DataTableDto<TEntityDto>>().SetErrorResponse(_localizer[TranslationKeys.Invalid_data_provided]);

            var query = _dataService.GetGenericRepository<TEntity>();
            DataTableQueryUpdate(query, dataTable);

            // Handle Sorting of DataTable.
            List<DataTableSortDto> sorts = dataTable.Sorts
                .Where(x => !handledFields.Contains(x.FieldName))
                .ToList();

            if (sorts.Count() > 0)
            {
                // Create the first OrderBy().
                DataTableSortDto? dataTableSort = sorts.First();
                string fieldName = dataTableSort.FieldName.Substring(0, 1).ToUpper() + dataTableSort.FieldName.Substring(1, dataTableSort.FieldName.Length - 1);

                if (dataTableSort.Order > 0)
                    query.OrderBy(fieldName, OrderDirectionEnum.ASCENDING);
                else if (dataTableSort.Order < 0)
                    query.OrderBy(fieldName, OrderDirectionEnum.DESCENDING);

                // Create the rest OrderBy methods as ThenBy() if any.
                foreach (var sortInfo in sorts.Skip(1))
                {
                    fieldName = sortInfo.FieldName.Substring(0, 1).ToUpper() + sortInfo.FieldName.Substring(1, sortInfo.FieldName.Length - 1);
                    if (dataTableSort.Order > 0)
                        query.ThenBy(fieldName, OrderDirectionEnum.ASCENDING);
                    else if (dataTableSort.Order < 0)
                        query.ThenBy(fieldName, OrderDirectionEnum.DESCENDING);
                }
            }

            foreach (var filter in dataTable.Filters)
            {
                if (handledFields.Contains(filter.FieldName))
                    continue;

                string fieldName = filter.FieldName.Substring(0, 1).ToUpper() + filter.FieldName.Substring(1, filter.FieldName.Length - 1);

                // Empty means the box was cleared, and "contains nothing" matches every
                // row anyway - so it is skipped rather than normalising the whole table
                // to reach the same answer.
                if (!string.IsNullOrEmpty(filter.Value) && filter.FilterType == DataTableFiltersEnum.contains)
                    query.FilterByColumnContains(filter.FieldName, filter.Value);

                if (filter.Value != null && filter.FilterType == DataTableFiltersEnum.equals)
                    if (filter.FieldName == "UserId")
                        query.FilterByColumnEquals(filter.FieldName, new Guid(filter.Value));
                    else
                        query.FilterByColumnEquals(filter.FieldName, filter.Value != "null" ? filter.Value : null);

                if (filter.Value != null && filter.FilterType == DataTableFiltersEnum.notEquals)
                    query.FilterByColumnNotEquals(filter.FieldName, filter.Value != "null" ? filter.Value : null);

                if (filter.Values?.Count() > 0 && filter.FilterType == DataTableFiltersEnum.@in)
                    query.FilterByColumnIn(filter.FieldName, filter.Values);

                if (filter.Values?.Count() == 2 && filter.FilterType == DataTableFiltersEnum.between)
                    query.FilterByColumnDateBetween(filter.FieldName, filter.Values[0], filter.Values[1]);

                //if (filter.FilterType == DataTableFiltersEnum.custom)
            }


            // Handle Pagging of DataTable.
            int skip = dataTable.Page * dataTable.Rows;
            int take = dataTable.Rows;
            query.AddPagging(skip, take);



            // Retrieve Data.
            List<TEntity> result = await query.ToListAsync();
            List<TEntityDto> resultDto = _mapper.Map<List<TEntityDto>>(result);

            // ToListAsync disposes the query, so the count below builds a fresh one and
            // the filters have to go on again - that is what the loop underneath is for.
            // The derived controller's work has to be repeated for the same reason, or
            // the total ignores it: wrong page counts, and a row count that gives away
            // how much a member is not allowed to see.
            DataTableQueryUpdate(query, dataTable);

            foreach (var filter in dataTable.Filters)
            {
                if (handledFields.Contains(filter.FieldName))
                    continue;

                string fieldName = filter.FieldName.Substring(0, 1).ToUpper() + filter.FieldName.Substring(1, filter.FieldName.Length - 1);

                // Empty means the box was cleared, and "contains nothing" matches every
                // row anyway - so it is skipped rather than normalising the whole table
                // to reach the same answer.
                if (!string.IsNullOrEmpty(filter.Value) && filter.FilterType == DataTableFiltersEnum.contains)
                    query.FilterByColumnContains(filter.FieldName, filter.Value);

                if (filter.Value != null && filter.FilterType == DataTableFiltersEnum.equals)
                    if (filter.FieldName == "UserId")
                        query.FilterByColumnEquals(filter.FieldName, new Guid(filter.Value));
                    else
                        query.FilterByColumnEquals(filter.FieldName, filter.Value != "null" ? filter.Value : null);

                if (filter.Value != null && filter.FilterType == DataTableFiltersEnum.notEquals)
                    query.FilterByColumnNotEquals(filter.FieldName, filter.Value != "null" ? filter.Value : null);

                if (filter.Values?.Count() > 0 && filter.FilterType == DataTableFiltersEnum.@in)
                    query.FilterByColumnIn(filter.FieldName, filter.Values);

                if (filter.Values?.Count() == 2 && filter.FilterType == DataTableFiltersEnum.between)
                    query.FilterByColumnDateBetween(filter.FieldName, filter.Values[0], filter.Values[1]);
            }


            int rowCount = await query.CountAsync();
            int totalRecords = rowCount;

            await DataTableResultUpdate(result, resultDto);

            dataTable.Data = resultDto;
            dataTable.TotalRecords = totalRecords;
            dataTable.PageCount = (int)Math.Ceiling((double)totalRecords / dataTable.Rows);

            return new ApiResponse<DataTableDto<TEntityDto>>().SetSuccessResponse(dataTable);
        }



        protected virtual bool CustomValidatePOST(TEntityAddDto entity, out string[] errors)
        {
            errors = Array.Empty<string>();
            return false;
        }
        // Last look at the rows before they are written, for anything the controller has
        // to fill in itself rather than take from the caller. Nothing by default.
        protected virtual Task BeforeAddAsync(List<TEntity> entities)
        {
            return Task.CompletedTask;
        }

        protected virtual bool CustomValidatePUT(TEntityDto entity, out string[] errors)
        {
            errors = Array.Empty<string>();
            return false;
        }
        protected virtual bool CustomValidateDELETE(TEntity entity, out string[] errors)
        {
            errors = Array.Empty<string>();
            return false;
        }

        protected virtual void DataTableQueryUpdate(IGenericRepository<TEntity> query, DataTableDto<TEntityDto> dataTable)
        {
        }

        // Field names the derived controller sorts or filters itself in DataTableQueryUpdate,
        // for values that are not columns on TEntity (counts, EXISTS, aggregates over children).
        // GetDataTable skips these so its reflection-based helpers never see them.
        protected virtual HashSet<string> GetHandledDataTableFields()
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        // Runs after the rows are mapped, for DTO values that are not columns on TEntity
        // and cannot be produced by AutoMapper alone. The two lists are index-aligned.
        protected virtual Task DataTableResultUpdate(List<TEntity> entities, List<TEntityDto> entityDtos)
        {
            return Task.CompletedTask;
        }


        // The caller's own id, from the "Id" claim the token carries.
        protected Guid? GetCallerId()
        {
            string? rawId = User.FindFirst("Id")?.Value;
            return Guid.TryParse(rawId, out Guid callerId) ? callerId : null;
        }

        // Row-level guard for the grids of anything a member owns. GetDataTable takes
        // its filters from the request body, so a client-side filter is a convenience
        // and never a fence. Null means the caller holds the admin claim and may see
        // everyone. Guid.Empty when the token carries no id - matches nothing, which
        // is the safe way to fail.
        protected Guid? GetScopeToCallerId(string adminViewClaim)
        {
            if (User.HasClaim("Permission", adminViewClaim))
                return null;

            return GetCallerId() ?? Guid.Empty;
        }

        protected virtual bool IsUserAuthorized(string action)
        {
            string controllerName = ControllerContext.ActionDescriptor.ControllerName;
            string claimName = controllerName + "_" + action;
            bool hasClaim = User.HasClaim("Permission", claimName);
            var claims = User.Claims.Select(c => new { c.Type, c.Value }).ToList();
            return hasClaim;
        }
    }
}