#region Namespaces
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;

#endregion

namespace RevitBridge
{
    internal class App : IExternalApplication
    {
        private WebSocketServer _webSocketServer;
        private ExternalEvent _externalEvent;
        private ExternalEvent _queryExternalEvent;
        private ExternalEvent _screenshotExternalEvent;
        private const int WebSocketPort = 27015;

        // Thread-local storage for collecting failures during transaction execution
        public static ThreadLocal<List<FailureInfo>> CurrentRequestFailures =
            new ThreadLocal<List<FailureInfo>>(() => new List<FailureInfo>());

        public Result OnStartup(UIControlledApplication a)
        {
            // Get Revit version
            string revitVersion = a.ControlledApplication.VersionNumber;

            // Get plugin version from assembly
            string pluginVersion = Assembly.GetExecutingAssembly().GetName().Version.ToString();

            // Initialize API documentation cache with Revit version
            ApiDocumentationCache.Initialize(revitVersion);

            // Register global failures processing handler
            a.ControlledApplication.FailuresProcessing += App_FailuresProcessing;

            // Create CodeExecutionHandler and ExternalEvent
            var codeHandler = new CodeExecutionHandler(a);
            _externalEvent = ExternalEvent.Create(codeHandler);

            // Create ElementQueryExternalHandler and ExternalEvent
            var queryHandler = new ElementQueryExternalHandler(a);
            _queryExternalEvent = ExternalEvent.Create(queryHandler);

            // Create ScreenshotExternalHandler and ExternalEvent
            var screenshotHandler = new ScreenshotExternalHandler(a);
            _screenshotExternalEvent = ExternalEvent.Create(screenshotHandler);

            // Start WebSocket server
            _webSocketServer = new WebSocketServer(WebSocketPort, revitVersion, pluginVersion,
                                                   codeHandler, _externalEvent,
                                                   queryHandler, _queryExternalEvent,
                                                   screenshotHandler, _screenshotExternalEvent);

            if (!_webSocketServer.Start(out string errorMessage))
            {
                TaskDialog.Show("RevitBridge Error",
                    $"Unable to start WebSocket server.\n\nPort {WebSocketPort} is already in use.\n\n{errorMessage}");
                return Result.Succeeded; // Allow Revit to continue loading
            }

            // Server started successfully - no popup needed
            return Result.Succeeded;
        }

        private void App_FailuresProcessing(object sender, FailuresProcessingEventArgs e)
        {
            FailuresAccessor accessor = e.GetFailuresAccessor();

            // Collect all failure information
            var failures = new List<FailureInfo>();

            foreach (FailureMessageAccessor failure in accessor.GetFailureMessages())
            {
                var failureInfo = new FailureInfo
                {
                    Severity = failure.GetSeverity().ToString(),
                    Description = failure.GetDescriptionText(),
                    FailureDefinitionId = failure.GetFailureDefinitionId().Guid.ToString(),
                    FailingElementIds = failure.GetFailingElementIds()
                        .Select(id => id.Value)
                        .ToList(),
                    AdditionalElementIds = failure.GetAdditionalElementIds()
                        .Select(id => id.Value)
                        .ToList()
                };

                failures.Add(failureInfo);
            }

            // Store failures in thread-local storage for inclusion in response
            CurrentRequestFailures.Value = failures;

            // Automatic resolution based on severity
            bool hasErrors = failures.Any(f => f.Severity == "Error");

            if (hasErrors)
            {
                // Roll back transaction silently if there are errors
                // Clear failures after rollback to prevent dialog boxes
                FailureHandlingOptions options = accessor.GetFailureHandlingOptions();
                options.SetClearAfterRollback(true);
                accessor.SetFailureHandlingOptions(options);

                e.SetProcessingResult(FailureProcessingResult.ProceedWithRollBack);
            }
            else
            {
                // Accept warnings and continue
                accessor.DeleteAllWarnings();
                e.SetProcessingResult(FailureProcessingResult.Continue);
            }
        }

        public Result OnShutdown(UIControlledApplication a)
        {
            _webSocketServer?.Stop();
            _externalEvent?.Dispose();
            _queryExternalEvent?.Dispose();
            _screenshotExternalEvent?.Dispose();
            return Result.Succeeded;
        }
    }
}
