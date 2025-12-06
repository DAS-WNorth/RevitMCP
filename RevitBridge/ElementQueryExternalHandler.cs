using System;
using System.Threading;
using Autodesk.Revit.UI;

namespace RevitBridge
{
    public class ElementQueryExternalHandler : IExternalEventHandler
    {
        private readonly UIControlledApplication _app;
        private ElementQueryHandler _queryHandler;
        private string _category;
        private string _typeName;
        private bool _querySelected;
        private ElementQueryResult _result;
        private Exception _exception;
        private ManualResetEvent _completionEvent = new ManualResetEvent(false);

        public ElementQueryExternalHandler(UIControlledApplication app)
        {
            _app = app;
        }

        public void ExecuteQuery(string category, string typeName)
        {
            _category = category;
            _typeName = typeName;
            _querySelected = false;
            _result = null;
            _exception = null;
            _completionEvent.Reset();
        }

        public void ExecuteQuerySelected()
        {
            _category = null;
            _typeName = null;
            _querySelected = true;
            _result = null;
            _exception = null;
            _completionEvent.Reset();
        }

        public void Execute(UIApplication app)
        {
            try
            {
                // Create query handler on main thread with UIApplication
                _queryHandler = new ElementQueryHandler(app);

                if (_querySelected)
                {
                    _result = _queryHandler.QuerySelected();
                }
                else
                {
                    _result = _queryHandler.Query(_category, _typeName);
                }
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

        public ElementQueryResult GetResult()
        {
            if (_exception != null)
            {
                throw _exception;
            }
            return _result;
        }

        public string GetName()
        {
            return "ElementQueryExternalHandler";
        }
    }
}
