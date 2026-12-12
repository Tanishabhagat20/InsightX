
namespace InsightX.API.Models
{
    public class ChartAnalyticsResult
    {
        public List<CategorySalesResult> SalesByCategory { get; set; } = new();

        public List<DailySalesResult> SalesByDate { get; set; } = new();
    }

    public class CategorySalesResult
    {
        public string Category { get; set; } = string.Empty;

        public decimal TotalSales { get; set; }
    }

    public class DailySalesResult
    {
        public string Date { get; set; } = string.Empty;

        public decimal TotalSales { get; set; }
    }
}
