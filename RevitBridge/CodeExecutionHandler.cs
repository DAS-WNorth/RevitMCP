using System;
using System.Threading;
using Autodesk.Revit.UI;

namespace RevitBridge
{
    public class CodeExecutionHandler : IExternalEventHandler
    {
        private string _code;
        private int _timeoutMs;
        private CodeExecutionResult _result;
        private readonly UIControlledApplication _uiControlledApp;
        private readonly ManualResetEvent _completedEvent;

        public CodeExecutionHandler(UIControlledApplication uiControlledApp)
        {
            _uiControlledApp = uiControlledApp;
            _completedEvent = new ManualResetEvent(false);
        }

        public void Execute(UIApplication app)
        {
            try
            {
                var executor = new CodeExecutor(app);
                _result = executor.Execute(_code, _timeoutMs);
            }
            catch (Exception ex)
            {
                _result = new CodeExecutionResult
                {
                    Success = false,
                    ErrorCode = -32603,
                    ErrorMessage = $"Internal error: {ex.Message}",
                    ExecutionTimeMs = 0
                };
            }
            finally
            {
                _completedEvent.Set();
            }
        }

        public string GetName()
        {
            return "CodeExecutionHandler";
        }

        public CodeExecutionResult ExecuteCode(string code, int timeoutMs)
        {
            _code = code;
            _timeoutMs = timeoutMs;
            _result = null;
            _completedEvent.Reset();

            return _result;
        }

        public void WaitForCompletion()
        {
            _completedEvent.WaitOne();
        }

        public CodeExecutionResult GetResult()
        {
            return _result;
        }
    }
}
