using System;
using System.Collections.Generic;
using Crestron.SimplSharp;
using Newtonsoft.Json.Linq;

namespace Pentair.IntelliCenter
{
    public class IntelliCenterSimplPlusModule : IDisposable
    {
        private static readonly CCriticalSection _registryLock = new CCriticalSection();
        private static readonly Dictionary<ushort, IntelliCenterSimplPlusModule> _instances =
            new Dictionary<ushort, IntelliCenterSimplPlusModule>();

        private ushort _moduleId;

        internal event Action<string, string, string> InternalParamChanged;
        internal event Action InternalTopologyLoaded;
        internal event Action InternalCleared;

        public void RegisterModuleId(ushort moduleId)
        {
            ushort key = moduleId > 0 ? moduleId : (ushort)1;
            _registryLock.Enter();
            try
            {
                if (_moduleId > 0 && _moduleId != key)
                {
                    IntelliCenterSimplPlusModule existing;
                    if (_instances.TryGetValue(_moduleId, out existing) && ReferenceEquals(existing, this))
                        _instances.Remove(_moduleId);
                }

                _moduleId = key;
                _instances[key] = this;
            }
            finally
            {
                _registryLock.Leave();
            }
        }

        internal static IntelliCenterSimplPlusModule GetInstance(ushort moduleId)
        {
            ushort key = moduleId > 0 ? moduleId : (ushort)1;
            _registryLock.Enter();
            try
            {
                IntelliCenterSimplPlusModule inst;
                return _instances.TryGetValue(key, out inst) ? inst : null;
            }
            finally { _registryLock.Leave(); }
        }

        internal IntelliCenterObject GetCircuitObjectByIndex(ushort circuitIndex)
        {
            string objNam = _stateStore.GetCircuitObjNam(circuitIndex);
            return string.IsNullOrEmpty(objNam) ? null : _stateStore.GetObject(objNam);
        }

        internal IntelliCenterObject GetPumpObjectByIndex(ushort pumpIndex)
        {
            string objNam = _stateStore.GetPumpObjNam(pumpIndex);
            return string.IsNullOrEmpty(objNam) ? null : _stateStore.GetObject(objNam);
        }

        internal void SetCircuitUseByIndex(ushort circuitIndex, string useValue)
        {
            string objNam = _stateStore.GetCircuitObjNam(circuitIndex);
            if (!string.IsNullOrEmpty(objNam) && !string.IsNullOrEmpty(useValue))
            {
                JObject cmd = IntelliCenterCommands.BuildSetLightColorMode(objNam, useValue);
                if (_debugEnabled)
                    CrestronConsole.PrintLine("IC TX (USE): {0}", cmd.ToString(Newtonsoft.Json.Formatting.None));

                _scheduler.Enqueue(cmd, OnSetParamListResponse);
            }
        }

        internal void SetCircuitActByIndex(ushort circuitIndex, string actValue)
        {
            string objNam = _stateStore.GetCircuitObjNam(circuitIndex);
            if (!string.IsNullOrEmpty(objNam) && !string.IsNullOrEmpty(actValue))
            {
                JObject cmd = IntelliCenterCommands.BuildSetLightAction(objNam, actValue);
                if (_debugEnabled)
                    CrestronConsole.PrintLine("IC TX (ACT): {0}", cmd.ToString(Newtonsoft.Json.Formatting.None));

                _scheduler.Enqueue(cmd, OnSetParamListResponse);
            }
        }

        private void OnSetParamListResponse(JObject response, bool timedOut)
        {
            if (timedOut || response == null)
            {
                if (_debugEnabled)
                    CrestronConsole.PrintLine("IC RX (SetParamList): TIMED OUT");
                return;
            }

            if (_debugEnabled)
                CrestronConsole.PrintLine("IC RX (SetParamList): {0}", response.ToString(Newtonsoft.Json.Formatting.None));

            _stateStore.ProcessGetParamList(response);
        }

        private void OnUserCommandResponse(JObject response, bool timedOut)
        {
            if (timedOut || response == null)
            {
                if (_debugEnabled)
                    CrestronConsole.PrintLine("IC RX (ucmd): TIMED OUT");
                return;
            }

            if (_debugEnabled)
                CrestronConsole.PrintLine("IC RX (ucmd): {0}", response.ToString(Newtonsoft.Json.Formatting.None));

            if (response["objectList"] != null)
                _stateStore.ProcessGetParamList(response);
            else if (response["answer"] != null)
                _stateStore.ProcessGetQuery(response);
        }

        private const int KeepaliveIntervalMs = 30000;
        private const int SubscriptionBatchSize = 10;
        private const int MasterOffBatchSize = 12;

        private readonly IntelliCenterTransport _transport;
        private readonly IntelliCenterRequestScheduler _scheduler;
        private readonly IntelliCenterStateStore _stateStore;

        private CTimer _keepaliveTimer;
        private bool _enableChemReporting;
        private bool _debugEnabled;
        private bool _isDisposed;
        private bool _hasPopulatedConfig;

        // ---------------------------------------------------------------------
        // Events for SIMPL+ REGISTEREVENT
        // ---------------------------------------------------------------------

        public event EventHandler<UshortEventArgs> OnConnectionChange;
        public event EventHandler<UshortEventArgs> OnConfigBusyChange;
        public event EventHandler<StringEventArgs> OnClearConfig;
        public event EventHandler<UshortEventArgs> OnServiceModeUpdate;
        public event EventHandler<UshortEventArgs> OnUnitsUpdate;
        public event EventHandler<AirTempEventArgs> OnAirTempUpdate;

