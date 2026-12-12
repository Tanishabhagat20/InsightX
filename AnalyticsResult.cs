
namespace InsightX.API.Models
{
    public class AnalyticsResult
    {
        public int TotalRecords { get; set; }

        public decimal TotalSales { get; set; }

        public decimal TotalQuantity { get; set; }

        public decimal AverageSale { get; set; }

        public decimal HighestSale { get; set; }

        public decimal LowestSale { get; set; }
    }
}
