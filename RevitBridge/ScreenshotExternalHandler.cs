using System;
using System.Threading;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace RevitBridge
{
    public class ScreenshotExternalHandler : IExternalEventHandler
    {
        private readonly UIControlledApplication _app;
        private ScreenshotHandler _handler;
        private string _viewName;
        private int? _width;
        private int? _height;
        private string _format;
        private string _visualStyle;
        private ViewControlParams _viewControl;
        private string _outputPath;
        private ScreenshotResult _result;
        private Exception _exception;
        private ManualResetEvent _completionEvent = new ManualResetEvent(false);

        public ScreenshotExternalHandler(UIControlledApplication app)
        {
            _app = app;
        }

        public void ExecuteScreenshot(
            string viewName,
            int? width,
            int? height,
            string format,
            string visualStyle,
            ViewControlParams viewControl,
            string outputPath)
        {
            _viewName = viewName;
            _width = width;
            _height = height;
            _format = format;
            _visualStyle = visualStyle;
            _viewControl = viewControl;
            _outputPath = outputPath;
            _result = null;
            _exception = null;
            _completionEvent.Reset();
        }

        public void Execute(UIApplication app)
        {
            try
            {
                // Create handler on main thread with UIApplication
                _handler = new ScreenshotHandler(app);

                _result = _handler.TakeScreenshot(
                    _viewName,
                    _width,
                    _height,
                    _format,
                    _visualStyle,
                    _viewControl,
                    _outputPath
                );
            }
            catch (Exception ex)
            {
                _exception = ex;
            }
            finally
            {
                _completionEvent.Set();
            }
        }

        public void WaitForCompletion()
        {
            _completionEvent.WaitOne();
        }

        public ScreenshotResult GetResult()
        {
            if (_exception != null)
            {
                throw _exception;
            }
            return _result;
        }

        public string GetName()
        {
            return "ScreenshotExternalHandler";
        }
    }
}
