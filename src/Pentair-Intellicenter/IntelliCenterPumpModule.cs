using System;
using Crestron.SimplSharp;

namespace Pentair.IntelliCenter
{
    public class IntelliCenterPumpModule : IDisposable
    {
        private IntelliCenterSimplPlusModule _main;
        private ushort _mainModuleId = 1;
        private ushort _pumpNumber = 1;
        private string _boundObjNam = string.Empty;
        private CTimer _attachTimer;
        private bool _isDisposed;

        public event EventHandler<UshortEventArgs> OnAvailableChange;
        public event EventHandler<UshortEventArgs> OnRunningChange;
        public event EventHandler<UshortEventArgs> OnRpmChange;
        public event EventHandler<UshortEventArgs> OnWattsChange;
        public event EventHandler<UshortEventArgs> OnGpmChange;
        public event EventHandler<StringEventArgs> OnNameChange;
        public event EventHandler<StringEventArgs> OnSubtypeChange;

        public IntelliCenterPumpModule() { }

        public void Initialize(ushort mainModuleId, ushort pumpNumber)
        {
            _mainModuleId = mainModuleId > 0 ? mainModuleId : (ushort)1;
            _pumpNumber = pumpNumber > 0 ? pumpNumber : (ushort)1;
            TryAttachToMain();
        }

        private void TryAttachToMain()
        {
            if (_isDisposed || _main != null)
                return;

            IntelliCenterSimplPlusModule found = IntelliCenterSimplPlusModule.GetInstance(_mainModuleId);
            if (found != null)
            {
                StopAttachTimer();
                _main = found;
                _main.InternalTopologyLoaded += HandleTopologyLoaded;
                _main.InternalParamChanged += HandleParamChanged;
                _main.InternalCleared += HandleCleared;

                RefreshBinding();
            }
            else
            {
                StopAttachTimer();
                _attachTimer = new CTimer(OnAttachTimerTick, 1000);
            }
        }

        private void OnAttachTimerTick(object userSpecific)
        {
            TryAttachToMain();
        }

        private void HandleTopologyLoaded()
        {
            RefreshBinding();
        }

        private void HandleCleared()
        {
            if (string.IsNullOrEmpty(_boundObjNam))
                return;

            _boundObjNam = string.Empty;
            RaiseUshort(OnAvailableChange, 0);
            RaiseUshort(OnRunningChange, 0);
            RaiseUshort(OnRpmChange, 0);
            RaiseUshort(OnWattsChange, 0);
            RaiseUshort(OnGpmChange, 0);
            RaiseString(OnNameChange, string.Empty);
            RaiseString(OnSubtypeChange, string.Empty);
        }

        private void RefreshBinding()
        {
            if (_main == null || _pumpNumber == 0)
                return;

            IntelliCenterObject obj = _main.GetPumpObjectByIndex(_pumpNumber);
            if (obj == null)
                return;

            _boundObjNam = obj.ObjNam;
            RaiseUshort(OnAvailableChange, 1);
            RaiseString(OnNameChange, obj.GetParam("SNAME"));
            RaiseString(OnSubtypeChange, obj.SubTyp);

            EmitRunning(obj.GetParam("STATUS"));
            EmitNumeric(OnRpmChange, obj.GetParam("RPM"));
            EmitNumeric(OnWattsChange, obj.GetParam("PWR"));
            EmitNumeric(OnGpmChange, obj.GetParam("GPM"));
        }

        private void HandleParamChanged(string objNam, string paramKey, string newValue)
        {
            if (string.IsNullOrEmpty(_boundObjNam) ||
                !string.Equals(objNam, _boundObjNam, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string key = (paramKey ?? string.Empty).ToUpper();
            if (key == "STATUS")
                EmitRunning(newValue);
            else if (key == "RPM")
                EmitNumeric(OnRpmChange, newValue);
            else if (key == "PWR")
                EmitNumeric(OnWattsChange, newValue);
            else if (key == "GPM")
                EmitNumeric(OnGpmChange, newValue);
            else if (key == "SNAME")
                RaiseString(OnNameChange, newValue);
            else if (key == "SUBTYP")
                RaiseString(OnSubtypeChange, newValue);
        }

        private void EmitRunning(string val)
        {
            if (string.IsNullOrEmpty(val))
                return;

            string u = val.Trim().ToUpper();
            // Pentair IntelliCenter reports PUMP STATUS as "10" (running) or "4" (off)
            ushort running = (u == "10" || u == "ON" || u == "1" || u == "RUN") ? (ushort)1 : (ushort)0;
            RaiseUshort(OnRunningChange, running);
        }

        private void EmitNumeric(EventHandler<UshortEventArgs> handler, string val)
        {
            if (string.IsNullOrEmpty(val))
                return;

            try
            {
                int parsed = (int)Math.Round(double.Parse(val.Trim()));
                if (parsed < 0) parsed = 0;
                if (parsed > 65535) parsed = 65535;
                RaiseUshort(handler, (ushort)parsed);
            }
            catch
            {
                // Ignore non-numeric placeholders (e.g., "OFF" or "--")
            }
        }

        private void RaiseUshort(EventHandler<UshortEventArgs> handler, ushort val)
        {
            if (handler != null)
                handler(this, new UshortEventArgs(val));
        }

        private void RaiseString(EventHandler<StringEventArgs> handler, string val)
        {
            if (handler != null)
                handler(this, new StringEventArgs(val ?? string.Empty));
        }

        private void StopAttachTimer()
        {
            if (_attachTimer != null)
            {
                _attachTimer.Stop();
                _attachTimer.Dispose();
                _attachTimer = null;
            }
        }

        public void Dispose()
        {
            _isDisposed = true;
            StopAttachTimer();

            if (_main != null)
            {
                _main.InternalTopologyLoaded -= HandleTopologyLoaded;
                _main.InternalParamChanged -= HandleParamChanged;
                _main.InternalCleared -= HandleCleared;
                _main = null;
            }
        }
    }
}