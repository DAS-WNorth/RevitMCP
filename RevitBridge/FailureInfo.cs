using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace RevitBridge
{
    /// <summary>
    /// Contains information about a transaction failure (warning or error)
    /// </summary>
    public class FailureInfo
    {
        /// <summary>
        /// Severity of the failure: "Warning" or "Error"
        /// </summary>
        [JsonPropertyName("severity")]
        public string Severity { get; set; }

        /// <summary>
        /// Human-readable description of the failure
        /// </summary>
        [JsonPropertyName("description")]
        public string Description { get; set; }

        /// <summary>
        /// GUID identifying the specific failure type
        /// </summary>
        [JsonPropertyName("failure_definition_id")]
        public string FailureDefinitionId { get; set; }

        /// <summary>
        /// IDs of elements that caused the failure
        /// </summary>
        [JsonPropertyName("failing_element_ids")]
        public List<long> FailingElementIds { get; set; }

        /// <summary>
        /// IDs of related elements (e.g., elements that would be affected)
        /// </summary>
        [JsonPropertyName("additional_element_ids")]
        public List<long> AdditionalElementIds { get; set; }
    }
}
