
namespace InsightX.API.Models
{
    public class CleaningResult
    {
        public int OriginalRows { get; set; }

        public int RemainingRows { get; set; }

        public int RemovedDuplicates { get; set; }

        public int EmptyRowsRemoved { get; set; }

        public string Message { get; set; } = string.Empty;
    }
}
