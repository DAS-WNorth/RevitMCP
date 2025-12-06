using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace RevitBridge
{
    /// <summary>
    /// Represents a single API documentation entry from RevitAPI.xml
    /// </summary>
    public class RevitApiDocEntry
    {
        [JsonPropertyName("member_name")]
        public string MemberName { get; set; }

        [JsonPropertyName("member_type")]
        public string MemberType { get; set; }

        [JsonPropertyName("simple_name")]
        public string SimpleName { get; set; }

        [JsonPropertyName("declaring_type")]
        public string DeclaringType { get; set; }

        [JsonPropertyName("summary")]
        public string Summary { get; set; }

        [JsonPropertyName("parameters")]
        public List<ParamDoc> Parameters { get; set; }

        [JsonPropertyName("returns")]
        public string Returns { get; set; }

        [JsonPropertyName("remarks")]
        public string Remarks { get; set; }

        [JsonPropertyName("examples")]
        public List<string> Examples { get; set; }

        [JsonPropertyName("exceptions")]
        public List<ExceptionDoc> Exceptions { get; set; }

        [JsonPropertyName("signature")]
        public string Signature { get; set; }

        // Internal field for search relevance scoring (not serialized)
        [JsonIgnore]
        public int RelevanceScore { get; set; }
    }

    /// <summary>
    /// Represents a parameter documentation entry
    /// </summary>
    public class ParamDoc
    {
        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("description")]
        public string Description { get; set; }
    }

    /// <summary>
    /// Represents an exception documentation entry
    /// </summary>
    public class ExceptionDoc
    {
        [JsonPropertyName("type")]
        public string Type { get; set; }

        [JsonPropertyName("description")]
        public string Description { get; set; }
    }

    /// <summary>
    /// Represents the result of an API documentation search
    /// </summary>
    public class ApiDocSearchResult
    {
        [JsonPropertyName("results")]
        public List<RevitApiDocEntry> Results { get; set; }

        [JsonPropertyName("total_matches")]
        public int TotalMatches { get; set; }

        [JsonPropertyName("returned_count")]
        public int ReturnedCount { get; set; }

        [JsonPropertyName("truncated")]
        public bool Truncated { get; set; }
    }
}
