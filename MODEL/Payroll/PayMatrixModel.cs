using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace hrmsAPI.MODEL.Payroll
{
    public class PostPayMatrixModel
    {
        [Required]
        [MaxLength(20)]
        public string LevelCode { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Cell number must be greater than zero.")]
        public int CellNo { get; set; }

        [Range(0.01, double.MaxValue, ErrorMessage = "Sanctioned amount must be greater than zero.")]
        public decimal SanctionedAmount { get; set; }

        [Required]
        public DateTime EffectiveFrom { get; set; }

        [Required]
        [MaxLength(60)]
        public string OrderNo { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
    }

    public class UpdatePayMatrixModel
    {
        [Range(0.01, double.MaxValue, ErrorMessage = "Sanctioned amount must be greater than zero.")]
        public decimal SanctionedAmount { get; set; }

        [Required]
        public DateTime EffectiveFrom { get; set; }

        public DateTime? EffectiveTo { get; set; }

        [Required]
        [MaxLength(60)]
        public string OrderNo { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
    }

    public class GetPayMatrixModel
    {
        public long PayMatrixId { get; set; }
        public string LevelCode { get; set; } = string.Empty;
        public int CellNo { get; set; }
        public decimal SanctionedAmount { get; set; }
        public DateTime EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public string OrderNo { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool IsCurrentlyEffective { get; set; }
    }

    public class PayMatrixFilterModel
    {
        public string? Search { get; set; }
        public string? LevelCode { get; set; }
        public bool? IsActive { get; set; }
        public string? EffectiveScope { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    public class PayMatrixListResponse
    {
        public int TotalRecords { get; set; }
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public List<GetPayMatrixModel> Data { get; set; } = [];
    }

    public class PayMatrixSummaryModel
    {
        public int TotalCells { get; set; }
        public int ActiveCells { get; set; }
        public int InactiveCells { get; set; }
        public int CurrentlyEffective { get; set; }
        public int DistinctLevels { get; set; }
    }

    public class PayMatrixResponseModel
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public long PayMatrixId { get; set; }
    }

    public class PayLevelLookupModel
    {
        public long PayLevelId { get; set; }
        public string LevelCode { get; set; } = string.Empty;
        public string LevelName { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public int NextCellNo { get; set; }
    }

    public class NextPayMatrixCellModel
    {
        public string LevelCode { get; set; } = string.Empty;
        public int NextCellNo { get; set; }
    }
}
