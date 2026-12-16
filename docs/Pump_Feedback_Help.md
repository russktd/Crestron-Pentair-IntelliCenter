================================================================================

Pentair IntelliCenter Pump Feedback v1 (SIMPL# / 3-Series \& 4-Series)

================================================================================



OVERVIEW

\--------

Companion module to the main Pentair IntelliCenter Engine. Discovers and

monitors a single variable-speed / variable-flow pump (IntelliFlo VS, VF, VSF)

without opening an extra TCP connection.



PARAMETERS

\----------

MainModuleId - Matches the registered ID of the main Engine module (Default: 1d).

PumpNumber   - 1-based discovered pump index (1d-16d, sorted by Pentair OBJNAM).



OUTPUTS

\-------

pumpAvailableFb - High when the pump index is discovered on the panel.

pumpRunningFb   - High when the pump is actively running (STATUS = 10 / ON).

pumpRpmFb       - Live pump speed in RPM.

pumpWattsFb     - Live pump power draw in Watts (PWR).

pumpGpmFb       - Live flow rate in GPM (VSF/VF pumps; 0d on VS-only models).

pumpName$       - Friendly pump name (SNAME).

pumpSubtype$    - Pump subtype string (SPEED, FLOW, VSF).