        public event EventHandler<IndexedItemEventArgs> OnFeatureCircuitAssignment;
        public event EventHandler<IndexedItemEventArgs> OnFeatureCircuitUpdate;
        public event EventHandler<IndexedItemEventArgs> OnGroupCircuitAssignment;
        public event EventHandler<IndexedItemEventArgs> OnGroupCircuitUpdate;
        public event EventHandler<IndexedItemEventArgs> OnCircuitAssignment;
        public event EventHandler<IndexedItemEventArgs> OnCircuitUpdate;

        public event EventHandler<BodyEventArgs> OnBodyAssignmentComplete;
        public event EventHandler<BodyEventArgs> OnBodyStatusUpdate;
        public event EventHandler<BodyEventArgs> OnBodyLotmpUpdate;
        public event EventHandler<BodyEventArgs> OnBodyHitmpUpdate;
        public event EventHandler<BodyEventArgs> OnBodyTempUpdate;
        public event EventHandler<BodyEventArgs> OnBodyHtmodeUpdate;
        public event EventHandler<BodyEventArgs> OnBodyHeaterUpdate;
        public event EventHandler<BodyEventArgs> OnBodySrctypUpdate;

        public event EventHandler<ChlorEventArgs> OnChlorStatusUpdate;
        public event EventHandler<ChemEventArgs> OnChemStatusUpdate;

        public IntelliCenterSimplPlusModule()
        {
            _transport = new IntelliCenterTransport();
            _scheduler = new IntelliCenterRequestScheduler(_transport);
            _stateStore = new IntelliCenterStateStore();

            _transport.ConnectionStateChanged += HandleConnectionStateChanged;
            _scheduler.NotifyListReceived += HandleNotifyListReceived;
            _stateStore.ParamChanged += HandleParamChanged;
            _stateStore.TopologyLoaded += HandleTopologyLoaded;
                        
            CrestronEnvironment.ProgramStatusEventHandler += HandleProgramStatusEvent;
        }
         
        private void HandleProgramStatusEvent(eProgramStatusEventType programEventType)
        {
            if (programEventType == eProgramStatusEventType.Stopping)
            {
                    Shutdown();
            }
        }

        // ---------------------------------------------------------------------
        // Lifecycle & Configuration (Called from SIMPL+)
        // ---------------------------------------------------------------------

        public void Initialize(string ipAddress, ushort port, ushort reconnectDelaySeconds)
        {
            int targetPort = port > 0 ? (int)port : 6681;
            int delayMs = reconnectDelaySeconds > 0 ? (int)reconnectDelaySeconds * 1000 : 5000;
            _transport.Connect(ipAddress, targetPort, delayMs);
        }

        public void Shutdown()
        {
            StopKeepaliveTimer();
            _scheduler.ClearQueue();
            _transport.Disconnect();
            RaiseClearConfig("SHUTDOWN");
        }

        public void RefreshConfig()
        {
            if (!_transport.IsConnected)
                return;

            StartDiscoverySequence();
        }

        public void SetEnableChemReporting(ushort enable)
        {
            _enableChemReporting = enable > 0;
        }

        public void SetDebug(ushort enable)
        {
            _debugEnabled = enable > 0;
        }

        public void SetDefaultHybridHeatMode(ushort mode)
        {
            _stateStore.DefaultHybridHeatMode = (int)mode;
        }

        public void SendUserCommand(string commandText)
        {
            if (string.IsNullOrEmpty(commandText))
                return;

            string trimmed = commandText.Trim();
            string upper = trimmed.ToUpper();

            if (upper == "REFRESH" || upper == "REINIT")
            {
                RefreshConfig();
            }
            else if (upper == "DEBUG ON")
            {
                _debugEnabled = true;
                CrestronConsole.PrintLine("IntelliCenter debug ON");
            }
            else if (upper == "DEBUG OFF")
            {
                _debugEnabled = false;
                CrestronConsole.PrintLine("IntelliCenter debug OFF");
            }
            
            else if (trimmed.StartsWith("{"))
            {
                try
                {
                    JObject raw = JObject.Parse(trimmed);
                    if (_debugEnabled)
                        CrestronConsole.PrintLine("IC TX (ucmd): {0}", raw.ToString(Newtonsoft.Json.Formatting.None));

                    _scheduler.Enqueue(raw, OnUserCommandResponse);
                }
                catch (Exception ex)
                {
                    ErrorLog.Warn("IntelliCenter invalid ucmd JSON: {0}", ex.Message);
                }
            }

        }

        // ---------------------------------------------------------------------
        // System & Circuit Control (Called from SIMPL+)
        // ---------------------------------------------------------------------

        public void MasterOff()
        {
            if (!_transport.IsConnected)
                return;

            List<string> targets = _stateStore.GetAllControllableCircuitAndBodyObjNams();
            List<string> batch = new List<string>();

            for (int i = 0; i < targets.Count; i++)
            {
                batch.Add(targets[i]);
                if (batch.Count >= MasterOffBatchSize)
                {
                    _scheduler.Enqueue(IntelliCenterCommands.BuildBatchSetStatusOff(batch), null);
                    batch = new List<string>();
                }
            }

            if (batch.Count > 0)
            {
                _scheduler.Enqueue(IntelliCenterCommands.BuildBatchSetStatusOff(batch), null);
            }
        }

        public void SetFeatureCircuit(ushort index, ushort stateOn)
        {
            string objNam = _stateStore.GetFeatureCircuitObjNam(index);
            if (!string.IsNullOrEmpty(objNam))
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetCircuitStatus(objNam, stateOn > 0), null);
        }

