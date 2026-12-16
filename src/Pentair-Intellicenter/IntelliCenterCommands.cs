using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Pentair.IntelliCenter
{
    public static class IntelliCenterCommands
    {
        // ---------------------------------------------------------------------
        // Discovery & Keepalive
        // ---------------------------------------------------------------------

        /// <summary>
        /// Full hardware topology query (bodies, circuits, pumps, heaters, sensors, chem).
        /// </summary>
        public static JObject BuildGetHardwareDefinition()
        {
            JObject cmd = new JObject();
            cmd["command"] = "GetQuery";
            cmd["queryName"] = "GetHardwareDefinition";
            cmd["arguments"] = "";
            return cmd;
        }

        /// <summary>
        /// Lightweight system info query (also works well as a periodic keepalive).
        /// </summary>
        public static JObject BuildGetSystemInfo()
        {
            return BuildGetParamList("SYSTEM", new string[]
            {
                "PROPNAME", "SNAME", "VER", "MODE", "STATUS", "TEMP", "VACFLO"
            });
        }

        /// <summary>
        /// Queries specific parameter keys for a single object.
        /// </summary>
        public static JObject BuildGetParamList(string objNam, string[] keys)
        {
            Dictionary<string, string[]> map = new Dictionary<string, string[]>();
            map[objNam] = keys;
            return BuildParamListCommand("GetParamList", map);
        }

        /// <summary>
        /// Queries specific parameter keys across multiple objects in one batched request.
        /// </summary>
        public static JObject BuildGetParamListBatch(Dictionary<string, string[]> objectKeys)
        {
            return BuildParamListCommand("GetParamList", objectKeys);
        }

        /// <summary>
        /// Queries all IntelliCenter objects matching a specific OBJTYP using a condition filter.
        /// </summary>
        public static JObject BuildGetObjectsByType(string objTyp, string[] keys)
        {
            JArray keysArray = new JArray();
            if (keys != null)
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    keysArray.Add(keys[i]);
                }
            }

            JObject entry = new JObject();
            entry["objnam"] = "INCR";
            entry["keys"] = keysArray;

            JArray objectList = new JArray();
            objectList.Add(entry);

            JObject cmd = new JObject();
            cmd["command"] = "GetParamList";
            cmd["condition"] = "OBJTYP=" + objTyp;
            cmd["objectList"] = objectList;
            return cmd;
        }

        // ---------------------------------------------------------------------
        // NotifyList Subscriptions
        // ---------------------------------------------------------------------

        /// <summary>
        /// Subscribes to asynchronous NotifyList push updates for the given objects and keys.
        /// </summary>
        public static JObject BuildRequestParamList(Dictionary<string, string[]> objectKeys)
        {
            return BuildParamListCommand("RequestParamList", objectKeys);
        }

        /// <summary>
        /// Unsubscribes from NotifyList push updates for the given objects and keys.
        /// </summary>
        public static JObject BuildReleaseParamList(Dictionary<string, string[]> objectKeys)
        {
            return BuildParamListCommand("ReleaseParamList", objectKeys);
        }

        // ---------------------------------------------------------------------
        // Circuits (Aux, Feature, Pool/Spa Body Circuits)
        // ---------------------------------------------------------------------

        /// <summary>
        /// Turns a circuit ON or OFF (e.g., C0001, FTR01, B1101).
        /// </summary>
        public static JObject BuildSetCircuitStatus(string circuitObjNam, bool isOn)
        {
            return BuildSetParam(circuitObjNam, "STATUS", isOn ? "ON" : "OFF");
        }

        // ---------------------------------------------------------------------
        // Bodies & Heaters (Pool / Spa)
        // ---------------------------------------------------------------------

        /// <summary>
        /// Sets the primary heat setpoint (LOTMP) for a body of water.
        /// </summary>
        public static JObject BuildSetBodyHeatSetpoint(string bodyObjNam, int setpointTemp)
        {
            return BuildSetParam(bodyObjNam, "LOTMP", setpointTemp.ToString());
        }

        /// <summary>
        /// Sets the cooling setpoint (HITMP) for heat/cool heat pumps.
        /// </summary>
        public static JObject BuildSetBodyCoolSetpoint(string bodyObjNam, int coolSetpointTemp)
        {
            return BuildSetParam(bodyObjNam, "HITMP", coolSetpointTemp.ToString());
        }

        /// <summary>
        /// Sets the heat mode (HTMODE) for a body of water.
        /// Typical values: 0 = Off, 1 = Heater, 2 = Solar Pref, 3 = Solar Only.
        /// </summary>
        public static JObject BuildSetBodyHeatMode(string bodyObjNam, int heatMode)
        {
            return BuildSetParam(bodyObjNam, "HTMODE", heatMode.ToString());
        }

        // ---------------------------------------------------------------------
        // Lights (IntelliBrite / Color-Changing Lights)
        // ---------------------------------------------------------------------

        /// <summary>
        /// Sets a color light effect/mode via the USE parameter.
        /// Common Pentair values: WHITEM, BLUEM, GREENM, REDM, MAGENM,
        /// PARTY, ROMAN, CARIB, AMER, SUNSET, ROYAL.
        /// </summary>
        public static JObject BuildSetLightColorMode(string lightObjNam, string colorMode)
        {
            return BuildSetParam(lightObjNam, "ACT", colorMode);
        }

        /// <summary>
        /// Triggers a light group action (e.g., SYNC, SET, SWIM) via the ACT parameter.
        /// </summary>
        public static JObject BuildSetLightAction(string lightObjNam, string action)
        {
            return BuildSetParam(lightObjNam, "ACT", action);
        }

        // ---------------------------------------------------------------------
        // Pumps (Variable Speed / Variable Flow)
        // ---------------------------------------------------------------------

        /// <summary>
        /// Sets a pump circuit's target speed (RPM) or flow (GPM).
        /// </summary>
        public static JObject BuildSetPumpCircuitSpeed(string pumpCircuitObjNam, int speedOrFlow, bool isGpm)
        {
            Dictionary<string, string> paramMap = new Dictionary<string, string>();
            paramMap["SELECT"] = isGpm ? "GPM" : "RPM";
            paramMap["SPEED"] = speedOrFlow.ToString();
            return BuildSetParams(pumpCircuitObjNam, paramMap);
        }

        // ---------------------------------------------------------------------
        // Generic SetParamList Builders
        // ---------------------------------------------------------------------

        public static JObject BuildSetParam(string objNam, string key, string value)
        {
            Dictionary<string, string> paramMap = new Dictionary<string, string>();
            paramMap[key] = value;
            return BuildSetParams(objNam, paramMap);
        }

        public static JObject BuildSetParams(string objNam, Dictionary<string, string> paramMap)
        {
            JObject paramsObj = new JObject();
            if (paramMap != null)
            {
                foreach (KeyValuePair<string, string> kvp in paramMap)
                {
                    paramsObj[kvp.Key] = kvp.Value;
                }
            }

            JObject entry = new JObject();
            entry["objnam"] = objNam;
            entry["params"] = paramsObj;

            JArray objectList = new JArray();
            objectList.Add(entry);

            JObject cmd = new JObject();
            cmd["command"] = "SetParamList";
            cmd["objectList"] = objectList;
            return cmd;
        }

        // ---------------------------------------------------------------------
        // Master Off, Heater Selection & Chemistry Setters
        // ---------------------------------------------------------------------

        /// <summary>
        /// Batches STATUS=OFF for multiple bodies/circuits in a single SetParamList frame.
        /// </summary>
        public static JObject BuildBatchSetStatusOff(List<string> objNams)
        {
            JArray objectList = new JArray();

            if (objNams != null)
            {
                for (int i = 0; i < objNams.Count; i++)
                {
                    if (string.IsNullOrEmpty(objNams[i]))
                        continue;

                    JObject paramsObj = new JObject();
                    paramsObj["STATUS"] = "OFF";

                    JObject entry = new JObject();
                    entry["objnam"] = objNams[i];
                    entry["params"] = paramsObj;
                    objectList.Add(entry);
                }
            }

            JObject cmd = new JObject();
            cmd["command"] = "SetParamList";
            cmd["objectList"] = objectList;
            return cmd;
        }

        /// <summary>
        /// Selects a heater source (HTSRC) for a body. Pass "00000" to turn heating off.
        /// </summary>
        public static JObject BuildSetBodyHeaterSource(string bodyObjNam, string heaterObjNam)
        {
            string target = string.IsNullOrEmpty(heaterObjNam) ? "00000" : heaterObjNam;
            return BuildSetParam(bodyObjNam, "HTSRC", target);
        }

        /// <summary>
        /// Sets the operating mode on a hybrid/heat-pump heater object.
        /// </summary>
        public static JObject BuildSetHeaterMode(string heaterObjNam, int mode)
        {
            return BuildSetParam(heaterObjNam, "MODE", mode.ToString());
        }

        public static JObject BuildSetChlorPrimary(string chlorObjNam, int percent)
        {
            return BuildSetParam(chlorObjNam, "PRIM", percent.ToString());
        }

        public static JObject BuildSetChlorSecondary(string chlorObjNam, int percent)
        {
            return BuildSetParam(chlorObjNam, "SEC", percent.ToString());
        }

        public static JObject BuildSetChlorSuperChlor(string chlorObjNam, bool enable)
        {
            return BuildSetParam(chlorObjNam, "SUPER", enable ? "ON" : "OFF");
        }

        /// <summary>
        /// Sets IntelliChem pH setpoint. Accepts scaled integer (e.g., 740 -> "7.40", 74 -> "7.4").
        /// </summary>
        public static JObject BuildSetChemPhSetpoint(string chemObjNam, int scaledPh)
        {
            string formatted;
            if (scaledPh >= 100)
                formatted = (scaledPh / 100.0).ToString("0.00");
            else if (scaledPh >= 15)
                formatted = (scaledPh / 10.0).ToString("0.0");
            else
                formatted = scaledPh.ToString();

            return BuildSetParam(chemObjNam, "PHSET", formatted);
        }

        public static JObject BuildSetChemOrpSetpoint(string chemObjNam, int orpMv)
        {
            return BuildSetParam(chemObjNam, "ORPSET", orpMv.ToString());
        }

        public static JObject BuildSetChemCalcium(string chemObjNam, int calc)
        {
            return BuildSetParam(chemObjNam, "CALC", calc.ToString());
        }

        public static JObject BuildSetChemCyanuricAcid(string chemObjNam, int cyacid)
        {
            return BuildSetParam(chemObjNam, "CYACID", cyacid.ToString());
        }

        public static JObject BuildSetChemAlkalinity(string chemObjNam, int alk)
        {
            return BuildSetParam(chemObjNam, "ALK", alk.ToString());
        }

        /// <summary>
        /// Explicitly queries all PUMP objects (IntelliFlo VS/VF/VSF) in case
        /// GetHardwareDefinition omits them or nests them outside standard arrays.
        /// </summary>
        public static JObject BuildDiscoverPumps()
        {
            JArray keys = new JArray();
            keys.Add("OBJTYP");
            keys.Add("SUBTYP");
            keys.Add("SNAME");
            keys.Add("STATUS");
            keys.Add("RPM");
            keys.Add("PWR");
            keys.Add("GPM");

            JObject entry = new JObject();
            entry["objnam"] = "INCR";
            entry["keys"] = keys;

            JArray objectList = new JArray();
            objectList.Add(entry);

            JObject cmd = new JObject();
            cmd["command"] = "GetParamList";
            cmd["condition"] = "OBJTYP=PUMP";
            cmd["objectList"] = objectList;
            return cmd;
        }

        // ---------------------------------------------------------------------
        // Internal Helper
        // ---------------------------------------------------------------------

        private static JObject BuildParamListCommand(string commandName, Dictionary<string, string[]> objectKeys)
        {
            JArray objectList = new JArray();

            if (objectKeys != null)
            {
                foreach (KeyValuePair<string, string[]> kvp in objectKeys)
                {
                    JArray keysArray = new JArray();
                    if (kvp.Value != null)
                    {
                        for (int i = 0; i < kvp.Value.Length; i++)
                        {
                            keysArray.Add(kvp.Value[i]);
                        }
                    }

                    JObject entry = new JObject();
                    entry["objnam"] = kvp.Key;
                    entry["keys"] = keysArray;
                    objectList.Add(entry);
                }
            }

            JObject cmd = new JObject();
            cmd["command"] = commandName;
            cmd["objectList"] = objectList;
            return cmd;
        }
    }
}