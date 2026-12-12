
namespace InsightX.API.Models
{
    public class AnomalyResult
    {
        public int TotalRecords { get; set; }

        public decimal Q1 { get; set; }

        public decimal Q3 { get; set; }

        public decimal IQR { get; set; }

        public decimal LowerBound { get; set; }

        public decimal UpperBound { get; set; }

        public int AnomalyCount { get; set; }

        public List<SalesAnomaly> Anomalies { get; set; } = new();
    }

    public class SalesAnomaly
    {
        public string Date { get; set; } = string.Empty;

        public string Product { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public decimal Sales { get; set; }
    }
}
