
namespace InsightX.API.Models
{
    public class DataProfile
    {
        public int TotalRows { get; set; }

        public int TotalColumns { get; set; }

        public int DuplicateRows { get; set; }

        public Dictionary<string, int> MissingValues { get; set; } = new();

        public Dictionary<string, string> ColumnTypes { get; set; } = new();

        public Dictionary<string, double> NumericStatistics { get; set; } = new();
    }
}
