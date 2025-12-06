using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace RevitBridge
{
    public class CodeExecutionResult
    {
        public bool Success { get; set; }
        public string Output { get; set; }
        public object ReturnValue { get; set; }
        public long ExecutionTimeMs { get; set; }
        public string ErrorMessage { get; set; }
        public int ErrorCode { get; set; }
        public List<FailureInfo> Failures { get; set; }
        public bool TransactionRolledBack { get; set; }
    }

    public class CodeExecutor
    {
        private readonly UIApplication _uiapp;

        public CodeExecutor(UIApplication uiapp)
        {
            _uiapp = uiapp;
        }

        public CodeExecutionResult Execute(string code, int timeoutMs = 30000)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new CodeExecutionResult
            {
                Success = false,
                Output = "",
                ReturnValue = null,
                ExecutionTimeMs = 0,
                Failures = null,
                TransactionRolledBack = false
            };

            try
            {
                // Wrap code in a method
                string wrappedCode = $@"
using System;
using System.Linq;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using RevitBridge;

public class DynamicCode
{{
    public object Execute(UIApplication uiapp, Document doc)
    {{
        {code}
    }}
}}";

                // Compile the code
                var syntaxTree = CSharpSyntaxTree.ParseText(wrappedCode);

                var references = new List<MetadataReference>
                {
                    MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(Console).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(Document).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(UIApplication).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(System.Xml.XmlDocument).Assembly.Location),
                    MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
                    MetadataReference.CreateFromFile(Assembly.Load("System.Collections").Location),
                    MetadataReference.CreateFromFile(Assembly.Load("System.Xml.ReaderWriter").Location),
                    MetadataReference.CreateFromFile(Assembly.Load("netstandard").Location),
                    // Add reference to RevitBridge assembly for SimpleFailuresPreprocessor
                    MetadataReference.CreateFromFile(typeof(App).Assembly.Location)
                };

                var compilation = CSharpCompilation.Create(
                    "DynamicAssembly",
                    new[] { syntaxTree },
                    references,
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

                using (var ms = new MemoryStream())
                {
                    EmitResult emitResult = compilation.Emit(ms);

                    if (!emitResult.Success)
                    {
                        // Compilation failed
                        var failures = emitResult.Diagnostics
                            .Where(diagnostic => diagnostic.IsWarningAsError ||
                                   diagnostic.Severity == DiagnosticSeverity.Error);

                        var errorMessages = new StringBuilder();
                        foreach (var diagnostic in failures)
                        {
                            errorMessages.AppendLine($"{diagnostic.Id}: {diagnostic.GetMessage()}");
                        }

                        result.ErrorCode = -32001;
                        result.ErrorMessage = $"Compilation error: {errorMessages}";
                        result.ExecutionTimeMs = stopwatch.ElapsedMilliseconds;
                        return result;
                    }

                    // Load and execute
                    ms.Seek(0, SeekOrigin.Begin);
                    var assembly = Assembly.Load(ms.ToArray());
                    var type = assembly.GetType("DynamicCode");
                    var instance = Activator.CreateInstance(type);
                    var method = type.GetMethod("Execute");

                    // Capture console output
                    var originalOut = Console.Out;
                    var outputWriter = new StringWriter();
                    Console.SetOut(outputWriter);

                    try
                    {
                        // Execute on current thread (we're already on Revit's main thread via ExternalEvent)
                        Document doc = _uiapp.ActiveUIDocument?.Document;

                        // Note: Timeout handling removed because we need to execute on Revit's main thread
                        // Running with Task.Run would execute on wrong thread and cause Revit API exceptions
                        var returnValue = method.Invoke(instance, new object[] { _uiapp, doc });

                        // Collect failures from thread-local storage
                        var failures = App.CurrentRequestFailures.Value ?? new List<FailureInfo>();
                        bool transactionRolledBack = failures.Any(f => f.Severity == "Error");

                        result.Success = !transactionRolledBack;
                        result.ReturnValue = returnValue;
                        result.Output = outputWriter.ToString();
                        result.Failures = failures.Count > 0 ? failures : null;
                        result.TransactionRolledBack = transactionRolledBack;
                    }
                    catch (TargetInvocationException ex)
                    {
                        // When using reflection, actual exception is in InnerException
                        result.ErrorCode = -32002;
                        result.ErrorMessage = $"Execution error: {ex.InnerException?.Message ?? ex.Message}";
                        result.ExecutionTimeMs = stopwatch.ElapsedMilliseconds;
                        return result;
                    }
                    catch (Exception ex)
                    {
                        result.ErrorCode = -32002;
                        result.ErrorMessage = $"Execution error: {ex.Message}";
                        result.ExecutionTimeMs = stopwatch.ElapsedMilliseconds;
                        return result;
                    }
                    finally
                    {
                        Console.SetOut(originalOut);
                        outputWriter.Dispose();

                        // Always clear failures after execution (even on error)
                        App.CurrentRequestFailures.Value = new List<FailureInfo>();
                    }
                }

                result.ExecutionTimeMs = stopwatch.ElapsedMilliseconds;
                return result;
            }
            catch (Exception ex)
            {
                result.ErrorCode = -32603;
                result.ErrorMessage = $"Internal error: {ex.Message}";
                result.ExecutionTimeMs = stopwatch.ElapsedMilliseconds;
                return result;
            }
        }
    }
}
