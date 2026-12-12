using System.Text.Json.Serialization;

namespace InsightX.API.Models
{
    public class Dataset
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string FileName { get; set; } = string.Empty;

        public string StoredFileName { get; set; } = string.Empty;

        public string FileType { get; set; } = string.Empty;

        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

        public long FileSize { get; set; }

        // Set by the API from the authenticated user, never trusted from a request.
        [JsonIgnore]
        public string? OwnerId { get; set; }
    }
}