        public void SetGroupCircuit(ushort index, ushort stateOn)
        {
            string objNam = _stateStore.GetGroupCircuitObjNam(index);
            if (!string.IsNullOrEmpty(objNam))
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetCircuitStatus(objNam, stateOn > 0), null);
        }

        public void SetCircuit(ushort index, ushort stateOn)
        {
            string objNam = _stateStore.GetCircuitObjNam(index);
            if (!string.IsNullOrEmpty(objNam))
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetCircuitStatus(objNam, stateOn > 0), null);
        }

        // ---------------------------------------------------------------------
        // Body & Heater Control (Called from SIMPL+)
        // ---------------------------------------------------------------------

        public void SetBodyState(ushort bodyId, ushort stateOn)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot != null)
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetCircuitStatus(slot.BodyObjNam, stateOn > 0), null);
        }
               
        public void SetBodyHeater(ushort bodyId, ushort heaterIndex)
        {
            if (heaterIndex == 0)
            {
                SetBodyHeaterOff(bodyId);
                return;
            }

            SelectBodyHeater(bodyId, heaterIndex);
        }

        public void SetBodyHeaterOff(ushort bodyId)
        {
            string json = _stateStore.BuildSetBodyHeaterOffPayload(bodyId);
            EnqueueRawJsonCommand("HeaterOff", json);
        }

        public void SelectBodyHeater(ushort bodyId, ushort heaterSlot)
        {
            if (heaterSlot < 1 || heaterSlot > IntelliCenterStateStore.MaxHeatersPerBody)
                return;

            string json = _stateStore.BuildSelectBodyHeaterPayload(bodyId, heaterSlot);
            EnqueueRawJsonCommand("HeaterSelect", json);
        }

        public void SetBodyHybridHeatMode(ushort bodyId, ushort heaterSlot, ushort mode)
        {
            if (mode == 0)
            {
                SetBodyHeaterOff(bodyId);
                return;
            }

            if (heaterSlot < 1 || heaterSlot > IntelliCenterStateStore.MaxHeatersPerBody)
                return;

            string json = _stateStore.BuildSetBodyHybridHeatModePayload(bodyId, heaterSlot, mode);
            EnqueueRawJsonCommand("HybridMode", json);
        }

        public void SetBody1HeaterOff()
        {
            SetBodyHeaterOff(1);
        }

        public void SelectBody1Heater(ushort heaterSlot)
        {
            SelectBodyHeater(1, heaterSlot);
        }

        public void SetBody2HeaterOff()
        {
            SetBodyHeaterOff(2);
        }

        public void SelectBody2Heater(ushort heaterSlot)
        {
            SelectBodyHeater(2, heaterSlot);
        }

        public void SetBodyHeaterWithMode(ushort bodyId, ushort heaterIndex, ushort mode)
        {
            if (mode == 0)
            {
                SetBodyHeaterOff(bodyId);
                return;
            }

            if (_stateStore.DoesBodyHeaterSupportModes(bodyId, heaterIndex))
            {
                SetBodyHybridHeatMode(bodyId, heaterIndex, mode);
                return;
            }

            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot == null || heaterIndex == 0 || heaterIndex > slot.HeaterObjNams.Count)
                return;

            string heaterObjNam = slot.HeaterObjNams[heaterIndex - 1];
            _scheduler.Enqueue(IntelliCenterCommands.BuildSetBodyHeaterSource(slot.BodyObjNam, heaterObjNam), OnSetParamListResponse);
            _scheduler.Enqueue(IntelliCenterCommands.BuildSetHeaterMode(heaterObjNam, mode), OnSetParamListResponse);
        }

        private void EnqueueRawJsonCommand(string label, string json)
        {
            if (string.IsNullOrEmpty(json))
                return;

            try
            {
                JObject cmd = JObject.Parse(json);
                if (_debugEnabled)
                    CrestronConsole.PrintLine("IC TX ({0}): {1}", label, cmd.ToString(Newtonsoft.Json.Formatting.None));

                _scheduler.Enqueue(cmd, OnSetParamListResponse);
            }
            catch (Exception ex)
            {
                ErrorLog.Warn("IntelliCenter {0} JSON error: {1}", label, ex.Message);
            }
        }

        public void SetBodyLotmp(ushort bodyId, ushort temp)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot != null)
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetBodyHeatSetpoint(slot.BodyObjNam, temp), null);
        }

        public void SetBodyHitmp(ushort bodyId, ushort temp)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot != null)
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetBodyCoolSetpoint(slot.BodyObjNam, temp), null);
        }

        public void OffsetBodyLotmp(ushort bodyId, short delta)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot == null)
                return;

            int current = ParseInt(_stateStore.GetParam(slot.BodyObjNam, "LOTMP"), 70);
            int next = current + delta;
            if (next < 40) next = 40;
            if (next > 104) next = 104;
            _scheduler.Enqueue(IntelliCenterCommands.BuildSetBodyHeatSetpoint(slot.BodyObjNam, next), null);
        }

        public void OffsetBodyHitmp(ushort bodyId, short delta)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot == null)
                return;

            int current = ParseInt(_stateStore.GetParam(slot.BodyObjNam, "HITMP"), 85);
            int next = current + delta;
            if (next < 40) next = 40;
            if (next > 104) next = 104;
            _scheduler.Enqueue(IntelliCenterCommands.BuildSetBodyCoolSetpoint(slot.BodyObjNam, next), null);
        }

        // ---------------------------------------------------------------------
        // IntelliChlor & IntelliChem Control (Called from SIMPL+)
        // ---------------------------------------------------------------------

        public void SetChlorPrimary(ushort bodyId, ushort percent)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot != null && !string.IsNullOrEmpty(slot.ChlorObjNam))
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetChlorPrimary(slot.ChlorObjNam, percent), null);
        }

        public void SetChlorSecondary(ushort bodyId, ushort percent)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot != null && !string.IsNullOrEmpty(slot.ChlorObjNam))
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetChlorSecondary(slot.ChlorObjNam, percent), null);
        }

        public void SetSuperChlor(ushort bodyId, ushort enable)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot != null && !string.IsNullOrEmpty(slot.ChlorObjNam))
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetChlorSuperChlor(slot.ChlorObjNam, enable > 0), null);
        }

        public void SetChemPhSetpoint(ushort bodyId, ushort scaledPh)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot != null && !string.IsNullOrEmpty(slot.ChemObjNam))
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetChemPhSetpoint(slot.ChemObjNam, scaledPh), null);
        }

        public void SetChemOrpSetpoint(ushort bodyId, ushort orpMv)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot != null && !string.IsNullOrEmpty(slot.ChemObjNam))
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetChemOrpSetpoint(slot.ChemObjNam, orpMv), null);
        }

        public void SetChemCalcium(ushort bodyId, ushort calc)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot != null && !string.IsNullOrEmpty(slot.ChemObjNam))
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetChemCalcium(slot.ChemObjNam, calc), null);
        }

        public void SetChemCyanuricAcid(ushort bodyId, ushort cyacid)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot != null && !string.IsNullOrEmpty(slot.ChemObjNam))
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetChemCyanuricAcid(slot.ChemObjNam, cyacid), null);
        }

        public void SetChemAlkalinity(ushort bodyId, ushort alk)
        {
            BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
            if (slot != null && !string.IsNullOrEmpty(slot.ChemObjNam))
                _scheduler.Enqueue(IntelliCenterCommands.BuildSetChemAlkalinity(slot.ChemObjNam, alk), null);
        }

        // ---------------------------------------------------------------------
        // Discovery & Subscription Flow
        // ---------------------------------------------------------------------

        private void StartDiscoverySequence()
        {
            StopKeepaliveTimer();
            RaiseConfigBusy(1);
            RaiseClearConfig("DISCOVERY");
            _stateStore.Clear();

            _scheduler.Enqueue(IntelliCenterCommands.BuildGetObjectsByType("SYSTEM",
                new string[] { "OBJTYP", "SUBTYP", "SNAME", "PROPNAME", "VER" }),
                OnDiscoveryStepResponse);

            _scheduler.Enqueue(IntelliCenterCommands.BuildGetObjectsByType("BODY",
                new string[] { "OBJTYP", "SUBTYP", "SNAME", "LOTMP", "HITMP", "HTMODE", "HTSRC", "SRCTYP" }),
                OnDiscoveryStepResponse);

            _scheduler.Enqueue(IntelliCenterCommands.BuildGetObjectsByType("HEATER",
                new string[] { "OBJTYP", "SUBTYP", "SNAME", "BODY" }),
                OnDiscoveryStepResponse);

            _scheduler.Enqueue(IntelliCenterCommands.BuildGetObjectsByType("CIRCUIT",
                new string[] { "OBJTYP", "SUBTYP", "SNAME", "FEAT", "USE" }),
                OnDiscoveryStepResponse);

            _scheduler.Enqueue(IntelliCenterCommands.BuildGetObjectsByType("CIRGRP",
                new string[] { "OBJTYP", "SUBTYP", "SNAME" }),
                OnDiscoveryStepResponse);

            _scheduler.Enqueue(IntelliCenterCommands.BuildGetObjectsByType("SENSE",
                new string[] { "OBJTYP", "SUBTYP", "SNAME" }),
                OnDiscoveryStepResponse);

            _scheduler.Enqueue(IntelliCenterCommands.BuildGetObjectsByType("CHEM",
                new string[] { "OBJTYP", "SUBTYP", "SNAME", "BODY" }),
                OnDiscoveryStepResponse);

            _scheduler.Enqueue(IntelliCenterCommands.BuildGetObjectsByType("PUMP",
                new string[] { "OBJTYP", "SUBTYP", "SNAME", "STATUS", "RPM", "PWR", "GPM" }),
                OnFinalDiscoveryStepResponse);
        }

        private void OnDiscoveryStepResponse(JObject response, bool timedOut)
        {
            if (!timedOut && response != null)
            {
                _stateStore.IngestDiscoveryObjectList(response);
            }
        }

        private void OnFinalDiscoveryStepResponse(JObject response, bool timedOut)
        {
            if (!timedOut && response != null)
            {
                _stateStore.IngestDiscoveryObjectList(response);
            }

            _stateStore.FinalizeDiscovery();
        }

        private void HandleConnectionStateChanged(bool isConnected)
        {
            RaiseConnectionChange(isConnected ? (ushort)1 : (ushort)0);

            if (isConnected)
            {
                StartDiscoverySequence();
            }
            else
            {
                StopKeepaliveTimer();
                RaiseConfigBusy(0);
                RaiseClearConfig("DISCONNECTED");
            }
        }

        private void HandleTopologyLoaded()
        {
            if (_debugEnabled)
            {
                CrestronConsole.PrintLine(
                    "IC Topology: Bodies={0}, Circuits={1}, Features={2}, Groups={3}, Pumps={4}, AirSensor={5}",
                    _stateStore.GetBodyCount(),
                    _stateStore.GetCircuitCount(),
                    _stateStore.GetFeatureCircuitCount(),
                    _stateStore.GetGroupCircuitCount(),
                    _stateStore.GetPumpCount(),
                    _stateStore.AirSensorObjNam);
                CrestronConsole.PrintLine("IC Objects: {0}", _stateStore.GetObjectTypeSummary());
            }
            
            EmitAllAssignments();
            Action topoCb = InternalTopologyLoaded;
            if (topoCb != null) topoCb();

            List<Dictionary<string, string[]>> batches =
                _stateStore.BuildSubscriptionBatches(SubscriptionBatchSize, _enableChemReporting);

            if (batches.Count == 0)
            {
                RaiseConfigBusy(0);
                StartKeepaliveTimer();
                return;
            }

            for (int i = 0; i < batches.Count; i++)
            {
                bool isLast = (i == batches.Count - 1);
                ResponseReceivedHandler cb = isLast
                    ? new ResponseReceivedHandler(OnFinalSubscriptionBatchResponse)
                    : new ResponseReceivedHandler(OnGetParamListResponse);

                _scheduler.Enqueue(IntelliCenterCommands.BuildRequestParamList(batches[i]), cb);
            }
        }

        private void OnFinalSubscriptionBatchResponse(JObject response, bool timedOut)
        {
            if (!timedOut && response != null)
            {
                _stateStore.ProcessGetParamList(response);
            }

            RaiseConfigBusy(0);
            StartKeepaliveTimer();
        }

        private void HandleNotifyListReceived(JObject notification)
        {
            _stateStore.ProcessNotifyList(notification);
        }

        private void OnGetParamListResponse(JObject response, bool timedOut)
        {
            if (!timedOut && response != null)
            {
                _stateStore.ProcessGetParamList(response);
            }
        }

        private void OnGetQueryResponse(JObject response, bool timedOut)
        {
            if (!timedOut && response != null)
            {
                _stateStore.ProcessGetQuery(response);
            }
            else if (timedOut)
            {
                RaiseConfigBusy(0);
            }
        }

        private void OnHardwareDefinitionResponse(JObject response, bool timedOut)
        {
            if (timedOut || response == null)
            {
                if (_debugEnabled)
                    CrestronConsole.PrintLine("IC: GetHardwareDefinition timed out or returned null.");
                RaiseConfigBusy(0);
                return;
            }

            if (_debugEnabled)
                CrestronConsole.PrintLine("IC: GetHardwareDefinition received, parsing topology...");

            _stateStore.ProcessGetHardwareDefinition(response);
        }

        // ---------------------------------------------------------------------
        // Assignment & Live Feedback Routing
        // ---------------------------------------------------------------------

        private void EmitAllAssignments()
        {
            _hasPopulatedConfig = true;
            // Bodies & Heaters
            int bodyCount = _stateStore.GetBodyCount();
            for (int id = 1; id <= bodyCount; id++)
            {
                BodySlotInfo slot = _stateStore.GetBodySlot(id);
                IntelliCenterObject bodyObj = _stateStore.GetObject(slot.BodyObjNam);
                if (bodyObj == null)
                    continue;

                BodyEventArgs args = new BodyEventArgs();
                args.BodyId = (ushort)id;
                args.BodyName = bodyObj.FriendlyName;
                args.LoTmp = ParseUshort(bodyObj.GetParam("LOTMP"), 0);
                args.HiTmp = ParseUshort(bodyObj.GetParam("HITMP"), 0);
                args.HtMode = bodyObj.GetParam("HTMODE");
                args.SrcType = bodyObj.GetParam("SRCTYP");
                args.SelectedHeater = (ushort)_stateStore.FindHeaterIndexForBody(id, bodyObj.GetParam("HTSRC"));

                string[] heaterNames = new string[slot.HeaterObjNams.Count];
                ushort[] heaterModes = new ushort[slot.HeaterObjNams.Count];
                for (int h = 0; h < slot.HeaterObjNams.Count; h++)
                {
                    IntelliCenterObject hObj = _stateStore.GetObject(slot.HeaterObjNams[h]);
                    heaterNames[h] = hObj != null ? hObj.FriendlyName : slot.HeaterObjNams[h];
                    heaterModes[h] = IntelliCenterStateStore.HeaterSupportsHybridMode(hObj) ? (ushort)1 : (ushort)0;
                }
                args.SetHeaters(heaterNames, heaterModes);

                if (!string.IsNullOrEmpty(slot.ChlorObjNam))
                {
                    IntelliCenterObject cObj = _stateStore.GetObject(slot.ChlorObjNam);
                    args.ChlorAssigned = 1;
                    args.ChlorName = cObj != null ? cObj.FriendlyName : slot.ChlorObjNam;
                }

                if (!string.IsNullOrEmpty(slot.ChemObjNam))
                {
                    IntelliCenterObject chObj = _stateStore.GetObject(slot.ChemObjNam);
                    args.ChemAssigned = 1;
                    args.ChemName = chObj != null ? chObj.FriendlyName : slot.ChemObjNam;
                }

                EventHandler<BodyEventArgs> handler = OnBodyAssignmentComplete;
                if (handler != null)
                    handler(this, args);
            }

            // Feature Circuits
            int featCount = _stateStore.GetFeatureCircuitCount();
            for (int i = 1; i <= featCount; i++)
            {
                IntelliCenterObject obj = _stateStore.GetObject(_stateStore.GetFeatureCircuitObjNam(i));
                if (obj != null)
                {
                    RaiseIndexedEvent(OnFeatureCircuitAssignment, (ushort)i, 1, obj.FriendlyName);
                }
            }

            // Group Circuits
            int grpCount = _stateStore.GetGroupCircuitCount();
            for (int i = 1; i <= grpCount; i++)
            {
                IntelliCenterObject obj = _stateStore.GetObject(_stateStore.GetGroupCircuitObjNam(i));
                if (obj != null)
                {
                    RaiseIndexedEvent(OnGroupCircuitAssignment, (ushort)i, 1, obj.FriendlyName);
                }
            }

            // All Circuits
            int circCount = _stateStore.GetCircuitCount();
            for (int i = 1; i <= circCount; i++)
            {
                IntelliCenterObject obj = _stateStore.GetObject(_stateStore.GetCircuitObjNam(i));
                if (obj != null)
                {
                    RaiseIndexedEvent(OnCircuitAssignment, (ushort)i, 1, obj.FriendlyName);
                }
            }
        }

        private void HandleParamChanged(string objNam, string paramKey, string newValue)
        {
            if (_debugEnabled)
            {
                CrestronConsole.PrintLine("IC Param: {0}.{1} = {2}", objNam, paramKey, newValue);
            }

            Action<string, string, string> paramCb = InternalParamChanged;
            if (paramCb != null) paramCb(objNam, paramKey, newValue);

            string key = (paramKey ?? string.Empty).ToUpper();

            // 1. System Object
            if (string.Equals(objNam, _stateStore.SystemObjNam, StringComparison.OrdinalIgnoreCase))
            {
                if (key == "MODE" || key == "UNIT")
                {
                    string u = (newValue ?? string.Empty).Trim().ToUpper();
                    ushort metric = (u == "METRIC" || u == "C") ? (ushort)1 : (ushort)0;
                    RaiseUshortEvent(OnUnitsUpdate, metric);
                }
                else if (key == "STATUS")
                {
                    string u = (newValue ?? string.Empty).Trim().ToUpper();
                    ushort svc = (u == "ON" || u == "READY" || u == "AUTO") ? (ushort)0 : (ushort)1;
                    RaiseUshortEvent(OnServiceModeUpdate, svc);
                }
                return;
            }

            // 2. Air Temp Sensor
            if (!string.IsNullOrEmpty(_stateStore.AirSensorObjNam) &&
                string.Equals(objNam, _stateStore.AirSensorObjNam, StringComparison.OrdinalIgnoreCase))
            {
                if (key == "PROBE" || key == "STATUS")
                {
                    short tempVal = ParseShort(_stateStore.GetParam(objNam, "PROBE"), 0);
                    string statusText = _stateStore.GetParam(objNam, "STATUS");
                    EventHandler<AirTempEventArgs> airHandler = OnAirTempUpdate;
                    if (airHandler != null)
                        airHandler(this, new AirTempEventArgs(tempVal, statusText));
                }
                return;
            }

            // 3. Body Updates
            int bodyId = _stateStore.FindBodyIdByObjNam(objNam);
            if (bodyId > 0)
            {
                RouteBodyParamUpdate((ushort)bodyId, objNam, key, newValue);
                return;
            }

            IntelliCenterObject changedObj = _stateStore.GetObject(objNam);
            if (changedObj != null &&
                string.Equals(changedObj.ObjTyp, "HEATER", StringComparison.OrdinalIgnoreCase) &&
                key == "MODE")
            {
                int count = _stateStore.GetBodyCount();
                for (int b = 1; b <= count; b++)
                {
                    int hIdx = _stateStore.FindHeaterIndexForBody(b, objNam);
                    if (hIdx > 0)
                    {
                        BodySlotInfo slot = _stateStore.GetBodySlot(b);
                        string activeHtsrc = _stateStore.GetParam(slot.BodyObjNam, "HTSRC");
                        if (string.Equals(activeHtsrc, objNam, StringComparison.OrdinalIgnoreCase))
                        {
                            BodyEventArgs hArgs = new BodyEventArgs();
                            hArgs.BodyId = (ushort)b;
                            hArgs.UshortData = (ushort)hIdx;
                            hArgs.HeaterMode = ParseUshort(newValue, 0);
                            RaiseBodyEvent(OnBodyHeaterUpdate, hArgs);
                        }
                    }
                }
                return;
            }

            // 4. Feature / Group / General Circuits
            if (key == "STATUS")
            {
                ushort isOn = IsOnValue(newValue) ? (ushort)1 : (ushort)0;

                int featIdx = _stateStore.FindFeatureCircuitIndex(objNam);
                if (featIdx > 0)
                    RaiseIndexedEvent(OnFeatureCircuitUpdate, (ushort)featIdx, isOn, newValue);

                int grpIdx = _stateStore.FindGroupCircuitIndex(objNam);
                if (grpIdx > 0)
                    RaiseIndexedEvent(OnGroupCircuitUpdate, (ushort)grpIdx, isOn, newValue);

                int circIdx = _stateStore.FindCircuitIndex(objNam);
                if (circIdx > 0)
                    RaiseIndexedEvent(OnCircuitUpdate, (ushort)circIdx, isOn, newValue);
            }

            // 5. IntelliChlor
            List<int> chlorBodies = _stateStore.FindBodyIdsByChlorObjNam(objNam);
            if (chlorBodies.Count > 0)
            {
                for (int i = 0; i < chlorBodies.Count; i++)
                    EmitChlorUpdate((ushort)chlorBodies[i], objNam);
                return;
            }

            // 6. IntelliChem
            List<int> chemBodies = _stateStore.FindBodyIdsByChemObjNam(objNam);
            if (chemBodies.Count > 0)
            {
                for (int i = 0; i < chemBodies.Count; i++)
                    EmitChemUpdate((ushort)chemBodies[i], objNam);
            }
        }

        private void RouteBodyParamUpdate(ushort bodyId, string bodyObjNam, string key, string newValue)
        {
            BodyEventArgs args = new BodyEventArgs();
            args.BodyId = bodyId;

            if (key == "STATUS")
            {
                args.UshortData = IsOnValue(newValue) ? (ushort)1 : (ushort)0;
                RaiseBodyEvent(OnBodyStatusUpdate, args);
            }
            else if (key == "LOTMP")
            {
                args.UshortData = ParseUshort(newValue, 0);
                RaiseBodyEvent(OnBodyLotmpUpdate, args);
            }
            else if (key == "HITMP")
            {
                args.UshortData = ParseUshort(newValue, 0);
                RaiseBodyEvent(OnBodyHitmpUpdate, args);
            }
            else if (key == "TEMP")
            {
                args.UshortData = ParseUshort(newValue, 0);
                RaiseBodyEvent(OnBodyTempUpdate, args);
            }
            else if (key == "HTMODE")
            {
                args.StringData = newValue;
                RaiseBodyEvent(OnBodyHtmodeUpdate, args);
            }
            else if (key == "HTSRC")
            {
                int heaterIdx = _stateStore.FindHeaterIndexForBody(bodyId, newValue);
                args.UshortData = (ushort)heaterIdx;
                if (heaterIdx > 0)
                {
                    BodySlotInfo slot = _stateStore.GetBodySlot(bodyId);
                    string hObjNam = slot.HeaterObjNams[heaterIdx - 1];
                    args.HeaterMode = ParseUshort(_stateStore.GetParam(hObjNam, "MODE"), 1);
                }
                RaiseBodyEvent(OnBodyHeaterUpdate, args);
            }
            else if (key == "SRCTYP")
            {
                args.StringData = newValue;
                RaiseBodyEvent(OnBodySrctypUpdate, args);
            }
        }

        private void EmitChlorUpdate(ushort bodyId, string chlorObjNam)
        {
            IntelliCenterObject obj = _stateStore.GetObject(chlorObjNam);
            if (obj == null)
                return;

            ChlorEventArgs args = new ChlorEventArgs();
            args.BodyId = bodyId;
            args.Prim = ParseUshort(obj.GetParam("PRIM"), 0);
            args.Sec = ParseUshort(obj.GetParam("SEC"), 0);
            args.Salt = ParseUshort(obj.GetParam("SALT"), 0);
            args.SuperChlor = IsOnValue(obj.GetParam("SUPER")) ? (ushort)1 : (ushort)0;
            args.Timeout = obj.GetParam("TIMOUT");

            args.ErrComms = IsOnValue(obj.GetParam("COMERR")) ? (ushort)1 : (ushort)0;
            args.ErrCurrent = IsOnValue(obj.GetParam("CURRENT")) ? (ushort)1 : (ushort)0;
            args.ErrDevice = IsOnValue(obj.GetParam("DEVICE")) ? (ushort)1 : (ushort)0;
            args.ErrSaltLo = IsOnValue(obj.GetParam("SALTLO")) ? (ushort)1 : (ushort)0;
            args.ErrVeryLo = IsOnValue(obj.GetParam("VERYLO")) ? (ushort)1 : (ushort)0;
            args.ErrVoltage = IsOnValue(obj.GetParam("VOLT")) ? (ushort)1 : (ushort)0;

            EventHandler<ChlorEventArgs> handler = OnChlorStatusUpdate;
            if (handler != null)
                handler(this, args);
        }

        private void EmitChemUpdate(ushort bodyId, string chemObjNam)
        {
            IntelliCenterObject obj = _stateStore.GetObject(chemObjNam);
            if (obj == null)
                return;

            ChemEventArgs args = new ChemEventArgs();
            args.BodyId = bodyId;
            args.PhSet = ParseScaledDecimalToUshort(obj.GetParam("PHSET"), 100);
            args.PhVal = ParseScaledDecimalToUshort(obj.GetParam("PHVAL"), 100);
            args.PhTnk = ParseUshort(obj.GetParam("PHTNK"), 0);
            args.PhFed = ParseUshort(obj.GetParam("PHFED"), 0);
            args.PhTim = ParseUshort(obj.GetParam("PHTIM"), 0);
            args.PhVol = ParseUshort(obj.GetParam("PHVOL"), 0);

            args.OrpSet = ParseUshort(obj.GetParam("ORPSET"), 0);
            args.OrpVal = ParseUshort(obj.GetParam("ORPVAL"), 0);
            args.OrpTnk = ParseUshort(obj.GetParam("ORPTNK"), 0);
            args.OrpFed = ParseUshort(obj.GetParam("ORPFED"), 0);
            args.OrpTim = ParseUshort(obj.GetParam("ORPTIM"), 0);
            args.OrpVol = ParseUshort(obj.GetParam("ORPVOL"), 0);

            args.Calc = ParseUshort(obj.GetParam("CALC"), 0);
            args.Cyacid = ParseUshort(obj.GetParam("CYACID"), 0);
            args.Alk = ParseUshort(obj.GetParam("ALK"), 0);
            args.SatIndex = ParseScaledDecimalToShort(obj.GetParam("SINDEX"), 100);
            args.Salt = ParseUshort(obj.GetParam("SALT"), 0);
            args.WaterTemp = ParseUshort(obj.GetParam("TEMP"), 0);

            args.ErrNoFlow = IsOnValue(obj.GetParam("NOFLO")) ? (ushort)1 : (ushort)0;
            args.ErrPhHi = IsOnValue(obj.GetParam("PHHI")) ? (ushort)1 : (ushort)0;
            args.ErrPhLo = IsOnValue(obj.GetParam("PHLO")) ? (ushort)1 : (ushort)0;
            args.ErrOrpHi = IsOnValue(obj.GetParam("ORPHI")) ? (ushort)1 : (ushort)0;
            args.ErrOrpLo = IsOnValue(obj.GetParam("ORPLO")) ? (ushort)1 : (ushort)0;
            args.ErrPhCont = IsOnValue(obj.GetParam("PHCHK")) ? (ushort)1 : (ushort)0;
            args.ErrOrpCont = IsOnValue(obj.GetParam("ORPCHK")) ? (ushort)1 : (ushort)0;
            args.ErrProbe = IsOnValue(obj.GetParam("PROBE")) ? (ushort)1 : (ushort)0;
            args.ErrPhLock = IsOnValue(obj.GetParam("LOCKOUT")) ? (ushort)1 : (ushort)0;
            args.ErrPhFed = IsOnValue(obj.GetParam("PHLIM")) ? (ushort)1 : (ushort)0;
            args.ErrOrpFed = IsOnValue(obj.GetParam("ORPLIM")) ? (ushort)1 : (ushort)0;
            args.ErrInvalid = IsOnValue(obj.GetParam("INVALID")) ? (ushort)1 : (ushort)0;
            args.ErrComms = IsOnValue(obj.GetParam("COMLNK")) ? (ushort)1 : (ushort)0;
            args.ErrRs485 = IsOnValue(obj.GetParam("COMERR")) ? (ushort)1 : (ushort)0;
            args.ErrMemory = IsOnValue(obj.GetParam("DEVICE")) ? (ushort)1 : (ushort)0;
            args.ErrCalib = IsOnValue(obj.GetParam("CALIB")) ? (ushort)1 : (ushort)0;

            EventHandler<ChemEventArgs> handler = OnChemStatusUpdate;
            if (handler != null)
                handler(this, args);
        }

        // ---------------------------------------------------------------------
        // Keepalive & Helpers
        // ---------------------------------------------------------------------

        private void StartKeepaliveTimer()
        {
            StopKeepaliveTimer();
            _keepaliveTimer = new CTimer(OnKeepaliveTick, null, KeepaliveIntervalMs, KeepaliveIntervalMs);
        }

        private void OnKeepaliveTick(object userSpecific)
        {
            if (_transport.IsConnected && !string.IsNullOrEmpty(_stateStore.SystemObjNam))
            {
                _scheduler.Enqueue(
                    IntelliCenterCommands.BuildGetParamList(_stateStore.SystemObjNam, new string[] { "MODE", "STATUS" }),
                    OnGetParamListResponse);
            }
        }

        private void StopKeepaliveTimer()
        {
            if (_keepaliveTimer != null)
            {
                _keepaliveTimer.Stop();
                _keepaliveTimer.Dispose();
                _keepaliveTimer = null;
            }
        }

        private void RaiseConnectionChange(ushort connected)
        {
            RaiseUshortEvent(OnConnectionChange, connected);
        }

        private void RaiseConfigBusy(ushort busy)
        {
            RaiseUshortEvent(OnConfigBusyChange, busy);
        }

        private void RaiseClearConfig(string reason)
        {
            if (!_hasPopulatedConfig)
                return;

            _hasPopulatedConfig = false;

            EventHandler<StringEventArgs> handler = OnClearConfig;
            if (handler != null)
                handler(this, new StringEventArgs(reason));
            
            Action clearCb = InternalCleared;
            if (clearCb != null) clearCb();
        }

        private void RaiseUshortEvent(EventHandler<UshortEventArgs> handler, ushort val)
        {
            if (handler != null)
                handler(this, new UshortEventArgs(val));
        }

        private void RaiseIndexedEvent(EventHandler<IndexedItemEventArgs> handler, ushort index, ushort uVal, string sVal)
        {
            if (handler != null)
                handler(this, new IndexedItemEventArgs(index, uVal, sVal));
        }

        private void RaiseBodyEvent(EventHandler<BodyEventArgs> handler, BodyEventArgs args)
        {
            if (handler != null)
                handler(this, args);
        }

        private static bool IsOnValue(string val)
        {
            if (string.IsNullOrEmpty(val))
                return false;
            string u = val.Trim().ToUpper();
            return u == "ON" || u == "1" || u == "TRUE" || u == "YES";
        }

        private static int ParseInt(string val, int fallback)
        {
            if (string.IsNullOrEmpty(val))
                return fallback;

            try
            {
                return int.Parse(val.Trim());
            }
            catch
            {
                return fallback;
            }
        }

        private static ushort ParseUshort(string val, ushort fallback)
        {
            if (string.IsNullOrEmpty(val))
                return fallback;

            try
            {
                return ushort.Parse(val.Trim());
            }
            catch
            {
                return fallback;
            }
        }

        private static short ParseShort(string val, short fallback)
        {
            if (string.IsNullOrEmpty(val))
                return fallback;

            try
            {
                return short.Parse(val.Trim());
            }
            catch
            {
                return fallback;
            }
        }

        private static ushort ParseScaledDecimalToUshort(string val, int scale)
        {
            if (string.IsNullOrEmpty(val))
                return 0;

            try
            {
                double parsed = double.Parse(val.Trim());
                int scaled = (int)Math.Round(parsed * scale);
                if (scaled < 0) scaled = 0;
                if (scaled > 65535) scaled = 65535;
                return (ushort)scaled;
            }
            catch
            {
                return 0;
            }
        }

        private static short ParseScaledDecimalToShort(string val, int scale)
        {
            if (string.IsNullOrEmpty(val))
                return 0;

            try
            {
                double parsed = double.Parse(val.Trim());
                int scaled = (int)Math.Round(parsed * scale);
                if (scaled < -32768) scaled = -32768;
                if (scaled > 32767) scaled = 32767;
                return (short)scaled;
            }
            catch
            {
                return 0;
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            Shutdown();

            _transport.ConnectionStateChanged -= HandleConnectionStateChanged;
            _scheduler.NotifyListReceived -= HandleNotifyListReceived;
            _stateStore.ParamChanged -= HandleParamChanged;
            _stateStore.TopologyLoaded -= HandleTopologyLoaded;

            _scheduler.Dispose();
            _transport.Dispose();
            CrestronEnvironment.ProgramStatusEventHandler -= HandleProgramStatusEvent;

            _registryLock.Enter();
            try
            {
                IntelliCenterSimplPlusModule existing;
                if (_moduleId > 0 && _instances.TryGetValue(_moduleId, out existing) && ReferenceEquals(existing, this))
                    _instances.Remove(_moduleId);
            }
            finally
            {
                _registryLock.Leave();
            }
        }
    }
}