================================================================================

Pentair IntelliCenter Client (SIMPL# / 3-Series \& 4-Series)

================================================================================



OVERVIEW

\--------

Provides two-way IP control and real-time feedback for Pentair IntelliCenter

pool and spa automation systems over local TCP (default port 6681) using

newline-delimited JSON. No local authentication is required.



On connection, the module automatically discovers system topology (Bodies,

Heaters, Physical Circuits, Feature Circuits, Circuit/Light Groups, Pumps, Air

Sensor, IntelliChlor, and IntelliChem) and subscribes to asynchronous

NotifyList push updates in paced batches. Pentair internal/virtual circuits

(X\* and \_\*) are automatically filtered out.



Multiple IntelliCenter systems are supported in the same program by assigning

each Core Client instance (and its associated Circuit/Pump child modules) a

unique ModuleID.



All outbound commands are serialized through a single-in-flight request queue

with a 30-second keepalive and automatic reconnection on socket loss.



================================================================================

PARAMETERS

================================================================================

IPAddressOrHostname

&#x20;   IP address or hostname of the Pentair IntelliCenter controller.



Port

&#x20;   TCP port for IntelliCenter JSON communication. Default: 6681d.



ReconnectDelaySec

&#x20;   Delay in seconds between automatic reconnect attempts if the TCP connection

&#x20;   drops. Default: 5d.



DefaultHybridHeatMode

&#x20;   Default HTMODE value automatically sent when selecting a mode-capable ETi

&#x20;   Hybrid heater via body1SelectHeater / body2SelectHeater or bodyHeaterSet:

&#x20;     7d  - Gas Only

&#x20;     8d  - Heat Pump

&#x20;     9d  - Hybrid (Default)

&#x20;     10d - Dual

&#x20;   Ignored for standard single-mode heaters (Gas, Solar, standard UltraTemp).



ModuleID

&#x20;   Unique instance ID (1d-255d, default 1d) linking child Circuit Control and

&#x20;   Pump Control modules to this Core Client. Must be unique per IntelliCenter

&#x20;   controller in multi-system programs.



================================================================================

DIGITAL INPUTS

================================================================================

Connect

&#x20;   Pulse to open the TCP connection, run hardware discovery, and subscribe to

&#x20;   live updates.



Disconnect

&#x20;   Pulse to close the TCP connection, stop reconnects, and clear active

&#x20;   feedback outputs.



RefreshConfig

&#x20;   Pulse while connected to clear cached topology, re-run full hardware

&#x20;   discovery, and re-subscribe to all objects.



MasterOff

&#x20;   Pulse to turn OFF all discovered bodies, physical circuits, feature

&#x20;   circuits, and group circuits (sent in paced batches).



DebugEnable

&#x20;   Hold high to print topology counts and live parameter changes

&#x20;   (objnam.key = value) to Crestron Text Console. Release to disable.



body1HeaterOff / body2HeaterOff

&#x20;   Pulse to disable heating (BODY.HTSRC = "00000") for Body 1 (Pool) or

&#x20;   Body 2 (Spa).



body1SelectHeater\[1..8] / body2SelectHeater\[1..8]

&#x20;   Pulse to select heater slot 1-8 for Body 1 or Body 2 (writes BODY.HTSRC).

&#x20;   If the selected heater supports hybrid modes (bodyXHeaterSupportsModeFb\[i]

&#x20;   is high), DefaultHybridHeatMode (7-10) is automatically included as

&#x20;   BODY.HTMODE in the same command.



featureCircuitOn\[1..30] / featureCircuitOff\[1..30]

&#x20;   Pulse to turn the corresponding Feature Circuit ON or OFF.



groupCircuitOn\[1..30] / groupCircuitOff\[1..30]

&#x20;   Pulse to turn the corresponding Circuit Group or Light Group ON or OFF.



circuitOn\[1..60] / circuitOff\[1..60]

&#x20;   Pulse to turn the corresponding physical Circuit ON or OFF.



bodySuperChlorOn\[1..2] / bodySuperChlorOff\[1..2]

&#x20;   Pulse to enable or disable Super Chlorination on the IntelliChlor assigned

&#x20;   to Body 1 or Body 2.



bodyLotempUp\[1..2] / bodyLotempDown\[1..2]

&#x20;   Pulse to increment or decrement the heating setpoint (LOTMP) by 1 degree

&#x20;   (clamped to 40-104).



bodyHitempUp\[1..2] / bodyHitempDown\[1..2]

&#x20;   Pulse to increment or decrement the cooling setpoint (HITMP) by 1 degree

&#x20;   (clamped to 40-104).



================================================================================

ANALOG INPUTS

================================================================================

EnableChemReporting

&#x20;   Set to 1d to subscribe to IntelliChlor and IntelliChem telemetry; 0d

&#x20;   disables chemistry subscriptions to reduce traffic. If changed while

&#x20;   connected, pulse RefreshConfig to apply.



bodyOnOffSet\[1..2]

&#x20;   Set to 1d to turn the body ON, 0d to turn OFF. Body 1 is typically Pool;

&#x20;   Body 2 is Spa.



bodyHeaterSet\[1..2]

&#x20;   Analog alternative to body1SelectHeater / body2SelectHeater and

&#x20;   body1HeaterOff / body2HeaterOff. Selects which heater slot is active for

&#x20;   Body 1 (Pool) or Body 2 (Spa) by its 1-based slot index (writes BODY.HTSRC):

&#x20;     0d     - Heating OFF (HTSRC = "00000")

&#x20;     1d     - Selects Heater 1 (e.g., Gas Heater)

&#x20;     2d..8d - Selects Heaters 2-8 if installed (e.g., UltraTemp, Solar)

&#x20;   Automatically applies DefaultHybridHeatMode when selecting a hybrid heater.



body1HeaterMode\[1..8] / body2HeaterMode\[1..8]

&#x20;   Optional explicit mode override for multi-mode ETi Hybrid heaters where

&#x20;   bodyXHeaterSupportsModeFb\[i] is high (1). The array index \[1..8]

&#x20;   corresponds to the heater slot, and the analog value selects the mode:

&#x20;     0d  - Heating OFF (BODY.HTSRC = "00000")

&#x20;     7d  - Selects Heater + sets BODY.HTMODE = 7  (Gas Only)

&#x20;     8d  - Selects Heater + sets BODY.HTMODE = 8  (Heat Pump Only)

&#x20;     9d  - Selects Heater + sets BODY.HTMODE = 9  (Hybrid)

&#x20;     10d - Selects Heater + sets BODY.HTMODE = 10 (Dual - Gas + Heat Pump)

&#x20;   Note: Exact integer mappings can vary by hybrid model and firmware. Hold

&#x20;   DebugEnable high and change modes on the Pentair panel to verify in Text

&#x20;   Console.



bodyLotmpSet\[1..2]

&#x20;   Directly sets the heating setpoint (LOTMP).



bodyHitmpSet\[1..2]

&#x20;   Directly sets the cooling setpoint (HITMP) for heat/cool heat pumps and

&#x20;   chillers.



bodyChlorPrimSet\[1..2]

&#x20;   Sets IntelliChlor primary body sanitizer output percentage (0d-100d).



bodyChlorSecSet\[1..2]

&#x20;   Sets IntelliChlor secondary body sanitizer output percentage (0d-100d).



bodyChemPhSet\[1..2]

&#x20;   Sets IntelliChem pH setpoint. Accepts scaled integer values:

&#x20;   values >= 100 are divided by 100 (e.g., 740d -> "7.40");

&#x20;   values 15-99 are divided by 10 (e.g., 74d -> "7.4").



bodyChemOrpSet\[1..2]

&#x20;   Sets IntelliChem ORP setpoint in mV.



bodyChemCalcSet\[1..2]

&#x20;   Sets IntelliChem Calcium Hardness value.



bodyChemCyacidSet\[1..2]

&#x20;   Sets IntelliChem Cyanuric Acid value.



bodyChemAlkSet\[1..2]

&#x20;   Sets IntelliChem Total Alkalinity value.



================================================================================

SERIAL INPUTS

================================================================================

ucmd$

&#x20;   Utility command input. Supported strings:

&#x20;     "REFRESH" or "REINIT" - Re-runs full discovery and subscriptions.

&#x20;     "DEBUG ON" / "DEBUG OFF" - Toggles Text Console debug output.

&#x20;     Raw JSON (starting with "{") - Enqueues a custom IntelliCenter JSON

&#x20;     command directly through the request scheduler.



================================================================================

DIGITAL OUTPUTS

================================================================================

connectedFb

&#x20;   High while the TCP socket is connected to IntelliCenter.



configBusyFb

&#x20;   High during hardware discovery and initial batch subscriptions; drops low

&#x20;   once initial state feedback is populated.



serviceModeFb

&#x20;   High when the IntelliCenter panel is in Service or Timeout mode; low during

&#x20;   normal (ON/READY/AUTO) operation.



unitsMetricFb

&#x20;   High when the panel is set to Metric (Celsius); low for English (Fahrenheit).



body1HeaterOffFb / body2HeaterOffFb

&#x20;   High when no heater is selected (HTSRC = "00000") for Body 1 or Body 2.



body1HeaterSelectedFb\[1..8] / body2HeaterSelectedFb\[1..8]

&#x20;   High for the currently selected heater slot (1-8) on Body 1 or Body 2.



featureCircuitAvailableFb\[1..30] / featureCircuitOnFb\[1..30]

&#x20;   Indicates whether the Feature Circuit slot is discovered and currently ON.



groupCircuitAvailableFb\[1..30] / groupCircuitOnFb\[1..30]

&#x20;   Indicates whether the Group Circuit slot is discovered and currently ON.



circuitAvailableFb\[1..60] / circuitOnFb\[1..60]

&#x20;   Indicates whether the physical Circuit slot is discovered and currently ON.



body1HeaterAvailableFb\[1..8] / body2HeaterAvailableFb\[1..8]

&#x20;   High if a heater is assigned to that slot for Body 1 or Body 2.



body1HeaterSupportsModeFb\[1..8] / body2HeaterSupportsModeFb\[1..8]

&#x20;   High if the heater in that slot is an ETi Hybrid (SUBTYP = HYBRID) that

&#x20;   supports HTMODE values 7-10. Low for standard Gas, Solar, and UltraTemp

&#x20;   heaters.



bodyChlorDefined\[1..2] / bodySuperchlorFb\[1..2]

&#x20;   Indicates whether an IntelliChlor is assigned and if Super Chlor is active.



bodyChlorErr\*\[1..2]

&#x20;   IntelliChlor fault flags: Device, Salt Low, Very Low Salt, Current,

&#x20;   Voltage, and Comms.



bodyChemDefined\[1..2]

&#x20;   High if an IntelliChem controller is assigned to the body.



bodyChemErr\*\[1..2]

&#x20;   IntelliChem fault flags: No Flow, pH High/Low, ORP High/Low, pH/ORP

&#x20;   Container, Probe, pH Lockout, pH/ORP Feed Limit, Invalid, Comms, RS485,

&#x20;   Memory, and Calibration.



================================================================================

ANALOG OUTPUTS

================================================================================

body1SelectedHeater / body2SelectedHeater

&#x20;   Currently selected heater index (1d-8d) for Body 1 or Body 2, or 0d if off.



airTempFb

&#x20;   Current air temperature (signed integer; supports negative temperatures).



bodyOnOff\[1..2]

&#x20;   Current body state: 1d = ON, 0d = OFF.



bodyTemp\[1..2]

&#x20;   Current water temperature for Body 1 and Body 2.



bodyLotmp\[1..2] / bodyHitmp\[1..2]

&#x20;   Current heating (LOTMP) and cooling (HITMP) setpoints.



body1HeaterModeFb\[1..8] / body2HeaterModeFb\[1..8]

&#x20;   Current operating mode for the active heater on Body 1 or Body 2.



bodyChlorPrimFb\[1..2] / bodyChlorSecFb\[1..2] / bodyChlorSaltFb\[1..2]

&#x20;   IntelliChlor primary %, secondary %, and salt reading (PPM).



bodyChemPhsetFb\[1..2] / bodyChemPhreadFb\[1..2]

&#x20;   IntelliChem pH setpoint and reading scaled by 100 (e.g., 745d = 7.45 pH).



bodyChemSatindexFb\[1..2]

&#x20;   Langelier Saturation Index scaled by 100 as a signed integer

&#x20;   (e.g., -25d = -0.25).



bodyChem\*Fb\[1..2] / bodyChemH20Temp\[1..2]

&#x20;   Live IntelliChem telemetry: tank levels, feed status, feed time/volume,

&#x20;   ORP setpoint/reading, Calcium, Cyanuric Acid, Alkalinity, Salt, and

&#x20;   water temperature.



================================================================================

SERIAL OUTPUTS

================================================================================

airTempStatusFb$

&#x20;   Air temperature sensor status string (e.g., "OK").



featureCircuitName$\[1..30]

&#x20;   Friendly name (SNAME) of each discovered Feature Circuit.



groupCircuitName$\[1..30]

&#x20;   Friendly name of each discovered Circuit Group or Light Group.



circuitName$\[1..60]

&#x20;   Friendly name of each discovered physical Circuit.



bodyName\[1..2]

&#x20;   Friendly name of Body 1 (Pool) and Body 2 (Spa).



bodyHtmode\[1..2] / bodySrctype\[1..2]

&#x20;   Current heat mode and heater source type strings reported by each body.



body1HeaterNameFb\[1..8] / body2HeaterNameFb\[1..8]

&#x20;   Friendly name of each heater assigned to Body 1 or Body 2.



bodyChlorSNAME$Fb\[1..2] / bodyChlorTimoutFb\[1..2]

&#x20;   IntelliChlor friendly name and Super Chlorination timeout string.



bodyChemSNAME$Fb\[1..2]

&#x20;   IntelliChem controller friendly name.

