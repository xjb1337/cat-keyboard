using System;
using System.Threading;
using System.Windows.Automation;

namespace CatKeyboard.Services
{
    public sealed class PrivacyGuard : IDisposable
    {
        private AutomationFocusChangedEventHandler _focusHandler;
        private volatile bool _isPasswordFocused = true;
        private volatile bool _isManualPrivacy;
        private volatile bool _disposed;

        public bool IsPasswordFocused
        {
            get { return _isPasswordFocused; }
        }

        public bool IsManualPrivacy
        {
            get { return _isManualPrivacy; }
            set { _isManualPrivacy = value; }
        }

        public void Start()
        {
            Thread worker = new Thread(InitAutomation);
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
        }

        private void InitAutomation()
        {
            if (_disposed) return;
            try
            {
                AutomationFocusChangedEventHandler handler = OnFocusChanged;
                Automation.AddAutomationFocusChangedEventHandler(handler);
                if (_disposed)
                {
                    try { Automation.RemoveAutomationFocusChangedEventHandler(handler); } catch { }
                    return;
                }
                _focusHandler = handler;
                CheckElement(AutomationElement.FocusedElement);
            }
            catch
            {
                _isPasswordFocused = true;
            }
        }

        private void OnFocusChanged(object sender, AutomationFocusChangedEventArgs e)
        {
            if (_disposed) return;
            _isPasswordFocused = true;
            try
            {
                AutomationElement element = sender as AutomationElement;
                CheckElement(element);
            }
            catch
            {
                _isPasswordFocused = true;
            }
        }

        private void CheckElement(AutomationElement element)
        {
            if (element == null)
            {
                _isPasswordFocused = true;
                return;
            }

            try
            {
                object val = element.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty, true);
                if (val is bool && (bool)val)
                {
                    _isPasswordFocused = true;
                    return;
                }

                // Fallback: check AutomationId / Name heuristic for custom password inputs
                object nameObj = element.GetCurrentPropertyValue(AutomationElement.NameProperty, true);
                string name = nameObj as string;
                if (!string.IsNullOrEmpty(name))
                {
                    string lower = name.ToLowerInvariant();
                    if (lower.Contains("password") || lower.Contains("密码") || lower.Contains("口令"))
                    {
                        object ctObj = element.GetCurrentPropertyValue(AutomationElement.ControlTypeProperty, true);
                        ControlType ct = ctObj as ControlType;
                        if (ct == ControlType.Edit)
                        {
                            _isPasswordFocused = true;
                            return;
                        }
                    }
                }
            }
            catch
            {
                _isPasswordFocused = true;
                return;
            }

            _isPasswordFocused = false;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            AutomationFocusChangedEventHandler handler = Interlocked.Exchange(ref _focusHandler, null);
            if (handler != null)
            {
                // UIA event removal must not block the STA UI thread (can deadlock with active focus callbacks).
                Thread cleanup = new Thread(delegate ()
                {
                    try { Automation.RemoveAutomationFocusChangedEventHandler(handler); }
                    catch { }
                });
                cleanup.IsBackground = true;
                cleanup.SetApartmentState(ApartmentState.MTA);
                cleanup.Start();
            }
        }
    }
}
