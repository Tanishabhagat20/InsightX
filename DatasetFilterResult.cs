
namespace InsightX.API.Models
{
    public class DatasetFilterResult
    {
        public int MatchingRows { get; set; }

        public decimal TotalSales { get; set; }

        public decimal TotalQuantity { get; set; }

        public decimal AverageSale { get; set; }

        public string? AppliedCategory { get; set; }

        public DateTime? StartDate { get; set; }

        public DateTime? EndDate { get; set; }

        public List<FilteredSalesRow> Rows { get; set; } = new();
    }

    public class FilteredSalesRow
    {
        public string Date { get; set; } = string.Empty;

        public string Product { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public decimal Sales { get; set; }

        public decimal Quantity { get; set; }
    }
}
