using System;
using System.Collections.Generic;
using Crestron.SimplSharp;

namespace Pentair.IntelliCenter
{
    public class IntelliCenterCircuitModule : IDisposable
    {
        private static readonly Dictionary<ushort, string> UseIdToPentair =
            new Dictionary<ushort, string>();
        private static readonly Dictionary<string, ushort> PentairToUseId =
            new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<ushort, string> DimmerIdToLevel =
            new Dictionary<ushort, string>();
        private static readonly Dictionary<string, ushort> LevelToDimmerId =
            new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);

        static IntelliCenterCircuitModule()
        {
            // Matches Analog Initialize 1d..29d (+ 30d IB Magenta)
            AddUseMap(1, "ROTATE");
            AddUseMap(2, "STOP");
            AddUseMap(3, "SYNC");
            AddUseMap(4, "SWIM");
            AddUseMap(5, "HOLD");
            AddUseMap(6, "RECALL");
            AddUseMap(7, "MODE");
            AddUseMap(8, "RESET");
            AddUseMap(9, "THUMP");

            AddUseMap(11, "SAMMOD"); // SAM Color Mode
            PentairToUseId["COLORS"] = 11; // Optional fallback alias for feedback
            AddUseMap(12, "PARTY");
            AddUseMap(13, "ROMAN");
            AddUseMap(14, "CARIB");
            AddUseMap(15, "AMERCA");
            AddUseMap(16, "SSET");
            AddUseMap(17, "ROYAL");

            AddUseMap(18, "BLUE");     // SAM Colors
            AddUseMap(19, "GREEN");
            AddUseMap(20, "LITGRN");
            PentairToUseId["LTGRN"] = 20;  // Optional fallback alias for feedback
            AddUseMap(21, "RED");
            AddUseMap(22, "LTRED");
            AddUseMap(23, "MAGNTA");
            AddUseMap(24, "AQUA");
            AddUseMap(25, "WHITE");

            AddUseMap(26, "BLUER");    // IntelliBrite Colors
            AddUseMap(27, "GREENR");
            AddUseMap(28, "REDR");
            AddUseMap(29, "WHITER");
            AddUseMap(30, "MAGNTAR");

            // Dimmer presets 1d..9d
            AddDimmerMap(1, "30");
            AddDimmerMap(2, "40");
            AddDimmerMap(3, "50");
            AddDimmerMap(4, "60");
            AddDimmerMap(5, "70");
            AddDimmerMap(6, "75");
            AddDimmerMap(7, "80");
            AddDimmerMap(8, "90");
            AddDimmerMap(9, "100");
        }

        private static void AddUseMap(ushort id, string code)
        {
            UseIdToPentair[id] = code;
            PentairToUseId[code] = id;
        }

        private static void AddDimmerMap(ushort id, string level)
        {
            DimmerIdToLevel[id] = level;
            LevelToDimmerId[level] = id;
        }

        private IntelliCenterSimplPlusModule _main;
        private ushort _mainModuleId = 1;
        private ushort _circuitNumber;
        private string _boundObjNam = string.Empty;
        private CTimer _attachTimer;
        private bool _isDisposed;

        public event EventHandler<UshortEventArgs> OnStatusChange;
        public event EventHandler<UshortEventArgs> OnDimmerChange;
        public event EventHandler<UshortEventArgs> OnUseChange;
        public event EventHandler<StringEventArgs> OnSubtypeChange;

        public IntelliCenterCircuitModule() { }

        public void Initialize(ushort mainModuleId, ushort circuitNumber)
        {
            _mainModuleId = mainModuleId > 0 ? mainModuleId : (ushort)1;
            _circuitNumber = circuitNumber;
            TryAttachToMain();
        }

        public void SetCircuitStatus(ushort stateOn)
        {
            if (_main != null && _circuitNumber > 0)
                _main.SetCircuit(_circuitNumber, stateOn);
        }

        public void SetDimmer(ushort dimmerPreset)
        {
            if (_main == null || _circuitNumber == 0)
                return;

            string level;
            if (DimmerIdToLevel.TryGetValue(dimmerPreset, out level))
            {
                _main.SetCircuitActByIndex(_circuitNumber, level);
            }
        }

        public void SetUse(ushort useId)
        {
            if (_main == null || _circuitNumber == 0)
                return;

            string code;
            if (UseIdToPentair.TryGetValue(useId, out code))
            {
                _main.SetCircuitUseByIndex(_circuitNumber, code);
            }
        }

      
        // ---------------------------------------------------------------------
        // Main Engine Attachment & Event Routing
        // ---------------------------------------------------------------------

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
            RaiseUshort(OnStatusChange, 0);
            RaiseUshort(OnDimmerChange, 0);
            RaiseUshort(OnUseChange, 0);
            RaiseString(OnSubtypeChange, string.Empty);
        }

        private void RefreshBinding()
        {
            if (_main == null || _circuitNumber == 0)
                return;

            IntelliCenterObject obj = _main.GetCircuitObjectByIndex(_circuitNumber);
            if (obj == null)
                return;

            _boundObjNam = obj.ObjNam;
            RaiseString(OnSubtypeChange, obj.SubTyp);

            EmitStatus(obj.GetParam("STATUS"));
            EmitUse(obj.GetParam("USE"));
            EmitDimmer(obj.GetParam("ACT"));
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
                EmitStatus(newValue);
            else if (key == "USE")
                EmitUse(newValue);
            else if (key == "ACT")
                EmitDimmer(newValue);
            else if (key == "SUBTYP")
                RaiseString(OnSubtypeChange, newValue);
        }

        private void EmitStatus(string val)
        {
            if (string.IsNullOrEmpty(val))
                return;

            string u = val.Trim().ToUpper();
            ushort on = (u == "ON" || u == "1") ? (ushort)1 : (ushort)0;
            RaiseUshort(OnStatusChange, on);
        }

        private void EmitUse(string val)
        {
            if (string.IsNullOrEmpty(val))
                return;

            ushort id;
            if (PentairToUseId.TryGetValue(val.Trim(), out id))
            {
                RaiseUshort(OnUseChange, id);
            }
        }

        private void EmitDimmer(string val)
        {
            if (string.IsNullOrEmpty(val))
                return;

            ushort id;
            if (LevelToDimmerId.TryGetValue(val.Trim(), out id))
            {
                RaiseUshort(OnDimmerChange, id);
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
                handler(this, new StringEventArgs(val));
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