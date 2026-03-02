using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Extensions
{
    public static partial class SubjectExtensions
    {
        public static async Task<SubjectValidationResponse> CheckSubjectRuleAsync(
            this SubjectRequest model,
            IRepository<Subject> subjectRepo,
            IRepository<Curriculum> curriculumRepo,
            IRepository<MarkType> markTypeRepo,
            IRepository<Mark> markRepo,
            IRepository<MarkColumn> markColumnRepo,
            long? excludeId = null)
        {
            var validationResponse = new SubjectValidationResponse();

            var normalizedName = model.Name.Trim().ToLower();
            var nameDuplicated = await subjectRepo.Query()
                .AnyAsync(s => s.Name.Trim().ToLower() == normalizedName
                            && !s.IsDeleted
                            && (!excludeId.HasValue || s.Id != excludeId));
            if (nameDuplicated)
                validationResponse.AddFieldError(nameof(model.Name), "Subject name already exists.");

            var normalizedCode = model.Code.Trim().ToLower();
            var codeDuplicated = await subjectRepo.Query()
                .AnyAsync(s => s.Code.Trim().ToLower() == normalizedCode
                            && !s.IsDeleted
                            && (!excludeId.HasValue || s.Id != excludeId));
            if (codeDuplicated)
                validationResponse.AddFieldError(nameof(model.Code), "Subject code already exists.");

            if (model.MarkTypes != null && model.MarkTypes.Count > 0)
            {
                var markTypeValidation = await ValidateMarkTypes(model.MarkTypes, markTypeRepo, markRepo, markColumnRepo, excludeId);
                if (!markTypeValidation.IsValid)
                {
                    foreach (var error in markTypeValidation)
                    {
                        validationResponse[error.Key] = error.Value;
                    }
                }
            }

            return validationResponse;
        }

        public static Subject GetSubject(this SubjectRequest model)
        {
            var subject = new Subject
            {
                Name = model.Name,
                Description = model.Description,
                Code = model.Code,
                LearningOutcomes = model.LearningOutcomes,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };

            return subject;
        }

        public static void ToEntity(this SubjectRequest model, Subject entity)
        {
            entity.Name = model.Name;
            entity.Description = model.Description;
            entity.Code = model.Code;
            entity.LearningOutcomes = model.LearningOutcomes;
            entity.UpdatedAt = DateTime.UtcNow;
        }
    }

    public class SubjectValidationResponse : Dictionary<string, string[]>
    {
        public bool IsValid => Count == 0;

        public void AddFieldError(string fieldName, string errorMessage)
        {
            if (ContainsKey(fieldName))
            {
                var existingErrors = this[fieldName].ToList();
                existingErrors.Add(errorMessage);
                this[fieldName] = existingErrors.ToArray();
            }
            else
            {
                this[fieldName] = new[] { errorMessage };
            }
        }

        public static SubjectValidationResponse Success()
        {
            return new SubjectValidationResponse();
        }

        public static SubjectValidationResponse WithFieldError(string fieldName, string errorMessage)
        {
            var response = new SubjectValidationResponse();
            response.AddFieldError(fieldName, errorMessage);
            return response;
        }

        public static SubjectValidationResponse FromModelState(ModelStateDictionary modelState)
        {
            var response = new SubjectValidationResponse();

            foreach (var kvp in modelState)
            {
                if (kvp.Value.Errors.Count > 0)
                {
                    response[kvp.Key] = kvp.Value.Errors.Select(e => e.ErrorMessage).ToArray();
                }
            }

            return response;
        }

        public void MergeModelState(ModelStateDictionary modelState)
        {
            foreach (var kvp in modelState)
            {
                if (kvp.Value.Errors.Count > 0)
                {
                    var errors = kvp.Value.Errors.Select(e => e.ErrorMessage).ToArray();

                    if (ContainsKey(kvp.Key))
                    {
                        var existingErrors = this[kvp.Key].ToList();
                        existingErrors.AddRange(errors);
                        this[kvp.Key] = existingErrors.ToArray();
                    }
                    else
                    {
                        this[kvp.Key] = errors;
                    }
                }
            }
        }
    }

    public static partial class SubjectExtensions
    {
        public static async Task SyncMarkTypes(this SubjectRequest model, Subject entity, IRepository<MarkType> markTypeRepo, IRepository<MarkColumn> markColumnRepo)
        {
            if (model.MarkTypes == null) return;

            var existingMarkTypes = await markTypeRepo.Query()
                .Where(mt => mt.SubjectId == entity.Id)
                .Include(mt => mt.MarkColumns)
                .ToListAsync();

            // Handle updates and new mark types
            foreach (var markTypeData in model.MarkTypes)
            {
                if (markTypeData.Id.HasValue)
                {
                    // Update existing mark type
                    var existingMarkType = existingMarkTypes.FirstOrDefault(mt => mt.Id == markTypeData.Id.Value);
                    if (existingMarkType != null)
                    {
                        existingMarkType.Name = markTypeData.Name;
                        existingMarkType.Description = markTypeData.Description;
                        existingMarkType.PassPercentage = markTypeData.PassPercentage;
                        existingMarkType.IsActive = markTypeData.IsActive;
                        existingMarkType.UpdatedAt = DateTime.UtcNow;

                        // Handle MarkColumn sync for this mark type
                        SyncMarkColumnsForMarkType(markTypeData, existingMarkType, markColumnRepo);
                    }
                }
                else
                {
                    // Add new mark type
                    var newMarkType = new MarkType
                    {
                        Name = markTypeData.Name,
                        Description = markTypeData.Description,
                        PassPercentage = markTypeData.PassPercentage,
                        SubjectId = entity.Id,
                        IsActive = markTypeData.IsActive,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    };
                    markTypeRepo.Add(newMarkType);

                    // Add mark columns if provided
                    if (markTypeData.MarkColumns != null && markTypeData.MarkColumns.Count > 0)
                    {
                        foreach (var columnData in markTypeData.MarkColumns)
                        {
                            var newColumn = new MarkColumn
                            {
                                Name = columnData.Name,
                                Weight = columnData.Weight,
                                MaxScore = columnData.MaxScore,
                                MarkType = newMarkType,
                                DisplayOrder = columnData.DisplayOrder,
                                IsActive = columnData.IsActive,
                                CreatedAt = DateTime.UtcNow,
                                UpdatedAt = DateTime.UtcNow,
                            };
                            markColumnRepo.Add(newColumn);
                        }
                    }
                }
            }

            // Mark mark types for deletion that are not in the request
            var requestMarkTypeIds = model.MarkTypes.Where(mt => mt.Id.HasValue).Select(mt => mt.Id!.Value);
            var markTypesToDeactivate = existingMarkTypes.Where(mt => !requestMarkTypeIds.Contains(mt.Id));
            
            foreach (var markType in markTypesToDeactivate)
            {
                markType.IsActive = false;
                markType.UpdatedAt = DateTime.UtcNow;
            }
        }

        private static void SyncMarkColumnsForMarkType(MarkTypeData markTypeData, MarkType existingMarkType, IRepository<MarkColumn> markColumnRepo)
        {
            if (markTypeData.MarkColumns == null) return;

            var existingColumns = existingMarkType.MarkColumns?.ToList() ?? new List<MarkColumn>();

            // Handle updates and new columns
            foreach (var columnData in markTypeData.MarkColumns)
            {
                if (columnData.Id.HasValue)
                {
                    // Update existing column
                    var existingColumn = existingColumns.FirstOrDefault(ec => ec.Id == columnData.Id.Value);
                    if (existingColumn != null)
                    {
                        existingColumn.Name = columnData.Name;
                        existingColumn.Weight = columnData.Weight;
                        existingColumn.MaxScore = columnData.MaxScore;
                        existingColumn.DisplayOrder = columnData.DisplayOrder;
                        existingColumn.IsActive = columnData.IsActive;
                        existingColumn.UpdatedAt = DateTime.UtcNow;
                    }
                }
                else
                {
                    // Add new column
                    var newColumn = new MarkColumn
                    {
                        Name = columnData.Name,
                        Weight = columnData.Weight,
                        MaxScore = columnData.MaxScore,
                        MarkTypeId = existingMarkType.Id,
                        DisplayOrder = columnData.DisplayOrder,
                        IsActive = columnData.IsActive,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    };
                    markColumnRepo.Add(newColumn);
                }
            }

            // Mark columns for deletion that are not in the request
            var requestColumnIds = markTypeData.MarkColumns.Where(mc => mc.Id.HasValue).Select(mc => mc.Id!.Value);
            var columnsToDeactivate = existingColumns.Where(ec => !requestColumnIds.Contains(ec.Id));
            
            foreach (var column in columnsToDeactivate)
            {
                column.IsActive = false;
                column.UpdatedAt = DateTime.UtcNow;
            }
        }

        private static async Task<SubjectValidationResponse> ValidateMarkTypes(
            List<MarkTypeData> markTypes, 
            IRepository<MarkType> markTypeRepo,
            IRepository<Mark> markRepo,
            IRepository<MarkColumn> markColumnRepo,
            long? subjectId = null)
        {
            var validationResponse = new SubjectValidationResponse();

            // Check for duplicate names within the mark types
            var duplicateNames = markTypes
                .GroupBy(mt => mt.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key);
            if (duplicateNames.Any())
                validationResponse.AddFieldError("MarkTypes", $"Duplicate mark type names found: {string.Join(", ", duplicateNames)}");

            // Validate each mark type
            for (int i = 0; i < markTypes.Count; i++)
            {
                var markType = markTypes[i];

                // If updating, check if any marks exist for students (prevent update)
                if (markType.Id.HasValue && subjectId.HasValue)
                {
                    var hasMarks = await markRepo.Query()
                        .Include(m => m.MarkColumn)
                        .AnyAsync(m => m.MarkColumn.MarkTypeId == markType.Id.Value);
                    if (hasMarks)
                        validationResponse.AddFieldError($"MarkTypes[{i}]", "Cannot update mark type because marks have been created for students.");
                }

                // Validate MarkColumns if provided
                if (markType.MarkColumns != null && markType.MarkColumns.Count > 0)
                {
                    var columnValidation = await ValidateMarkColumns(markType.MarkColumns, markColumnRepo, markType.Id);
                    if (!columnValidation.IsValid)
                    {
                        foreach (var error in columnValidation)
                        {
                            validationResponse.AddFieldError($"MarkTypes[{i}].{error.Key}", string.Join(" ", error.Value));
                        }
                    }
                }
            }

            return validationResponse;
        }

        private static async Task<SubjectValidationResponse> ValidateMarkColumns(
            List<MarkColumnData> markColumns, 
            IRepository<MarkColumn> markColumnRepo,
            long? markTypeId = null)
        {
            var validationResponse = new SubjectValidationResponse();

            // Check total weight must equal exactly 100%
            var totalWeight = markColumns.Sum(mc => mc.Weight);
            if (Math.Abs(totalWeight - 100) > 0.01) // Allow small floating point precision errors
                validationResponse.AddFieldError("MarkColumns", $"Total weight of mark columns must equal 100%. Current total: {totalWeight}%");

            // Check for duplicate names within the columns
            var duplicateNames = markColumns
                .GroupBy(mc => mc.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key);
            if (duplicateNames.Any())
                validationResponse.AddFieldError("MarkColumns", $"Duplicate column names found: {string.Join(", ", duplicateNames)}");

            // Check for duplicate display orders
            var duplicateOrders = markColumns
                .GroupBy(mc => mc.DisplayOrder)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key);
            if (duplicateOrders.Any())
                validationResponse.AddFieldError("MarkColumns", $"Duplicate display orders found: {string.Join(", ", duplicateOrders)}");

            // If updating, check existing columns that would conflict
            if (markTypeId.HasValue)
            {
                var existingColumns = await markColumnRepo.Query()
                    .Where(mc => mc.MarkTypeId == markTypeId.Value && mc.IsActive)
                    .ToListAsync();

                var updatingColumnIds = markColumns.Where(mc => mc.Id.HasValue).Select(mc => mc.Id!.Value);
                
                // Only include existing columns that are NOT being updated or deleted
                // Columns not in the request will be deactivated, so exclude them from weight calculation
                var remainingExistingColumns = existingColumns.Where(ec => !updatingColumnIds.Contains(ec.Id));
                
                // Don't include weight of columns that will be deactivated
                var totalExistingWeight = 0.0;
                
                var newColumnsWeight = markColumns.Where(mc => !mc.Id.HasValue).Sum(mc => mc.Weight);
                var updatingColumnsWeight = markColumns.Where(mc => mc.Id.HasValue).Sum(mc => mc.Weight);
                var totalCombinedWeight = totalExistingWeight + newColumnsWeight + updatingColumnsWeight;

                if (Math.Abs(totalCombinedWeight - 100) > 0.01) // Allow small floating point precision errors
                    validationResponse.AddFieldError("MarkColumns", $"Total weight including existing columns must equal 100%. Current total: {totalCombinedWeight}%");
            }

            return validationResponse;
        }
    }
}
