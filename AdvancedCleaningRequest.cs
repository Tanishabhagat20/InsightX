
namespace InsightX.API.Models
{
    public class AdvancedCleaningRequest
    {
        public string MissingValueStrategy { get; set; } = "keep";

        public string FillValue { get; set; } = "0";

        public bool RemoveDuplicates { get; set; } = true;

        public bool TrimWhitespace { get; set; } = true;
    }
}
