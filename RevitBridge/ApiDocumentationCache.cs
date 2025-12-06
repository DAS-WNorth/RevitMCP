using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

namespace RevitBridge
{
    /// <summary>
    /// Manages loading, caching, and searching of Revit API XML documentation
    /// </summary>
    public static class ApiDocumentationCache
    {
        private static Dictionary<string, RevitApiDocEntry> _cache = null;
        private static readonly object _lock = new object();
        private static string _revitVersion = null;

        /// <summary>
        /// Initialize the cache with the current Revit version
        /// </summary>
        public static void Initialize(string revitVersion)
        {
            _revitVersion = revitVersion;
        }

        /// <summary>
        /// Search API documentation by keyword
        /// </summary>
        public static ApiDocSearchResult Search(string keyword, string[] memberTypes, int limit, bool caseSensitive)
        {
            EnsureCacheLoaded();

            if (string.IsNullOrWhiteSpace(keyword))
            {
                return new ApiDocSearchResult
                {
                    Results = new List<RevitApiDocEntry>(),
                    TotalMatches = 0,
                    ReturnedCount = 0,
                    Truncated = false
                };
            }

            // Split keyword into words
            var keywords = keyword.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

            // Search and score all entries
            var scoredResults = new List<RevitApiDocEntry>();

            foreach (var entry in _cache.Values)
            {
                // Filter by member type if specified
                if (memberTypes != null && memberTypes.Length > 0)
                {
                    if (!memberTypes.Contains(entry.MemberType, StringComparer.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                }

                int score = CalculateRelevanceScore(entry, keywords, comparison);

                if (score > 0)
                {
                    // Clone the entry to avoid modifying cached version
                    var scoredEntry = CloneEntry(entry);
                    scoredEntry.RelevanceScore = score;
                    scoredResults.Add(scoredEntry);
                }
            }

            // Sort by relevance score (highest first)
            scoredResults = scoredResults.OrderByDescending(e => e.RelevanceScore).ToList();

            int totalMatches = scoredResults.Count;
            int returnedCount = Math.Min(limit, totalMatches);
            bool truncated = totalMatches > limit;

            // Apply limit
            var limitedResults = scoredResults.Take(limit).ToList();

            return new ApiDocSearchResult
            {
                Results = limitedResults,
                TotalMatches = totalMatches,
                ReturnedCount = returnedCount,
                Truncated = truncated
            };
        }

        /// <summary>
        /// Get documentation for a specific member by name
        /// </summary>
        public static object GetDocumentation(string memberName, bool fuzzyMatch)
        {
            EnsureCacheLoaded();

            if (string.IsNullOrWhiteSpace(memberName))
            {
                return null;
            }

            // Try exact match first (case-insensitive)
            foreach (var kvp in _cache)
            {
                if (kvp.Value.MemberName.Equals(memberName, StringComparison.OrdinalIgnoreCase) ||
                    kvp.Value.SimpleName.Equals(memberName, StringComparison.OrdinalIgnoreCase))
                {
                    return CloneEntry(kvp.Value);
                }
            }

            // If fuzzy match is enabled, find partial matches
            if (fuzzyMatch)
            {
                var matches = new List<RevitApiDocEntry>();

                foreach (var kvp in _cache)
                {
                    if (kvp.Value.MemberName.IndexOf(memberName, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        kvp.Value.SimpleName.IndexOf(memberName, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        matches.Add(CloneEntry(kvp.Value));
                    }
                }

                if (matches.Count == 1)
                {
                    return matches[0];
                }
                else if (matches.Count > 1)
                {
                    return matches;
                }
            }

            return null;
        }

        /// <summary>
        /// Calculate relevance score for an entry based on keywords
        /// </summary>
        private static int CalculateRelevanceScore(RevitApiDocEntry entry, string[] keywords, StringComparison comparison)
        {
            int score = 0;

            foreach (var keyword in keywords)
            {
                // Member name match (highest priority)
                if (entry.MemberName != null && entry.MemberName.IndexOf(keyword, comparison) >= 0)
                {
                    score += 100;
                }

                // Simple name match (high priority)
                if (entry.SimpleName != null && entry.SimpleName.IndexOf(keyword, comparison) >= 0)
                {
                    score += 80;
                }

                // Summary match (high priority)
                if (entry.Summary != null && entry.Summary.IndexOf(keyword, comparison) >= 0)
                {
                    score += 50;
                }

                // Parameter names/descriptions match (medium priority)
                if (entry.Parameters != null)
                {
                    foreach (var param in entry.Parameters)
                    {
                        if (param.Name != null && param.Name.IndexOf(keyword, comparison) >= 0)
                        {
                            score += 30;
                        }
                        if (param.Description != null && param.Description.IndexOf(keyword, comparison) >= 0)
                        {
                            score += 20;
                        }
                    }
                }

                // Returns match (medium priority)
                if (entry.Returns != null && entry.Returns.IndexOf(keyword, comparison) >= 0)
                {
                    score += 20;
                }

                // Remarks match (lower priority)
                if (entry.Remarks != null && entry.Remarks.IndexOf(keyword, comparison) >= 0)
                {
                    score += 10;
                }
            }

            return score;
        }

        /// <summary>
        /// Ensure cache is loaded, loading it if necessary
        /// </summary>
        private static void EnsureCacheLoaded()
        {
            if (_cache != null)
            {
                return;
            }

            lock (_lock)
            {
                if (_cache != null)
                {
                    return;
                }

                string xmlPath = GetXmlPath(_revitVersion);
                LoadAndParseXml(xmlPath);
            }
        }

        /// <summary>
        /// Get the path to RevitAPI.xml for the current Revit version
        /// </summary>
        private static string GetXmlPath(string revitVersion)
        {
            if (string.IsNullOrEmpty(revitVersion))
            {
                throw new InvalidOperationException("Revit version not initialized. Call Initialize() first.");
            }

            string revitDir = $@"C:\Program Files\Autodesk\Revit {revitVersion}";
            string xmlPath = Path.Combine(revitDir, "RevitAPI.xml");

            if (!File.Exists(xmlPath))
            {
                throw new FileNotFoundException($"RevitAPI.xml not found at {xmlPath}");
            }

            return xmlPath;
        }

        /// <summary>
        /// Load and parse the RevitAPI.xml file
        /// </summary>
        private static void LoadAndParseXml(string xmlPath)
        {
            var tempCache = new Dictionary<string, RevitApiDocEntry>();

            var xmlDoc = new XmlDocument();
            xmlDoc.Load(xmlPath);

            XmlNodeList memberNodes = xmlDoc.SelectNodes("//member");

            if (memberNodes == null)
            {
                _cache = tempCache;
                return;
            }

            foreach (XmlNode memberNode in memberNodes)
            {
                var entry = ParseMemberNode(memberNode);

                if (entry != null && !string.IsNullOrEmpty(entry.MemberName))
                {
                    // Use member name as key (should be unique)
                    if (!tempCache.ContainsKey(entry.MemberName))
                    {
                        tempCache[entry.MemberName] = entry;
                    }
                }
            }

            _cache = tempCache;
        }

        /// <summary>
        /// Parse a single member XML node into a RevitApiDocEntry
        /// </summary>
        private static RevitApiDocEntry ParseMemberNode(XmlNode memberNode)
        {
            try
            {
                string fullName = memberNode.Attributes["name"]?.Value;
                if (string.IsNullOrEmpty(fullName) || fullName.Length < 3)
                {
                    return null;
                }

                // Extract member type prefix (M:, T:, P:, F:, E:)
                string memberType = ExtractMemberType(fullName);
                string memberName = fullName.Substring(2); // Remove prefix

                var entry = new RevitApiDocEntry
                {
                    MemberName = memberName,
                    MemberType = memberType,
                    SimpleName = ExtractSimpleName(memberName),
                    DeclaringType = ExtractDeclaringType(memberName),

                    Summary = GetNodeText(memberNode, "summary"),
                    Returns = GetNodeText(memberNode, "returns"),
                    Remarks = GetNodeText(memberNode, "remarks"),

                    Parameters = ParseParameters(memberNode),
                    Examples = ParseExamples(memberNode),
                    Exceptions = ParseExceptions(memberNode),

                    Signature = BuildSignature(memberName, memberType)
                };

                return entry;
            }
            catch
            {
                // Silently skip malformed entries
                return null;
            }
        }

        /// <summary>
        /// Extract member type from the XML name attribute
        /// </summary>
        private static string ExtractMemberType(string fullName)
        {
            if (fullName.Length < 2)
            {
                return "Unknown";
            }

            switch (fullName[0])
            {
                case 'M': return "Method";
                case 'T': return "Type";
                case 'P': return "Property";
                case 'F': return "Field";
                case 'E': return "Event";
                default: return "Unknown";
            }
        }

        /// <summary>
        /// Extract simple name from full member name
        /// </summary>
        private static string ExtractSimpleName(string memberName)
        {
            if (string.IsNullOrEmpty(memberName))
            {
                return null;
            }

            // Remove parameters if present
            int paramStart = memberName.IndexOf('(');
            if (paramStart >= 0)
            {
                memberName = memberName.Substring(0, paramStart);
            }

            // Get last part after dot
            int lastDot = memberName.LastIndexOf('.');
            if (lastDot >= 0 && lastDot < memberName.Length - 1)
            {
                return memberName.Substring(lastDot + 1);
            }

            return memberName;
        }

        /// <summary>
        /// Extract declaring type from full member name
        /// </summary>
        private static string ExtractDeclaringType(string memberName)
        {
            if (string.IsNullOrEmpty(memberName))
            {
                return null;
            }

            // Remove parameters if present
            int paramStart = memberName.IndexOf('(');
            if (paramStart >= 0)
            {
                memberName = memberName.Substring(0, paramStart);
            }

            // Get all parts except the last one
            int lastDot = memberName.LastIndexOf('.');
            if (lastDot >= 0)
            {
                return memberName.Substring(0, lastDot);
            }

            return null;
        }

        /// <summary>
        /// Build a simplified signature for display
        /// </summary>
        private static string BuildSignature(string memberName, string memberType)
        {
            if (memberType != "Method")
            {
                return null;
            }

            // Simplify parameter types for readability
            string signature = memberName;

            // Replace full type names with simple names
            signature = System.Text.RegularExpressions.Regex.Replace(
                signature,
                @"[A-Za-z0-9_\.]+\.([A-Za-z0-9_]+)",
                "$1"
            );

            return signature;
        }

        /// <summary>
        /// Get trimmed text content from an XML node
        /// </summary>
        private static string GetNodeText(XmlNode parentNode, string nodeName)
        {
            var node = parentNode.SelectSingleNode(nodeName);
            if (node == null)
            {
                return null;
            }

            string text = node.InnerText?.Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }

        /// <summary>
        /// Parse parameter documentation
        /// </summary>
        private static List<ParamDoc> ParseParameters(XmlNode memberNode)
        {
            var parameters = new List<ParamDoc>();
            XmlNodeList paramNodes = memberNode.SelectNodes("param");

            if (paramNodes == null || paramNodes.Count == 0)
            {
                return parameters;
            }

            foreach (XmlNode paramNode in paramNodes)
            {
                string name = paramNode.Attributes["name"]?.Value;
                string description = paramNode.InnerText?.Trim();

                if (!string.IsNullOrEmpty(name))
                {
                    parameters.Add(new ParamDoc
                    {
                        Name = name,
                        Description = string.IsNullOrEmpty(description) ? null : description
                    });
                }
            }

            return parameters;
        }

        /// <summary>
        /// Parse example documentation
        /// </summary>
        private static List<string> ParseExamples(XmlNode memberNode)
        {
            var examples = new List<string>();
            XmlNodeList exampleNodes = memberNode.SelectNodes("example");

            if (exampleNodes == null || exampleNodes.Count == 0)
            {
                return examples;
            }

            foreach (XmlNode exampleNode in exampleNodes)
            {
                string example = exampleNode.InnerText?.Trim();
                if (!string.IsNullOrEmpty(example))
                {
                    examples.Add(example);
                }
            }

            return examples;
        }

        /// <summary>
        /// Parse exception documentation
        /// </summary>
        private static List<ExceptionDoc> ParseExceptions(XmlNode memberNode)
        {
            var exceptions = new List<ExceptionDoc>();
            XmlNodeList exceptionNodes = memberNode.SelectNodes("exception");

            if (exceptionNodes == null || exceptionNodes.Count == 0)
            {
                return exceptions;
            }

            foreach (XmlNode exceptionNode in exceptionNodes)
            {
                string cref = exceptionNode.Attributes["cref"]?.Value;
                string description = exceptionNode.InnerText?.Trim();

                // Extract simple type name from cref (e.g., "T:System.ArgumentException" -> "ArgumentException")
                string exceptionType = null;
                if (!string.IsNullOrEmpty(cref) && cref.Length > 2)
                {
                    exceptionType = ExtractSimpleName(cref.Substring(2));
                }

                if (!string.IsNullOrEmpty(exceptionType))
                {
                    exceptions.Add(new ExceptionDoc
                    {
                        Type = exceptionType,
                        Description = string.IsNullOrEmpty(description) ? null : description
                    });
                }
            }

            return exceptions;
        }

        /// <summary>
        /// Clone an entry to avoid modifying cached version
        /// </summary>
        private static RevitApiDocEntry CloneEntry(RevitApiDocEntry entry)
        {
            return new RevitApiDocEntry
            {
                MemberName = entry.MemberName,
                MemberType = entry.MemberType,
                SimpleName = entry.SimpleName,
                DeclaringType = entry.DeclaringType,
                Summary = entry.Summary,
                Returns = entry.Returns,
                Remarks = entry.Remarks,
                Parameters = entry.Parameters,
                Examples = entry.Examples,
                Exceptions = entry.Exceptions,
                Signature = entry.Signature
            };
        }
    }
}
