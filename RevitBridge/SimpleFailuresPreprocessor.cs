using Autodesk.Revit.DB;

namespace RevitBridge
{
    /// <summary>
    /// Simple failures preprocessor that allows failures to continue
    /// Used for StairsEditScope.Commit() and other EditScope operations
    /// </summary>
    public class SimpleFailuresPreprocessor : IFailuresPreprocessor
    {
        public FailureProcessingResult PreprocessFailures(FailuresAccessor failuresAccessor)
        {
            return FailureProcessingResult.Continue;
        }
    }
}
