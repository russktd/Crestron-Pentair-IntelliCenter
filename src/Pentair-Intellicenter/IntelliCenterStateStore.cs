using System;
using System.Collections.Generic;
using Crestron.SimplSharp;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Pentair.IntelliCenter
{
    public delegate void ObjectParamChangedHandler(string objNam, string paramKey, string newValue);
    public delegate void TopologyLoadedHandler();

    public class IntelliCenterObject
    {
        public string ObjNam { get; set; }
        public string ObjTyp { get; set; }
        public string SubTyp { get; set; }
        public string FriendlyName { get; set; }
        public Dictionary<string, string> Params { get; private set; }

        public IntelliCenterObject(string objNam)
        {
            ObjNam = objNam;
            ObjTyp = string.Empty;
            SubTyp = string.Empty;
            FriendlyName = string.Empty;
            Params = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public string GetParam(string key)
        {
            string val;
            if (Params.TryGetValue(key, out val))
                return val;
            return string.Empty;
        }
    }

    public class BodySlotInfo
    {
        public ushort BodyId { get; set; }
        public string BodyObjNam { get; set; }
        public List<string> HeaterObjNams { get; private set; }
        public string ChlorObjNam { get; set; }
        public string ChemObjNam { get; set; }

        public BodySlotInfo(ushort bodyId, string bodyObjNam)
        {
            BodyId = bodyId;
            BodyObjNam = bodyObjNam;
            HeaterObjNams = new List<string>();
            ChlorObjNam = string.Empty;
            ChemObjNam = string.Empty;
        }
    }

    public class IntelliCenterStateStore
    {
        public const int MaxBodies = 2;
        public const int MaxHeatersPerBody = 8;
        public const int MaxFeatureCircuits = 30;
        public const int MaxGroupCircuits = 30;
        public const int MaxCircuits = 60;

        // Pentair ETi Hybrid HTMODE values
        public const int HybridModeGasOnly = 7;
        public const int HybridModeHeatPump = 8;
        public const int HybridModeHybrid = 9;
        public const int HybridModeDual = 10;

        private class ParamChange
        {
            public string ObjNam;
            public string Key;
            public string Value;
        }

        private readonly CCriticalSection _lock = new CCriticalSection();
        private readonly Dictionary<string, IntelliCenterObject> _objects =
            new Dictionary<string, IntelliCenterObject>(StringComparer.OrdinalIgnoreCase);

        // Indexed topology tables (0-based internally, exposed 1-based for SIMPL+)
        private readonly List<BodySlotInfo> _bodies = new List<BodySlotInfo>();
        private readonly List<string> _featureCircuits = new List<string>();
        private readonly List<string> _groupCircuits = new List<string>();
        private readonly List<string> _allCircuits = new List<string>();
        private readonly List<string> _pumps = new List<string>();

        //private string _systemObjNam = "SYSTEM";
        private string _systemObjNam = string.Empty;
        private string _airSensorObjNam = string.Empty;
        private int _defaultHybridHeatMode = HybridModeHybrid;

        public event ObjectParamChangedHandler ParamChanged;
        public event TopologyLoadedHandler TopologyLoaded;

        public int DefaultHybridHeatMode
        {
            get
            {
                _lock.Enter();
                try { return _defaultHybridHeatMode; }
                finally { _lock.Leave(); }
            }
            set
            {
                _lock.Enter();
                try { _defaultHybridHeatMode = NormalizeHybridHeatMode(value); }
                finally { _lock.Leave(); }
            }
        }

        public void Clear()
        {
            _lock.Enter();
            try
            {
                _objects.Clear();
                _bodies.Clear();
                _featureCircuits.Clear();
                _groupCircuits.Clear();
                _allCircuits.Clear();
                _systemObjNam = "SYSTEM";
                _airSensorObjNam = string.Empty;
                _pumps.Clear();
            }
            finally
            {
                _lock.Leave();
            }
        }

        // ---------------------------------------------------------------------
        // Incoming Payload Processors
        // ---------------------------------------------------------------------

        public void ProcessGetHardwareDefinition(JObject response)
        {
            if (response == null)
                return;

            JArray answerList = response["answer"] as JArray;
            if (answerList == null)
                return;

            List<ParamChange> unusedChanges = new List<ParamChange>();

            _lock.Enter();
            try
            {
                for (int i = 0; i < answerList.Count; i++)
                {
                    JObject entry = answerList[i] as JObject;
                    if (entry != null)
                    {
                        ProcessObjectEntryLocked(entry, unusedChanges, false);
                    }
                }

                RebuildTopologyIndicesLocked();
            }
            finally
            {
                _lock.Leave();
            }

            TopologyLoadedHandler topoHandler = TopologyLoaded;
            if (topoHandler != null)
            {
                topoHandler();
            }
        }

        public void IngestDiscoveryObjectList(JObject response)
        {
            if (response == null)
                return;

            JArray objectList = response["objectList"] as JArray;
            if (objectList == null)
                return;

            List<ParamChange> unusedChanges = new List<ParamChange>();

            _lock.Enter();
            try
            {
                for (int i = 0; i < objectList.Count; i++)
                {
                    JObject entry = objectList[i] as JObject;
                    if (entry != null)
                    {
                        ProcessObjectEntryLocked(entry, unusedChanges, false);
                    }
                }
            }
            finally
            {
                _lock.Leave();
            }
        }

        public void FinalizeDiscovery()
        {
            _lock.Enter();
            try
            {
                RebuildTopologyIndicesLocked();
            }
            finally
            {
                _lock.Leave();
            }

            TopologyLoadedHandler topoHandler = TopologyLoaded;
            if (topoHandler != null)
            {
                topoHandler();
            }
        }

        public void ProcessGetParamList(JObject response)
        {
            if (response == null)
                return;

            JArray objectList = response["objectList"] as JArray;
            if (objectList == null)
                return;

            List<ParamChange> changes = new List<ParamChange>();

            _lock.Enter();
            try
            {
                for (int i = 0; i < objectList.Count; i++)
                {
                    JObject entry = objectList[i] as JObject;
                    if (entry != null)
                    {
                        ProcessObjectEntryLocked(entry, changes, true);
                    }
                }
            }
            finally
            {
                _lock.Leave();
            }

            RaiseParamChanges(changes);
        }

        public void ProcessNotifyList(JObject notification)
        {
            if (notification == null)
                return;

            JArray objectList = notification["objectList"] as JArray;
            if (objectList == null)
                return;

            List<ParamChange> changes = new List<ParamChange>();

            _lock.Enter();
            try
            {
                for (int i = 0; i < objectList.Count; i++)
                {
                    JObject entry = objectList[i] as JObject;
                    if (entry == null)
                        continue;

                    string objNam = GetString(entry, "objnam");
                    if (string.IsNullOrEmpty(objNam))
                        continue;

                    IntelliCenterObject obj = GetOrCreateObjectLocked(objNam);

                    JArray changeList = entry["changes"] as JArray;
                    if (changeList != null)
                    {
                        for (int j = 0; j < changeList.Count; j++)
                        {
                            JObject changeObj = changeList[j] as JObject;
                            if (changeObj != null)
                            {
                                ApplyParamsLocked(obj, changeObj, changes, true);
                            }
                        }
                    }

                    JObject paramObj = entry["params"] as JObject;
                    if (paramObj != null)
                    {
                        ApplyParamsLocked(obj, paramObj, changes, true);
                    }
                }
            }
            finally
            {
                _lock.Leave();
            }

            RaiseParamChanges(changes);
        }

        public void ProcessGetQuery(JObject response)
        {
            if (response == null)
                return;

            string queryName = GetString(response, "queryName");
            if (string.Equals(queryName, "GetHardwareDefinition", StringComparison.OrdinalIgnoreCase))
            {
                ProcessGetHardwareDefinition(response);
                return;
            }

            JArray answerList = response["answer"] as JArray;
            if (answerList == null)
                return;

            List<ParamChange> changes = new List<ParamChange>();

            _lock.Enter();
            try
            {
                for (int i = 0; i < answerList.Count; i++)
                {
                    JObject entry = answerList[i] as JObject;
                    if (entry != null)
                    {
                        ProcessObjectEntryLocked(entry, changes, true);
                    }
                }
            }
            finally
            {
                _lock.Leave();
            }

            RaiseParamChanges(changes);
        }

        // ---------------------------------------------------------------------
        // Subscription Batch Builder
        // ---------------------------------------------------------------------

        public List<Dictionary<string, string[]>> BuildSubscriptionBatches(int maxObjectsPerBatch, bool includeChem)
        {
            int batchSize = maxObjectsPerBatch > 0 ? maxObjectsPerBatch : 10;
            List<Dictionary<string, string[]>> batches = new List<Dictionary<string, string[]>>();
            Dictionary<string, string[]> current = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

            _lock.Enter();
            try
            {
                if (!string.IsNullOrEmpty(_systemObjNam))
                {
                    AddToBatch(batches, ref current, batchSize, _systemObjNam, new string[]
                    {
                        "MODE", "STATUS", "VACFLO", "UNIT", "VER", "PROPNAME", "SNAME"
                    });
                }

                if (!string.IsNullOrEmpty(_airSensorObjNam))
                {
                    AddToBatch(batches, ref current, batchSize, _airSensorObjNam, new string[]
                    {
                        "PROBE", "STATUS", "SNAME"
                    });
                }

                for (int i = 0; i < _bodies.Count; i++)
                {
                    BodySlotInfo b = _bodies[i];
                    AddToBatch(batches, ref current, batchSize, b.BodyObjNam, new string[]
                    {
                        "STATUS", "TEMP", "LOTMP", "HITMP", "HTMODE", "HTSRC", "SRCTYP", "SNAME"
                    });

                    for (int h = 0; h < b.HeaterObjNams.Count; h++)
                    {
                        AddToBatch(batches, ref current, batchSize, b.HeaterObjNams[h], new string[]
                        {
                            "STATUS", "BODY", "MODE", "HTMODE", "SNAME", "SUBTYP"
                        });
                    }

                    if (includeChem)
                    {
                        if (!string.IsNullOrEmpty(b.ChlorObjNam))
                        {
                            AddToBatch(batches, ref current, batchSize, b.ChlorObjNam, new string[]
                            {
                                "PRIM", "SEC", "SALT", "SUPER", "TIMOUT", "STATUS",
                                "COMERR", "CURRENT", "DEVICE", "SALTLO", "VERYLO", "VOLT", "SNAME"
                            });
                        }

                        if (!string.IsNullOrEmpty(b.ChemObjNam))
                        {
                            AddToBatch(batches, ref current, batchSize, b.ChemObjNam, new string[]
                            {
                                "PHSET", "PHVAL", "PHTNK", "PHFED", "PHTIM", "PHVOL",
                                "ORPSET", "ORPVAL", "ORPTNK", "ORPFED", "ORPTIM", "ORPVOL",
                                "CALC", "CYACID", "ALK", "SINDEX", "SALT", "TEMP",
                                "NOFLO", "PHHI", "PHLO", "ORPHI", "ORPLO", "PHCHK", "ORPCHK",
                                "PROBE", "LOCKOUT", "PHLIM", "ORPLIM", "INVALID", "COMLNK",
                                "COMERR", "DEVICE", "CALIB", "SNAME"
                            });
                        }
                    }
                }

                for (int i = 0; i < _allCircuits.Count; i++)
                {
                    AddToBatch(batches, ref current, batchSize, _allCircuits[i], new string[]
                    {
                        "STATUS", "SNAME", "USE", "ACT", "FEAT"
                    });
                }

                for (int i = 0; i < _featureCircuits.Count; i++)
                {
                    AddToBatch(batches, ref current, batchSize, _featureCircuits[i], new string[]
                    {
                        "STATUS", "SNAME", "USE", "ACT", "FEAT"
                    });
                }

                for (int i = 0; i < _groupCircuits.Count; i++)
                {
                    AddToBatch(batches, ref current, batchSize, _groupCircuits[i], new string[]
                    {
                        "STATUS", "SNAME"
                    });
                }

                for (int i = 0; i < _pumps.Count; i++)
                {
                    AddToBatch(batches, ref current, batchSize, _pumps[i], new string[]
                    {
                        "STATUS", "SNAME", "SUBTYP", "RPM", "PWR", "GPM"
                    });
                }

                if (current.Count > 0)
                {
                    batches.Add(current);
                }
            }
            finally
            {
                _lock.Leave();
            }

            return batches;
        }

        private static void AddToBatch(
            List<Dictionary<string, string[]>> batches,
            ref Dictionary<string, string[]> current,
            int batchSize,
            string objNam,
            string[] keys)
        {
            if (string.IsNullOrEmpty(objNam) || current.ContainsKey(objNam))
                return;

            current[objNam] = keys;
            if (current.Count >= batchSize)
            {
                batches.Add(current);
                current = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            }
        }

        // ---------------------------------------------------------------------
        // Heater Selection & ETi Hybrid HTMODE Payload Builders
        // ---------------------------------------------------------------------

        public string GetBodyHeaterObjNam(int oneBasedBodyId, int oneBasedHeaterSlot)
        {
            _lock.Enter();
            try
            {
                return GetBodyHeaterObjNamLocked(oneBasedBodyId, oneBasedHeaterSlot);
            }
            finally
            {
                _lock.Leave();
            }
        }

        public bool DoesBodyHeaterSupportModes(int oneBasedBodyId, int oneBasedHeaterSlot)
        {
            _lock.Enter();
            try
            {
                string heaterObjNam = GetBodyHeaterObjNamLocked(oneBasedBodyId, oneBasedHeaterSlot);
                if (string.IsNullOrEmpty(heaterObjNam))
                    return false;

                IntelliCenterObject heater;
                if (!_objects.TryGetValue(heaterObjNam, out heater))
                    return false;

                return HeaterSupportsHybridMode(heater);
            }
            finally
            {
                _lock.Leave();
            }
        }

        public string BuildSetBodyHeaterOffPayload(int oneBasedBodyId)
        {
            string bodyObjNam = string.Empty;

            _lock.Enter();
            try
            {
                int bodyIdx = oneBasedBodyId - 1;
                if (bodyIdx >= 0 && bodyIdx < _bodies.Count)
                    bodyObjNam = _bodies[bodyIdx].BodyObjNam;
            }
            finally
            {
                _lock.Leave();
            }

            if (string.IsNullOrEmpty(bodyObjNam))
                return string.Empty;

            JObject parameters = new JObject();
            parameters["HTSRC"] = "00000";
            return BuildSetParamListJson(bodyObjNam, parameters);
        }

        public string BuildSelectBodyHeaterPayload(int oneBasedBodyId, int oneBasedHeaterSlot)
        {
            string bodyObjNam = string.Empty;
            string heaterObjNam = string.Empty;
            bool supportsModes = false;
            int defaultMode = HybridModeHybrid;

            _lock.Enter();
            try
            {
                int bodyIdx = oneBasedBodyId - 1;
                if (bodyIdx < 0 || bodyIdx >= _bodies.Count)
                    return string.Empty;

                BodySlotInfo slot = _bodies[bodyIdx];
                bodyObjNam = slot.BodyObjNam;

                int heaterIdx = oneBasedHeaterSlot - 1;
                if (heaterIdx < 0 || heaterIdx >= slot.HeaterObjNams.Count)
                    return string.Empty;

                heaterObjNam = slot.HeaterObjNams[heaterIdx];

                IntelliCenterObject heater;
                if (_objects.TryGetValue(heaterObjNam, out heater))
                    supportsModes = HeaterSupportsHybridMode(heater);

                defaultMode = _defaultHybridHeatMode;
            }
            finally
            {
                _lock.Leave();
            }

            if (string.IsNullOrEmpty(bodyObjNam) || string.IsNullOrEmpty(heaterObjNam))
                return string.Empty;

            JObject parameters = new JObject();
            parameters["HTSRC"] = heaterObjNam;

            if (supportsModes)
            {
                parameters["HTMODE"] = NormalizeHybridHeatMode(defaultMode).ToString();
            }

            return BuildSetParamListJson(bodyObjNam, parameters);
        }

        public string BuildSetBodyHybridHeatModePayload(int oneBasedBodyId, int oneBasedHeaterSlot, int mode)
        {
            string bodyObjNam = string.Empty;
            string heaterObjNam = string.Empty;
            bool supportsModes = false;

            _lock.Enter();
            try
            {
                int bodyIdx = oneBasedBodyId - 1;
                if (bodyIdx < 0 || bodyIdx >= _bodies.Count)
                    return string.Empty;

                BodySlotInfo slot = _bodies[bodyIdx];
                bodyObjNam = slot.BodyObjNam;

                int heaterIdx = oneBasedHeaterSlot - 1;
                if (heaterIdx < 0 || heaterIdx >= slot.HeaterObjNams.Count)
                    return string.Empty;

                heaterObjNam = slot.HeaterObjNams[heaterIdx];

                IntelliCenterObject heater;
                if (_objects.TryGetValue(heaterObjNam, out heater))
                    supportsModes = HeaterSupportsHybridMode(heater);
            }
            finally
            {
                _lock.Leave();
            }

            if (string.IsNullOrEmpty(bodyObjNam) || string.IsNullOrEmpty(heaterObjNam) || !supportsModes)
                return string.Empty;

            JObject parameters = new JObject();
            parameters["HTSRC"] = heaterObjNam;
            parameters["HTMODE"] = NormalizeHybridHeatMode(mode).ToString();
            return BuildSetParamListJson(bodyObjNam, parameters);
        }

        public static int NormalizeHybridHeatMode(int mode)
        {
            if (mode >= HybridModeGasOnly && mode <= HybridModeDual)
                return mode;
            return HybridModeHybrid;
        }

        private string GetBodyHeaterObjNamLocked(int oneBasedBodyId, int oneBasedHeaterSlot)
        {
            int bodyIdx = oneBasedBodyId - 1;
            if (bodyIdx < 0 || bodyIdx >= _bodies.Count)
                return string.Empty;

            List<string> heaters = _bodies[bodyIdx].HeaterObjNams;
            int heaterIdx = oneBasedHeaterSlot - 1;
            if (heaterIdx < 0 || heaterIdx >= heaters.Count)
                return string.Empty;

            return heaters[heaterIdx];
        }

        private static string BuildSetParamListJson(string objNam, JObject parameters)
        {
            JObject item = new JObject();
            item["objnam"] = objNam;
            item["params"] = parameters;

            JArray list = new JArray();
            list.Add(item);

            JObject payload = new JObject();
            payload["command"] = "SetParamList";
            payload["objectList"] = list;

            return payload.ToString(Formatting.None);
        }

        // ---------------------------------------------------------------------
        // Indexed Topology Lookups (1-Based for SIMPL+)
        // ---------------------------------------------------------------------

        public string SystemObjNam
        {
            get { return _systemObjNam; }
        }

        public string AirSensorObjNam
        {
            get { return _airSensorObjNam; }
        }

        public IntelliCenterObject GetObject(string objNam)
        {
            if (string.IsNullOrEmpty(objNam))
                return null;

            _lock.Enter();
            try
            {
                IntelliCenterObject obj;
                return _objects.TryGetValue(objNam, out obj) ? obj : null;
            }
            finally
            {
                _lock.Leave();
            }
        }

        public string GetParam(string objNam, string key)
        {
            if (string.IsNullOrEmpty(objNam) || string.IsNullOrEmpty(key))
                return string.Empty;

            _lock.Enter();
            try
            {
                IntelliCenterObject obj;
                if (_objects.TryGetValue(objNam, out obj))
                    return obj.GetParam(key);
                return string.Empty;
            }
            finally
            {
                _lock.Leave();
            }
        }

        public int GetBodyCount()
        {
            _lock.Enter();
            try { return _bodies.Count; }
            finally { _lock.Leave(); }
        }

        public BodySlotInfo GetBodySlot(int oneBasedBodyId)
        {
            _lock.Enter();
            try
            {
                int idx = oneBasedBodyId - 1;
                if (idx >= 0 && idx < _bodies.Count)
                    return _bodies[idx];
                return null;
            }
            finally
            {
                _lock.Leave();
            }
        }

        public int FindBodyIdByObjNam(string bodyObjNam)
        {
            _lock.Enter();
            try
            {
                for (int i = 0; i < _bodies.Count; i++)
                {
                    if (string.Equals(_bodies[i].BodyObjNam, bodyObjNam, StringComparison.OrdinalIgnoreCase))
                        return i + 1;
                }
                return 0;
            }
            finally
            {
                _lock.Leave();
            }
        }

        public int FindHeaterIndexForBody(int oneBasedBodyId, string heaterObjNam)
        {
            _lock.Enter();
            try
            {
                int idx = oneBasedBodyId - 1;
                if (idx < 0 || idx >= _bodies.Count)
                    return 0;

                List<string> heaters = _bodies[idx].HeaterObjNams;
                for (int i = 0; i < heaters.Count; i++)
                {
                    if (string.Equals(heaters[i], heaterObjNam, StringComparison.OrdinalIgnoreCase))
                        return i + 1;
                }
                return 0;
            }
            finally
            {
                _lock.Leave();
            }
        }

        public List<int> FindBodyIdsByChlorObjNam(string chlorObjNam)
        {
            List<int> ids = new List<int>();
            _lock.Enter();
            try
            {
                for (int i = 0; i < _bodies.Count; i++)
                {
                    if (string.Equals(_bodies[i].ChlorObjNam, chlorObjNam, StringComparison.OrdinalIgnoreCase))
                        ids.Add(i + 1);
                }
            }
            finally
            {
                _lock.Leave();
            }
            return ids;
        }

        public List<int> FindBodyIdsByChemObjNam(string chemObjNam)
        {
            List<int> ids = new List<int>();
            _lock.Enter();
            try
            {
                for (int i = 0; i < _bodies.Count; i++)
                {
                    if (string.Equals(_bodies[i].ChemObjNam, chemObjNam, StringComparison.OrdinalIgnoreCase))
                        ids.Add(i + 1);
                }
            }
            finally
            {
                _lock.Leave();
            }
            return ids;
        }

        public string GetFeatureCircuitObjNam(int oneBasedIndex)
        {
            return GetIndexedObjNam(_featureCircuits, oneBasedIndex);
        }

        public int FindFeatureCircuitIndex(string objNam)
        {
            return FindIndexedObjNam(_featureCircuits, objNam);
        }

        public int GetFeatureCircuitCount()
        {
            _lock.Enter();
            try { return _featureCircuits.Count; }
            finally { _lock.Leave(); }
        }

        public string GetGroupCircuitObjNam(int oneBasedIndex)
        {
            return GetIndexedObjNam(_groupCircuits, oneBasedIndex);
        }

        public int FindGroupCircuitIndex(string objNam)
        {
            return FindIndexedObjNam(_groupCircuits, objNam);
        }

        public int GetGroupCircuitCount()
        {
            _lock.Enter();
            try { return _groupCircuits.Count; }
            finally { _lock.Leave(); }
        }

        public string GetCircuitObjNam(int oneBasedIndex)
        {
            return GetIndexedObjNam(_allCircuits, oneBasedIndex);
        }

        public int FindCircuitIndex(string objNam)
        {
            return FindIndexedObjNam(_allCircuits, objNam);
        }

        public int GetCircuitCount()
        {
            _lock.Enter();
            try { return _allCircuits.Count; }
            finally { _lock.Leave(); }
        }

        public string GetPumpObjNam(int oneBasedIndex)
        {
            return GetIndexedObjNam(_pumps, oneBasedIndex);
        }

        public int FindPumpIndex(string objNam)
        {
            return FindIndexedObjNam(_pumps, objNam);
        }

        public int GetPumpCount()
        {
            _lock.Enter();
            try { return _pumps.Count; }
            finally { _lock.Leave(); }
        }

        public List<string> GetAllControllableCircuitAndBodyObjNams()
        {
            List<string> list = new List<string>();
            _lock.Enter();
            try
            {
                for (int i = 0; i < _bodies.Count; i++)
                    list.Add(_bodies[i].BodyObjNam);
                for (int i = 0; i < _allCircuits.Count; i++)
                    list.Add(_allCircuits[i]);
                for (int i = 0; i < _groupCircuits.Count; i++)
                    list.Add(_groupCircuits[i]);
                for (int i = 0; i < _featureCircuits.Count; i++)
                    list.Add(_featureCircuits[i]);
            }
            finally
            {
                _lock.Leave();
            }
            return list;
        }

        public static bool HeaterSupportsHybridMode(IntelliCenterObject heater)
        {
            if (heater == null)
                return false;

            string sub = (heater.SubTyp ?? string.Empty).ToUpper();
            return sub == "HYBRID";
        }

        // ---------------------------------------------------------------------
        // Internal Recursive Parser & Topology Indexing
        // ---------------------------------------------------------------------

        private void ProcessObjectEntryLocked(JObject entry, List<ParamChange> changes, bool emitChanges)
        {
            string objNam = GetString(entry, "objnam");
            if (string.IsNullOrEmpty(objNam))
                return;

            IntelliCenterObject obj = GetOrCreateObjectLocked(objNam);
            JObject paramObj = entry["params"] as JObject;
            if (paramObj != null)
            {
                ApplyParamsLocked(obj, paramObj, changes, emitChanges);
            }
        }

        private void ApplyParamsLocked(IntelliCenterObject obj, JObject paramObj, List<ParamChange> changes, bool emitChanges)
        {
            foreach (JProperty prop in paramObj.Properties())
            {
                string key = prop.Name;

                // Recursively unpack any nested array of IntelliCenter objects (OBJLIST, CIRCUITS, etc.)
                JArray nested = prop.Value as JArray;
                if (nested != null)
                {
                    bool unpackedAny = false;
                    for (int i = 0; i < nested.Count; i++)
                    {
                        JObject childEntry = nested[i] as JObject;
                        if (childEntry != null && childEntry["objnam"] != null)
                        {
                            ProcessObjectEntryLocked(childEntry, changes, emitChanges);
                            unpackedAny = true;
                        }
                    }
                    if (unpackedAny)
                        continue;
                }

                string val = prop.Value != null ? prop.Value.ToString() : string.Empty;

                if (string.Equals(key, "OBJTYP", StringComparison.OrdinalIgnoreCase))
                    obj.ObjTyp = val;
                else if (string.Equals(key, "SUBTYP", StringComparison.OrdinalIgnoreCase))
                    obj.SubTyp = val;
                else if (string.Equals(key, "SNAME", StringComparison.OrdinalIgnoreCase))
                    obj.FriendlyName = val;

                string existing;
                if (!obj.Params.TryGetValue(key, out existing) || existing != val)
                {
                    obj.Params[key] = val;

                    if (emitChanges)
                    {
                        ParamChange change = new ParamChange();
                        change.ObjNam = obj.ObjNam;
                        change.Key = key;
                        change.Value = val;
                        changes.Add(change);
                    }
                }
            }
        }

        private void RebuildTopologyIndicesLocked()
        {
            _bodies.Clear();
            _featureCircuits.Clear();
            _groupCircuits.Clear();
            _allCircuits.Clear();
            _pumps.Clear();
            _airSensorObjNam = string.Empty;

            List<IntelliCenterObject> bodyObjs = new List<IntelliCenterObject>();
            List<IntelliCenterObject> heaterObjs = new List<IntelliCenterObject>();
            List<IntelliCenterObject> chlorObjs = new List<IntelliCenterObject>();
            List<IntelliCenterObject> chemObjs = new List<IntelliCenterObject>();
            List<IntelliCenterObject> circuitObjs = new List<IntelliCenterObject>();
            List<IntelliCenterObject> groupObjs = new List<IntelliCenterObject>();
            List<IntelliCenterObject> pumpObjs = new List<IntelliCenterObject>();

            foreach (IntelliCenterObject obj in _objects.Values)
            {
                string typ = (obj.ObjTyp ?? string.Empty).ToUpper();
                string sub = (obj.SubTyp ?? string.Empty).ToUpper();

                if (typ == "SYSTEM")
                {
                    _systemObjNam = obj.ObjNam;
                }
                else if (typ == "SENSE" && sub == "AIR")
                {
                    _airSensorObjNam = obj.ObjNam;
                }
                else if (typ == "BODY")
                {
                    bodyObjs.Add(obj);
                }
                else if (typ == "HEATER")
                {
                    heaterObjs.Add(obj);
                }
                else if (typ == "CHEM")
                {
                    if (sub == "ICHLOR")
                        chlorObjs.Add(obj);
                    else if (sub == "ICHEM")
                        chemObjs.Add(obj);
                }
                else if (typ == "CIRGRP" || (typ == "CIRCUIT" && (sub == "CIRGRP" || sub == "LITGRP")))
                {
                    groupObjs.Add(obj);
                }
                else if (typ == "CIRCUIT")
                {
                    circuitObjs.Add(obj);
                }
                else if (typ == "PUMP")
                {
                    pumpObjs.Add(obj);
                }
            }

            // Sort Bodies: POOL first, then SPA, then by ObjNam
            bodyObjs.Sort(CompareBodies);
            for (int i = 0; i < bodyObjs.Count && _bodies.Count < MaxBodies; i++)
            {
                _bodies.Add(new BodySlotInfo((ushort)(_bodies.Count + 1), bodyObjs[i].ObjNam));
            }

            // Attach Heaters to their configured Bodies
            heaterObjs.Sort(CompareByObjNam);
            for (int i = 0; i < heaterObjs.Count; i++)
            {
                IntelliCenterObject heater = heaterObjs[i];
                List<string> assignedBodies = SplitBodyList(heater.GetParam("BODY"));

                for (int b = 0; b < _bodies.Count; b++)
                {
                    BodySlotInfo slot = _bodies[b];
                    if (slot.HeaterObjNams.Count >= MaxHeatersPerBody)
                        continue;

                    if (assignedBodies.Count == 0 || ContainsIgnoreCase(assignedBodies, slot.BodyObjNam))
                    {
                        slot.HeaterObjNams.Add(heater.ObjNam);
                    }
                }
            }

            // Attach IntelliChlor to Bodies
            chlorObjs.Sort(CompareByObjNam);
            for (int i = 0; i < chlorObjs.Count; i++)
            {
                IntelliCenterObject chlor = chlorObjs[i];
                List<string> assignedBodies = SplitBodyList(chlor.GetParam("BODY"));

                for (int b = 0; b < _bodies.Count; b++)
                {
                    BodySlotInfo slot = _bodies[b];
                    if (string.IsNullOrEmpty(slot.ChlorObjNam) &&
                        (assignedBodies.Count == 0 || ContainsIgnoreCase(assignedBodies, slot.BodyObjNam)))
                    {
                        slot.ChlorObjNam = chlor.ObjNam;
                    }
                }
            }

            // Attach IntelliChem to Bodies
            chemObjs.Sort(CompareByObjNam);
            for (int i = 0; i < chemObjs.Count; i++)
            {
                IntelliCenterObject chem = chemObjs[i];
                List<string> assignedBodies = SplitBodyList(chem.GetParam("BODY"));

                for (int b = 0; b < _bodies.Count; b++)
                {
                    BodySlotInfo slot = _bodies[b];
                    if (string.IsNullOrEmpty(slot.ChemObjNam) &&
                        (assignedBodies.Count == 0 || ContainsIgnoreCase(assignedBodies, slot.BodyObjNam)))
                    {
                        slot.ChemObjNam = chem.ObjNam;
                    }
                }
            }

            // Index Group Circuits (1..30)
            groupObjs.Sort(CompareByObjNam);
            for (int i = 0; i < groupObjs.Count && _groupCircuits.Count < MaxGroupCircuits; i++)
            {
                _groupCircuits.Add(groupObjs[i].ObjNam);
            }

            // Index User Circuits (1..60) & Feature Circuits (1..30), skipping Pentair internal X* / _* circuits
            circuitObjs.Sort(CompareByObjNam);
            for (int i = 0; i < circuitObjs.Count; i++)
            {
                IntelliCenterObject c = circuitObjs[i];

                if (c.ObjNam.StartsWith("X", StringComparison.OrdinalIgnoreCase) ||
                    c.ObjNam.StartsWith("_", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string feat = c.GetParam("FEAT");
                bool isFeature = string.Equals(feat, "ON", StringComparison.OrdinalIgnoreCase) ||
                                 c.ObjNam.StartsWith("F", StringComparison.OrdinalIgnoreCase);

                if (isFeature)
                {
                    if (_featureCircuits.Count < MaxFeatureCircuits)
                        _featureCircuits.Add(c.ObjNam);
                }
                else if (_allCircuits.Count < MaxCircuits)
                {
                    _allCircuits.Add(c.ObjNam);
                }
            }

            // Index Pumps (sorted by ObjNam: PMP01, PMP02, etc.)
            pumpObjs.Sort(CompareByObjNam);
            for (int i = 0; i < pumpObjs.Count; i++)
            {
                IntelliCenterObject p = pumpObjs[i];
                if (p.ObjNam.StartsWith("X", StringComparison.OrdinalIgnoreCase) ||
                    p.ObjNam.StartsWith("_", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                _pumps.Add(p.ObjNam);
            }
        }

        private string GetIndexedObjNam(List<string> list, int oneBasedIndex)
        {
            _lock.Enter();
            try
            {
                int idx = oneBasedIndex - 1;
                if (idx >= 0 && idx < list.Count)
                    return list[idx];
                return string.Empty;
            }
            finally
            {
                _lock.Leave();
            }
        }

        public string GetObjectTypeSummary()
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int total = 0;

            _lock.Enter();
            try
            {
                total = _objects.Count;
                foreach (IntelliCenterObject obj in _objects.Values)
                {
                    string t = string.IsNullOrEmpty(obj.ObjTyp) ? "(none)" : obj.ObjTyp;
                    int c;
                    counts[t] = counts.TryGetValue(t, out c) ? c + 1 : 1;
                }
            }
            finally
            {
                _lock.Leave();
            }

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("Total=").Append(total);
            foreach (KeyValuePair<string, int> kvp in counts)
            {
                sb.Append(", ").Append(kvp.Key).Append("=").Append(kvp.Value);
            }
            return sb.ToString();
        }

        private int FindIndexedObjNam(List<string> list, string objNam)
        {
            if (string.IsNullOrEmpty(objNam))
                return 0;

            _lock.Enter();
            try
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (string.Equals(list[i], objNam, StringComparison.OrdinalIgnoreCase))
                        return i + 1;
                }
                return 0;
            }
            finally
            {
                _lock.Leave();
            }
        }

        private IntelliCenterObject GetOrCreateObjectLocked(string objNam)
        {
            IntelliCenterObject obj;
            if (!_objects.TryGetValue(objNam, out obj))
            {
                obj = new IntelliCenterObject(objNam);
                _objects[objNam] = obj;
            }
            return obj;
        }

        private void RaiseParamChanges(List<ParamChange> changes)
        {
            ObjectParamChangedHandler handler = ParamChanged;
            if (handler == null || changes.Count == 0)
                return;

            for (int i = 0; i < changes.Count; i++)
            {
                ParamChange c = changes[i];
                handler(c.ObjNam, c.Key, c.Value);
            }
        }

        private static int CompareBodies(IntelliCenterObject a, IntelliCenterObject b)
        {
            int rankA = string.Equals(a.SubTyp, "POOL", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
            int rankB = string.Equals(b.SubTyp, "POOL", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
            if (rankA != rankB)
                return rankA.CompareTo(rankB);
            return string.Compare(a.ObjNam, b.ObjNam, StringComparison.OrdinalIgnoreCase);
        }

        private static int CompareByObjNam(IntelliCenterObject a, IntelliCenterObject b)
        {
            return string.Compare(a.ObjNam, b.ObjNam, StringComparison.OrdinalIgnoreCase);
        }

        private static List<string> SplitBodyList(string rawBodyParam)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(rawBodyParam))
                return list;

            string[] parts = rawBodyParam.Split(new char[] { ' ', ',' });
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                if (p.Length > 0 && p != "00000")
                    list.Add(p);
            }
            return list;
        }

        private static bool ContainsIgnoreCase(List<string> list, string target)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], target, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static string GetString(JObject obj, string key)
        {
            JToken token = obj[key];
            return token != null ? token.ToString() : string.Empty;
        }
    }
}